using System;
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
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.IsNotNull(s.RumourBoard);
            Assert.AreEqual(0, s.RumourBoard.Days.Count, "1일차에는 비어 있다");

            for (int night = 1; night <= 3; night++)
            {
                SessionTestFactory.ClearOverflow(s);
                Assert.IsTrue(s.OpenBusiness().Ok);
                Assert.IsTrue(s.Continue().Ok);
                SessionTestFactory.ClearOverflow(s);
                Assert.IsTrue(s.Continue().Ok);
                Assert.AreEqual(GamePhase.Night, s.Phase);
                Assert.AreEqual(night - 1, s.RumourBoard.Days.Count, "밤 동안에는 아직 공개되지 않은 날이 없다");

                Assert.IsTrue(s.Continue().Ok);
                var board = s.RumourBoard;
                Assert.AreEqual(night, board.Days.Count);
                Assert.AreEqual(night + 1, board.Days[board.Days.Count - 1].Day, "공개된 아침의 날짜");
                for (int i = 0; i < board.Days.Count; i++)
                {
                    bool isNewest = i == board.Days.Count - 1;
                    Assert.Greater(board.Days[i].Rumours.Count, 0);
                    foreach (var rumour in board.Days[i].Rumours) Assert.AreEqual(isNewest, rumour.IsNew, $"night {night} day index {i}");
                }
                Assert.AreEqual(s.Morning.Rumours.Count, board.Days[board.Days.Count - 1].Rumours.Count);
            }
        }

        [Test]
        public void RumourBoard_appends_a_day_even_when_there_are_no_rumours()
        {
            var rig = SessionTestFactory.NewRig(withPhrases: false);
            var s = rig.Session;
            SessionTestFactory.FinishDay(s);
            Assert.AreEqual(1, s.RumourBoard.Days.Count);
            Assert.AreEqual(2, s.RumourBoard.Days[0].Day);
            Assert.AreEqual(0, s.RumourBoard.Days[0].Rumours.Count);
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
        public void Settlement_breaks_down_purchases_sales_and_other_costs()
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

            long expandCost = s.Upgrades.ZoneOf(ExpansionZone.Workshop).NextCost;
            long researchCost = s.Upgrades.ResearchOf(ItemId.IronSword).NextCost;
            Assert.IsTrue(s.Expand(ExpansionZone.Workshop).Ok);
            Assert.IsTrue(s.Research(ItemId.IronSword).Ok);

            Assert.IsTrue(s.SetDisplayMax(ItemId.IronSword).Ok);
            Assert.IsTrue(s.ConfirmDisplay().Ok);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            var report = s.Settlement;

            Assert.AreEqual(ItemIds.Materials.Length, report.Purchases.Count);
            foreach (var row in report.Purchases)
            {
                if (row.Item == ItemId.Herb) { Assert.AreEqual(3, row.Quantity); Assert.AreEqual(3L * herbPrice, row.Cost); }
                else if (row.Item == ItemId.Leather) { Assert.AreEqual(3, row.Quantity); Assert.AreEqual(3L * leatherPrice, row.Cost); }
                else { Assert.AreEqual(0, row.Quantity); Assert.AreEqual(0, row.Cost); }
            }
            Assert.AreEqual(3L * herbPrice + 3L * leatherPrice, report.PurchaseCost);

            Assert.AreEqual(expandCost + researchCost, report.OtherCost);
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
        public void Settlement_breakdown_resets_every_day()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            s.SetBuy(ItemId.Herb, 2); s.ConfirmBuy();
            s.Expand(ExpansionZone.Counter);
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
            Assert.IsTrue(s.SetBuy(ItemId.IronOre, 4).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.AreEqual(p1, s.Shop.ItemOf(ItemId.IronOre).AverageCost, "첫 매입의 평균은 그 가격");

            SessionTestFactory.FinishDay(s);
            int p2 = s.Quote.RowOf(ItemId.IronOre).Price;
            var row = s.Shop.ItemOf(ItemId.IronOre);
            int held = row.InWarehouse + row.InWorkshop;
            Assert.IsTrue(s.SetBuy(ItemId.IronOre, 6).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);

            double expected = held + 6 > 0 ? (p1 * (double)held + p2 * 6.0) / (held + 6) : 0;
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
        public void Crafted_product_cost_is_the_material_average_times_the_input_count()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            int orePrice = s.Quote.RowOf(ItemId.IronOre).Price;
            Assert.IsTrue(s.SetBuy(ItemId.IronOre, 6).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.IsTrue(s.SetCraftMax(ItemId.IronOre).Ok);
            Assert.IsTrue(s.ConfirmCraft().Ok);

            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.IronSword).AverageCost, "아직 만들기 전");
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.AreEqual(3, rig.Sim.LastBusiness.Craft.Crafted[ItemId.IronSword]);
            Assert.AreEqual(2 * orePrice, s.Shop.ItemOf(ItemId.IronSword).AverageCost, "철검 1개 = 철광석 2개");
            Assert.AreEqual(orePrice, s.Shop.ItemOf(ItemId.IronOre).AverageCost, "재료의 평균은 그대로");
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
            // heldBefore 4 (평균 0) + 새로 4개 (단가 herbPrice) → 평균 herbPrice / 2
            double expected = herbPrice * 4.0 / 8.0;
            Assert.AreEqual((int)Math.Round(expected, MidpointRounding.AwayFromZero), s.Shop.ItemOf(ItemId.Potion).AverageCost);
        }
    }
}
