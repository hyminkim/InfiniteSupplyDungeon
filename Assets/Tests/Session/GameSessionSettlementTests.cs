using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // 결산 3쪽(UX-015): 정산일은 24시간(어제 결산 직후 ~ 오늘 결산). 순이익 = 오늘 소지금 변화 = 매출 − 지출 + 선물 거래 합계.
    [TestFixture]
    public class GameSessionSettlementTests
    {
        const ItemId Ore = ItemId.IronOre;
        const ItemId Sword = ItemId.IronSword;
        const ItemId Potion = ItemId.Potion;

        static void Open(GameSession s, ItemId item, int term, int quantity)
        {
            Assert.IsTrue(s.SetFuturesLeverage(item, 20).Ok);
            Assert.IsTrue(s.SetFuturesTerm(item, term).Ok);
            Assert.IsTrue(s.SetFuturesQuantity(item, quantity).Ok);
            var r = s.ConfirmFutures(item);
            Assert.IsTrue(r.Ok, r.ToString());
        }

        // 영업 개시 → 결산에서 항등식을 확인하고 → 다음 날 ShopOps까지. 결산 보고를 돌려준다.
        static SettlementReport PlayDay(GameSession s, long goldAtDayStart)
        {
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            SessionTestFactory.ClearOverflow(s);
            var r = s.Settlement;
            Assert.AreEqual(GamePhase.Settlement, s.Phase);

            long salesTotal = r.SaleProfits.Where(x => !x.IsFuturesSale).Sum(x => x.Revenue);
            Assert.AreEqual(r.Revenue, salesTotal, "품목별 매출 합 = 매출");
            Assert.AreEqual(r.Sales.Sum(x => x.Revenue), r.Revenue);
            Assert.AreEqual(r.PurchaseCost + r.UpkeepPaid + r.OtherCost + r.RaidRepairPaid, r.Expenses);
            Assert.AreEqual(r.GoldNow - r.DayStartGold, r.NetProfit, "순이익 = 오늘 소지금 변화");
            Assert.AreEqual(r.Revenue - r.Expenses + r.FuturesMoney, r.NetProfit, "순이익 = 매출 − 지출 ± 선물 거래 합계");
            if (goldAtDayStart >= 0) Assert.AreEqual(goldAtDayStart, r.DayStartGold);

            Assert.IsTrue(s.Continue().Ok); // → 밤
            Assert.IsTrue(s.Continue().Ok); // → 다음 날
            return r;
        }

        [Test]
        public void NetProfit_equals_gold_change_and_revenue_minus_expenses_plus_futures_over_days()
        {
            var rig = SessionTestFactory.NewRig(5, SessionTestFactory.Raided(6000));
            var s = rig.Session;
            rig.Sim.Shop.AddToWarehouse(ItemId.ManaStone, 5);
            Assert.IsTrue(s.Research(ResearchId.FuturesUnlock).Ok);
            rig.Sim.Shop.AddToWarehouse(Sword, 6);

            // 1일 차: 선매입(철광석, 3일 차 아침 만기) · 선매도(철검 2일 만기) · 인도할 수 없는 선매도(포션 — 재고 없음, 불성립)
            Open(s, Ore, 2, 3);
            Open(s, Sword, 2, 2);
            Open(s, Potion, 2, 3);
            Assert.IsTrue(s.SetBuy(ItemId.Herb, 2).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.IsTrue(s.SetCounterNow(Sword, 2).Ok);

            long start = s.Shop.Gold;
            // 1일 차 시작 소지금은 세션 시작 값이다(Day 1 = 연구·계약 이전이므로 따로 보관).
            var reports = new List<SettlementReport>();
            var day1 = PlayDay(s, -1);
            reports.Add(day1);
            Assert.AreEqual(6000, day1.DayStartGold, "1일 차는 세션 시작 소지금");
            Assert.AreEqual(3, day1.FuturesOpened.Count);
            Assert.Less(day1.FuturesOpenedMoney, 0);
            Assert.AreEqual(0, day1.RaidRepairPaid);

            long gold = day1.GoldNow;
            for (int day = 2; day <= 5; day++)
            {
                // 만기 직전 아침 선택: 상단 물량 부족이면 일부 인도를 고른다.
                foreach (var choice in s.FuturesPendingChoices.ToList())
                    Assert.IsTrue(s.ChooseFuturesShortfall(choice.ContractId, FuturesShortfallChoice.DeliverPartial).Ok);
                var r = PlayDay(s, gold); // 어제 결산 직후 소지금에서 시작
                reports.Add(r);
                gold = r.GoldNow; // 다음 날 정산일은 이 결산 직후(밤 이전)의 소지금에서 시작한다
            }

            Assert.IsTrue(reports.Any(r => r.RaidRepairPaid > 0), "습격 수리비가 한 번은 나가야 한다");
            Assert.IsTrue(reports.Any(r => r.FuturesExpired.Any(e => e.Type == FuturesType.Leverage && e.Outcome == FuturesOutcome.Delivered && e.GoldPaid > 0)), "선매입 인도(아침 잔금)");
            Assert.IsTrue(reports.Any(r => r.FuturesExpired.Any(e => e.Type == FuturesType.Reverse && e.Outcome == FuturesOutcome.Delivered && e.GoldReceived > 0)), "선매도 만기");
            Assert.IsTrue(reports.Any(r => r.FuturesExpired.Any(e => e.Outcome == FuturesOutcome.CancelledShortStock && e.MarginForfeited > 0)), "불성립 + 몰수");
            Assert.IsTrue(reports.Any(r => r.SaleProfits.Any(x => x.IsFuturesSale)), "선매도 인도는 평가 손익 줄로도 나온다");
            foreach (var r in reports)
                foreach (var e in r.FuturesExpired.Where(x => x.Outcome == FuturesOutcome.CancelledShortStock && x.Type == FuturesType.Reverse))
                    Assert.AreEqual(0, e.MoneyMoved, "불성립에서는 오간 돈이 없다(몰수는 합계 밖)");
        }

        [Test]
        public void DayStartGold_is_rebuilt_by_replaying_a_save()
        {
            const int seed = 9;
            var original = SessionTestFactory.NewRig(seed, SessionTestFactory.Raided(4000));
            SaveGame save = null;
            using (var recorder = new SaveRecorder(original.Session, seed, "hash"))
            {
                recorder.Committed += g => save = g;
                var s = original.Session;
                Assert.IsTrue(s.SetBuy(ItemId.Herb, 2).Ok);
                Assert.IsTrue(s.ConfirmBuy().Ok);
                for (int i = 0; i < 3; i++) SessionTestFactory.FinishDay(s);
            }
            var restored = SessionTestFactory.NewRig(seed, SessionTestFactory.Raided(4000));
            Assert.IsTrue(SaveReplayer.Replay(restored.Session, save).Ok);

            var a = PlayDay(original.Session, -1);
            var b = PlayDay(restored.Session, -1);
            Assert.AreEqual(a.DayStartGold, b.DayStartGold);
            Assert.AreEqual(a.NetProfit, b.NetProfit);
            Assert.AreEqual(a.RaidRepairPaid, b.RaidRepairPaid);
        }

        [Test]
        public void Sale_cost_basis_ignores_goods_crafted_today()
        {
            var rig = SessionTestFactory.NewRig(3, SessionTestFactory.Raided(5000));
            var s = rig.Session;
            // 철검을 매대에 올려 두고 오늘 철광석을 가공한다(오늘 가공품은 팔린 물건의 원가에 끼지 않는다).
            rig.Sim.Shop.AddToWarehouse(Sword, 3);
            Assert.IsTrue(s.SetCounterNow(Sword, 3).Ok);
            Assert.IsTrue(s.SetBuy(Ore, 2).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.IsTrue(s.SetCraftMax(Ore).Ok);
            Assert.IsTrue(s.ConfirmCraft().Ok);
            int avgBefore = s.Shop.ItemOf(Sword).AverageCost; // 아직 가공 전 — 평단가 0
            var r = PlayDay(s, -1);
            foreach (var row in r.SaleProfits.Where(x => x.Product == Sword && !x.IsFuturesSale))
                Assert.AreEqual(avgBefore, row.AverageCost);
            Assert.IsTrue(r.CraftedDetails.Any(d => d.Product == Sword && d.UnitCost > 0));
        }
    }
}
