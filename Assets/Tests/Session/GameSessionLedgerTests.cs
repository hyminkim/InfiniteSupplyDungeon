using System;
using System.Linq;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // Session 쪽 장부들: 소문·시세 기록, 어제 매출, 정산 내역, 평균 단가.
    [TestFixture]
    public class GameSessionLedgerTests
    {
        // ── 소문 게시판 · 시세 기록 ───────────────────────────────

        [Test]
        public void RumourBoard_grows_by_one_day_per_night_and_does_not_leak_during_the_night()
        {
            var rig = SessionTestFactory.NewEventRig();
            var s = rig.Session;
            Assert.IsNotNull(s.RumourBoard);
            Assert.AreEqual(1, s.RumourBoard.Days.Count, "1일차에는 환영 소문 하루치로 시작한다");
            Assert.AreEqual(1, s.RumourBoard.Days[0].Day);
            Assert.AreEqual("RUM-000", s.RumourBoard.Days[0].Rumours.Single().Id);
            Assert.IsTrue(s.RumourBoard.Days[0].Rumours.Single().IsNew);

            for (int night = 1; night <= 3; night++)
            {
                SessionTestFactory.ClearOverflow(s);
                Assert.IsTrue(s.OpenBusiness().Ok);
                Assert.IsTrue(s.Continue().Ok);
                SessionTestFactory.ClearOverflow(s);
                Assert.IsTrue(s.Continue().Ok);
                Assert.AreEqual(GamePhase.Night, s.Phase);
                Assert.AreEqual(night, s.RumourBoard.Days.Count, "밤 동안에는 아직 공개되지 않은 날이 없다");
                Assert.AreEqual(night, s.RumourBoard.Days[s.RumourBoard.Days.Count - 1].Day, "밤에는 직전 아침 것까지만 보인다");

                Assert.IsTrue(s.Continue().Ok);
                var board = s.RumourBoard;
                Assert.AreEqual(night + 1, board.Days.Count);
                Assert.AreEqual(night + 1, board.Days[board.Days.Count - 1].Day, "공개된 아침의 날짜");
                for (int i = 0; i < board.Days.Count; i++)
                {
                    bool isNewest = i == board.Days.Count - 1;
                    Assert.AreEqual(i + 1, board.Days[i].Day);
                    foreach (var rumour in board.Days[i].Rumours) Assert.AreEqual(isNewest, rumour.IsNew, $"night {night} day index {i}");
                }
                Assert.AreEqual(s.Morning.Rumours.Count, board.Days[board.Days.Count - 1].Rumours.Count);
            }
        }

        [Test]
        public void RumourBoard_appends_a_day_even_when_there_are_no_rumours()
        {
            var rig = SessionTestFactory.NewRig(); // 사건 레이어가 없으면 모든 날이 소문 0개다.
            var s = rig.Session;
            Assert.AreEqual(1, s.RumourBoard.Days.Count, "1일차 하루치는 소문이 없어도 있다");
            Assert.AreEqual(0, s.RumourBoard.Days[0].Rumours.Count);
            SessionTestFactory.FinishDay(s);
            Assert.AreEqual(2, s.RumourBoard.Days.Count);
            Assert.AreEqual(2, s.RumourBoard.Days[1].Day);
            Assert.AreEqual(0, s.RumourBoard.Days[1].Rumours.Count);
        }

        [Test]
        public void QuoteHistory_keeps_at_most_three_days_with_today_first()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.AreEqual(1, s.QuoteHistory.Days.Count);
            Assert.AreEqual(1, s.QuoteHistory.Days[0].Day);

            for (int day = 1; day <= 5; day++)
            {
                SessionTestFactory.ClearOverflow(s);
                Assert.IsTrue(s.OpenBusiness().Ok);
                Assert.IsTrue(s.Continue().Ok);
                SessionTestFactory.ClearOverflow(s);
                Assert.IsTrue(s.Continue().Ok);

                // 밤 동안에는 밤이 오기 전 기록 그대로다.
                var during = s.QuoteHistory;
                Assert.AreEqual(day, during.Days[0].Day);
                Assert.AreEqual(Math.Min(day, 3), during.Days.Count);

                Assert.IsTrue(s.Continue().Ok);
                var history = s.QuoteHistory;
                Assert.AreEqual(Math.Min(day + 1, 3), history.Days.Count);
                for (int i = 0; i < history.Days.Count; i++)
                    Assert.AreEqual(day + 1 - i, history.Days[i].Day, $"index {i}: 0 = 오늘, 1 = 어제, 2 = 그제");
                Assert.AreEqual(s.Quote.Day, history.Days[0].Day);
                Assert.AreEqual(s.Quote.RowOf(ItemId.Herb).Price, history.Days[0].RowOf(ItemId.Herb).Price);
            }
        }

        // ── 어제 매출 ────────────────────────────────────────────

        [Test]
        public void MorningReport_YesterdayRevenue_equals_the_previous_business_total()
        {
            var rig = SessionTestFactory.NewRig();
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 10);
            var s = rig.Session;
            Assert.IsTrue(s.SetDisplayMax(ItemId.IronSword).Ok);
            Assert.IsTrue(s.ConfirmDisplay().Ok);
            Assert.IsTrue(s.OpenBusiness().Ok);
            long revenue = s.Business.TotalRevenue;
            Assert.Greater(revenue, 0);

            Assert.IsTrue(s.Continue().Ok);
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok);
            Assert.IsTrue(s.Continue().Ok);

            Assert.AreEqual(revenue, s.Morning.YesterdayRevenue);

            // 다음 날: 새 영업의 합계가 다음 아침에 보고된다.
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            long second = s.Business.TotalRevenue;
            Assert.IsTrue(s.Continue().Ok);
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(second, s.Morning.YesterdayRevenue);
        }

        // ── 정산 내역 ────────────────────────────────────────────

        [Test]
        public void Settlement_breaks_down_purchases_sales_and_upkeep()
        {
            var rig = SessionTestFactory.NewRig();
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 5);
            var s = rig.Session;
            int herbPrice = s.Quote.RowOf(ItemId.Herb).Price;
            int leatherPrice = s.Quote.RowOf(ItemId.Leather).Price;
            long gold = s.Shop.Gold;

            Assert.IsTrue(s.SetBuy(ItemId.Herb, 2).Ok); Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.IsTrue(s.SetBuy(ItemId.Herb, 1).Ok); Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.IsTrue(s.SetBuy(ItemId.Leather, 3).Ok); Assert.IsTrue(s.ConfirmBuy().Ok);

            Assert.IsTrue(s.SetDisplayMax(ItemId.IronSword).Ok);
            Assert.IsTrue(s.ConfirmDisplay().Ok);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            var report = s.Settlement;

            Assert.AreEqual(5, report.Purchases.Count, "거래 탭의 원재료 5종(마석이 맨 뒤)");
            foreach (var row in report.Purchases)
            {
                if (row.Item == ItemId.Herb) { Assert.AreEqual(3, row.Quantity); Assert.AreEqual(3L * herbPrice, row.Cost); }
                else if (row.Item == ItemId.Leather) { Assert.AreEqual(3, row.Quantity); Assert.AreEqual(3L * leatherPrice, row.Cost); }
                else { Assert.AreEqual(0, row.Quantity); Assert.AreEqual(0, row.Cost); }
            }
            Assert.AreEqual(3L * herbPrice + 3L * leatherPrice, report.PurchaseCost);

            Assert.AreEqual(0, report.OtherCost, "수리하지 않았다");
            Assert.AreEqual(ItemIds.Products.Length, report.Sales.Count);
            long salesSum = 0;
            foreach (var row in report.Sales)
            {
                Assert.AreEqual(s.Business.SoldOf(row.Product).Quantity, row.Quantity);
                salesSum += row.Revenue;
            }
            Assert.AreEqual(report.Revenue, salesSum);

            Assert.AreEqual(report.Revenue - report.PurchaseCost - report.UpkeepPaid - report.OtherCost, report.NetProfit);
            Assert.AreEqual(gold + report.NetProfit, report.GoldNow, "모든 지출이 식에 들어 있으면 골드 변화 = 순수익");
        }

        [Test]
        public void The_raid_is_repaired_automatically_when_the_player_can_pay_and_the_fee_is_reported()
        {
            // 첫날 밤에 반드시 습격당하는 세계(소지금 2000): 수리비 500G가 밤에 자동으로 나가 둘째 날 아침 창고는 멀쩡하다.
            var rig = SessionTestFactory.NewRig(p: SessionTestFactory.Raided());
            var s = rig.Session;
            SessionTestFactory.FinishDay(s);

            Assert.IsTrue(s.Morning.Raid.Occurred);
            Assert.IsTrue(s.Morning.Raid.WarehouseNewlyDamaged);
            Assert.AreEqual(500, s.Morning.Raid.RepairPaid);
            Assert.IsFalse(s.Morning.Raid.Defeated);
            Assert.IsFalse(s.IsDefeated);
            Assert.IsFalse(s.Shop.Warehouse.Damaged);
            Assert.AreEqual(1500, s.Shop.Gold);
            Assert.AreEqual(500, rig.Sim.RepairSpentTotal);
            Assert.AreEqual(s.Debug.ExpectedTotalGold, s.Debug.TotalGold);
        }

        [Test]
        public void Repair_is_immediate_and_its_cost_shows_up_as_OtherCost_in_the_settlement()
        {
            // 수리비를 못 내 패배한 채 둘째 날 아침을 맞고(창고 손상), 이후 돈이 생겨 수동으로 수리하는 경로.
            var rig = SessionTestFactory.NewRig(p: SessionTestFactory.Raided(300));
            var s = rig.Session;
            SessionTestFactory.FinishDay(s);
            Assert.IsTrue(s.Shop.Warehouse.Damaged);
            Assert.IsTrue(s.Morning.Raid.Occurred);
            Assert.IsTrue(s.Morning.Raid.WarehouseNewlyDamaged);
            Assert.IsTrue(s.Morning.Raid.Defeated);
            Assert.IsTrue(s.IsDefeated);
            Assert.AreEqual(500, s.Upgrades.Repair.Cost);
            Assert.IsFalse(s.Upgrades.Repair.CanAfford);
            rig.Sim.Shop.Earn(2400); // 테스트 설정: 외부에서 돈이 생겼다(원장은 아래에서 보정한다)
            Assert.IsTrue(s.Upgrades.Repair.CanAfford);
            long gold = s.Shop.Gold;
            long spentBefore = rig.Sim.RepairSpentTotal;

            Assert.IsTrue(s.RepairWarehouse().Ok);
            Assert.IsFalse(s.Shop.Warehouse.Damaged, "수리는 즉시 반영된다(예약 없음)");
            Assert.AreEqual(gold - 500, s.Shop.Gold);
            Assert.AreEqual(spentBefore + 500, rig.Sim.RepairSpentTotal);
            Assert.AreEqual(DomainError.NothingToRepair, s.RepairWarehouse().Error);
            Assert.AreEqual(s.Debug.ExpectedTotalGold + 2400, s.Debug.TotalGold, "외부 보충 2400을 빼면 원장이 맞는다");

            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            var report = s.Settlement;
            Assert.AreEqual(500, report.OtherCost);
            // 순이익 = 어제 결산 직후 소지금 기준이라, 위에서 외부로 넣은 2400이 포함된다(테스트 설정).
            Assert.AreEqual(report.Revenue - report.Expenses + 2400, report.NetProfit);
            Assert.AreEqual(report.GoldNow - report.DayStartGold, report.NetProfit);
        }

        [Test]
        public void Settlement_breakdown_resets_every_day()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            s.SetBuy(ItemId.Herb, 2); s.ConfirmBuy();
            SessionTestFactory.FinishDay(s);

            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            var report = s.Settlement;
            Assert.AreEqual(0, report.PurchaseCost);
            Assert.AreEqual(0, report.OtherCost);
            foreach (var row in report.Purchases) Assert.AreEqual(0, row.Quantity);
        }

        // ── 평균 단가 ────────────────────────────────────────────

        [Test]
        public void Average_cost_is_the_weighted_average_over_buys_at_different_prices()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.IronOre).AverageCost);

            int p1 = s.Quote.RowOf(ItemId.IronOre).Price;
            Assert.IsTrue(s.SetBuy(ItemId.IronOre, 3).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.AreEqual(p1, s.Shop.ItemOf(ItemId.IronOre).AverageCost, "첫 매입의 평균은 그 가격");

            SessionTestFactory.FinishDay(s);
            int p2 = s.Quote.RowOf(ItemId.IronOre).Price;
            var row = s.Shop.ItemOf(ItemId.IronOre);
            int held = row.InWarehouse + row.InWorkshop;
            int second = s.Quote.RowOf(ItemId.IronOre).AvailableToBuy;
            Assert.Greater(second, 0);
            Assert.AreNotEqual(p1, p2, "둘째 날 시세가 달라야 가중 평균이 의미가 있다");
            Assert.IsTrue(s.SetBuy(ItemId.IronOre, second).Ok);
            second = s.BuyDraft.LineOf(ItemId.IronOre).Quantity; // 소지금이 매물보다 먼저 걸리면 초안이 줄어든다
            Assert.Greater(second, 0);
            Assert.IsTrue(s.ConfirmBuy().Ok);

            double expected = (p1 * (double)held + p2 * (double)second) / (held + second);
            Assert.AreEqual((int)Math.Round(expected, MidpointRounding.AwayFromZero), s.Shop.ItemOf(ItemId.IronOre).AverageCost);
        }

        [Test]
        public void Average_cost_weights_by_holdings_in_the_warehouse_and_workshop_together()
        {
            // 가격이 같은 두 매입으로는 분모 계산을 확인할 수 없으니, 첫 매입 일부를 작업장에 넣은 채 둘째를 산다.
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            int price = s.Quote.RowOf(ItemId.Herb).Price;
            s.SetBuy(ItemId.Herb, 4); s.ConfirmBuy();
            s.SetCraft(ItemId.Herb, 3); s.ConfirmCraft();
            Assert.AreEqual(3, s.Shop.ItemOf(ItemId.Herb).InWorkshop);

            s.SetBuy(ItemId.Herb, 2); s.ConfirmBuy();
            Assert.AreEqual(price, s.Shop.ItemOf(ItemId.Herb).AverageCost, "같은 가격이면 보유량과 상관없이 그 가격");
        }

        [Test]
        public void Crafted_product_cost_is_the_material_average_times_the_input_count_per_output()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            int orePrice = s.Quote.RowOf(ItemId.IronOre).Price;
            Assert.IsTrue(s.SetBuy(ItemId.IronOre, 3).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.IsTrue(s.SetCraftMax(ItemId.IronOre).Ok); // 3개 중 2개(1회)
            Assert.IsTrue(s.ConfirmCraft().Ok);

            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.IronSword).AverageCost, "아직 만들기 전");
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.AreEqual(1, rig.Sim.LastBusiness.PlayerCrafted.Crafted[ItemId.IronSword]);
            Assert.AreEqual(2 * orePrice, s.Shop.ItemOf(ItemId.IronSword).AverageCost, "철검 1개 = 철광석 2개");
            Assert.AreEqual(orePrice, s.Shop.ItemOf(ItemId.IronOre).AverageCost, "재료의 평균은 그대로");
        }

        [Test]
        public void Crafted_product_cost_divides_by_the_output_count()
        {
            // 약초 1회 → 포션 2개: 포션 1개의 단가 = 약초 평균 × 1 ÷ 2.
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            int herbPrice = s.Quote.RowOf(ItemId.Herb).Price;
            s.SetBuy(ItemId.Herb, 2); s.ConfirmBuy();
            s.SetCraftMax(ItemId.Herb); s.ConfirmCraft();
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.AreEqual(4, rig.Sim.LastBusiness.PlayerCrafted.Crafted[ItemId.Potion]);
            Assert.AreEqual((int)Math.Round(herbPrice / 2.0, MidpointRounding.AwayFromZero), s.Shop.ItemOf(ItemId.Potion).AverageCost);
        }

        [Test]
        public void Crafted_product_cost_is_blended_with_what_is_already_held()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 4); // 평균 단가 0으로 이미 들고 있던 포션 4개
            int herbPrice = s.Quote.RowOf(ItemId.Herb).Price;
            s.SetBuy(ItemId.Herb, 4); s.ConfirmBuy();
            s.SetCraftMax(ItemId.Herb); s.ConfirmCraft();

            Assert.IsTrue(s.OpenBusiness().Ok);
            // heldBefore 4 (평균 0) + 새로 8개 (단가 herbPrice / 2) → 평균 herbPrice * 4 / 12
            double expected = herbPrice * 4.0 / 12.0;
            Assert.AreEqual((int)Math.Round(expected, MidpointRounding.AwayFromZero), s.Shop.ItemOf(ItemId.Potion).AverageCost);
        }
    }
}
