using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    [TestFixture]
    public class GameSessionBuyTests
    {
        static SimulationParameters Poor(long gold) => new SimulationParameters { InitialPlayerGold = gold };

        [Test]
        public void Buy_draft_starts_at_zero_for_every_material()
        {
            var rig = SessionTestFactory.NewRig();
            var draft = rig.Session.BuyDraft;
            Assert.AreEqual(ItemIds.Materials.Length, draft.Lines.Count);
            foreach (var line in draft.Lines)
            {
                Assert.AreEqual(0, line.Quantity);
                Assert.AreEqual(0, line.Cost);
                Assert.AreEqual(rig.Session.Quote.RowOf(line.Material).AvailableToBuy, line.AvailableToBuy);
            }
            Assert.AreEqual(0, draft.TotalCost);
            Assert.AreEqual(0, draft.TotalUnits);
            Assert.AreEqual(rig.Session.Shop.Gold, draft.GoldAfter);
            Assert.AreEqual(DomainError.InvalidQuantity, draft.CanConfirm.Error, "빈 초안은 확정할 수 없다");
        }

        [Test]
        public void SetBuy_rejects_negatives_and_non_materials_and_clamps_to_the_maximum()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;

            Assert.AreEqual(DomainError.InvalidQuantity, s.SetBuy(ItemId.Herb, -1).Error);
            Assert.AreEqual(DomainError.NotAMaterial, s.SetBuy(ItemId.Potion, 1).Error);
            Assert.AreEqual(DomainError.NotAMaterial, s.SetBuy((ItemId)99, 1).Error);
            Assert.AreEqual(DomainError.NotAMaterial, s.SetBuyMax(ItemId.IronSword).Error);
            Assert.AreEqual(0, s.BuyDraft.TotalUnits);

            int quota = s.Quote.RowOf(ItemId.Herb).AvailableToBuy;
            Assert.IsTrue(s.SetBuy(ItemId.Herb, quota + 1000).Ok);
            Assert.AreEqual(quota, s.BuyDraft.LineOf(ItemId.Herb).Quantity, "길드 할당 잔여를 넘지 않는다");
            Assert.IsTrue(s.SetBuy(ItemId.Herb, 0).Ok);
            Assert.AreEqual(0, s.BuyDraft.LineOf(ItemId.Herb).Quantity);
        }

        [Test]
        public void Preview_math_adds_up()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            var shop = s.Shop;

            Assert.IsTrue(s.SetBuy(ItemId.IronOre, 5).Ok);
            Assert.IsTrue(s.SetBuy(ItemId.Herb, 7).Ok);
            var draft = s.BuyDraft;

            int ironPrice = s.Quote.RowOf(ItemId.IronOre).Price;
            int herbPrice = s.Quote.RowOf(ItemId.Herb).Price;
            Assert.AreEqual(5L * ironPrice, draft.LineOf(ItemId.IronOre).Cost);
            Assert.AreEqual(7L * herbPrice, draft.LineOf(ItemId.Herb).Cost);
            Assert.AreEqual(5L * ironPrice + 7L * herbPrice, draft.TotalCost);
            Assert.AreEqual(12, draft.TotalUnits);
            Assert.AreEqual(shop.Gold - draft.TotalCost, draft.GoldAfter);
            Assert.AreEqual(shop.Warehouse.Used + 12, draft.WarehouseUsedAfter, "산 재료는 전부 창고로 들어온다");
            Assert.AreEqual(shop.Warehouse.EffectiveCapacity, draft.WarehouseCapacity);
            Assert.IsTrue(draft.CanConfirm.Ok);

            // 미리보기만으로는 아무것도 사지 않았다.
            Assert.AreEqual(shop.Gold, s.Shop.Gold);
            Assert.AreEqual(0, s.Shop.Workshop.Used);
        }

        [Test]
        public void Buying_is_capped_by_the_free_warehouse_space_and_lands_in_the_warehouse_only()
        {
            // 창고 10칸: 길드 할당이 더 많아도 매입은 창고 빈 자리를 넘지 못한다.
            var p = new SimulationParameters { InitialCraftCapacity = 5, InitialWarehouseCapacity = 10 };
            var rig = SessionTestFactory.NewRig(p: p);
            var s = rig.Session;
            int free = s.Shop.Warehouse.EffectiveCapacity - s.Shop.Warehouse.Used;
            int quotaSum = 0;
            foreach (var material in ItemIds.Materials) quotaSum += s.Quote.RowOf(material).AvailableToBuy;
            Assert.Greater(quotaSum, free, "이 시드의 길드 할당은 창고 빈 자리보다 많다");

            foreach (var material in ItemIds.Materials) Assert.IsTrue(s.SetBuyMax(material).Ok);
            var draft = s.BuyDraft;
            Assert.AreEqual(free, draft.TotalUnits, "총 수량은 창고 빈 자리에서 멈춘다");
            Assert.AreEqual(draft.WarehouseCapacity, draft.WarehouseUsedAfter);
            Assert.IsTrue(draft.CanConfirm.Ok);

            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.AreEqual(0, s.Shop.Warehouse.Overflow, "매입으로는 과적이 생기지 않는다");
            Assert.AreEqual(0, s.Shop.Workshop.Used, "작업장은 건드리지 않는다");
            foreach (var material in ItemIds.Materials) Assert.AreEqual(0, s.Shop.ItemOf(material).InWorkshop);

            // 창고가 찼으면 더 담을 수 없다.
            foreach (var material in ItemIds.Materials) Assert.IsTrue(s.SetBuyMax(material).Ok);
            Assert.AreEqual(0, s.BuyDraft.TotalUnits);
        }

        [Test]
        public void ValidateBuyDraft_rejects_a_total_over_the_free_warehouse_space()
        {
            var p = new SimulationParameters { InitialCraftCapacity = 5, InitialWarehouseCapacity = 10 };
            var rig = SessionTestFactory.NewRig(p: p);
            var s = rig.Session;
            int free = s.Shop.Warehouse.EffectiveCapacity - s.Shop.Warehouse.Used;

            Assert.IsTrue(s.SetBuy(ItemId.Herb, free).Ok);
            Assert.IsTrue(s.BuyDraft.CanConfirm.Ok);

            // 초안을 세운 뒤 세션 밖에서 창고가 찼다 — 합계가 빈 자리를 넘는다.
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 1);
            string before = SessionTestFactory.Fingerprint(rig);
            int events = rig.ChangedCount;
            Assert.AreEqual(DomainError.WouldOverflow, s.BuyDraft.CanConfirm.Error);
            Assert.AreEqual(DomainError.WouldOverflow, s.ConfirmBuy().Error);
            Assert.AreEqual(events, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));
        }

        [Test]
        public void SetBuyMax_leaves_room_for_the_other_lines_cost()
        {
            var rig = SessionTestFactory.NewRig(p: Poor(100));
            var s = rig.Session;
            int ironPrice = s.Quote.RowOf(ItemId.IronOre).Price;
            int leatherPrice = s.Quote.RowOf(ItemId.Leather).Price;
            int ironQuota = s.Quote.RowOf(ItemId.IronOre).AvailableToBuy;
            int leatherQuota = s.Quote.RowOf(ItemId.Leather).AvailableToBuy;

            Assert.IsTrue(s.SetBuy(ItemId.IronOre, 5).Ok);
            Assert.IsTrue(s.SetBuyMax(ItemId.Leather).Ok);
            long left = 100 - 5L * ironPrice;
            Assert.AreEqual((int)Math.Min(leatherQuota, left / leatherPrice), s.BuyDraft.LineOf(ItemId.Leather).Quantity);
            Assert.LessOrEqual(s.BuyDraft.TotalCost, 100);

            // 이미 세운 줄의 최대값도 다른 줄을 반영한다: 가죽을 늘리면 철광석이 더 못 늘어난다.
            int ironMax = s.BuyDraft.LineOf(ItemId.IronOre).MaxQuantity;
            long otherCost = s.BuyDraft.LineOf(ItemId.Leather).Cost;
            Assert.AreEqual((int)Math.Min(ironQuota, (100 - otherCost) / ironPrice), ironMax);

            // 어떤 순서로 [Max]를 눌러도 총비용은 골드를 넘지 않는다.
            foreach (var material in ItemIds.Materials) s.SetBuyMax(material);
            Assert.LessOrEqual(s.BuyDraft.TotalCost, 100);
            Assert.IsTrue(s.BuyDraft.CanConfirm.Ok);
        }

        [Test]
        public void SetBuy_after_other_lines_is_clamped_by_the_remaining_gold()
        {
            var rig = SessionTestFactory.NewRig(p: Poor(100));
            var s = rig.Session;

            Assert.IsTrue(s.SetBuy(ItemId.Herb, 5).Ok);
            long spentOnHerb = s.BuyDraft.LineOf(ItemId.Herb).Cost;
            Assert.IsTrue(s.SetBuy(ItemId.Foodstuff, 1000).Ok);
            long foodPrice = s.Quote.RowOf(ItemId.Foodstuff).Price;
            Assert.AreEqual((int)Math.Min(s.Quote.RowOf(ItemId.Foodstuff).AvailableToBuy, (100 - spentOnHerb) / foodPrice),
                s.BuyDraft.LineOf(ItemId.Foodstuff).Quantity);
            Assert.Greater(s.BuyDraft.LineOf(ItemId.Foodstuff).Quantity, 0);
            Assert.LessOrEqual(s.BuyDraft.TotalCost, 100);
        }

        [Test]
        public void ConfirmBuy_applies_the_whole_draft_and_clears_it()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            long goldBefore = s.Shop.Gold;
            long adventurerBefore = s.Debug.AdventurerCash;
            int ironQuota = s.Quote.RowOf(ItemId.IronOre).AvailableToBuy;

            s.SetBuy(ItemId.IronOre, 4);
            s.SetBuy(ItemId.Herb, 3);
            long cost = s.BuyDraft.TotalCost;
            Assert.IsTrue(s.ConfirmBuy().Ok);

            Assert.AreEqual(goldBefore - cost, s.Shop.Gold);
            Assert.AreEqual(4, s.Shop.ItemOf(ItemId.IronOre).InWarehouse);
            Assert.AreEqual(3, s.Shop.ItemOf(ItemId.Herb).InWarehouse);
            Assert.AreEqual(ironQuota - 4, s.Quote.RowOf(ItemId.IronOre).AvailableToBuy, "산 만큼 오늘 할당이 줄어든다");
            Assert.AreEqual(0, s.BuyDraft.TotalUnits, "확정하면 초안은 0으로 돌아간다");
            Assert.AreEqual(adventurerBefore + cost, s.Debug.AdventurerCash, "낸 골드는 모험가에게 간다(폐쇄계의 이동)");
            Assert.AreEqual(s.Debug.ExpectedTotalGold, s.Debug.TotalGold);
        }

        [Test]
        public void ConfirmBuy_is_all_or_nothing_when_one_line_has_become_unaffordable()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;

            s.SetBuy(ItemId.IronOre, 5);
            s.SetBuy(ItemId.Leather, 5);
            s.SetBuy(ItemId.Herb, 5);
            long total = s.BuyDraft.TotalCost;
            Assert.IsTrue(s.BuyDraft.CanConfirm.Ok);

            // 초안을 세운 뒤 도메인 쪽에서 골드가 줄었다(세션 밖의 사건) — 합계가 골드를 넘는다.
            rig.Sim.Shop.Spend(rig.Sim.Shop.Gold - total + 1);
            string before = SessionTestFactory.Fingerprint(rig);
            int events = rig.ChangedCount;

            Assert.AreEqual(DomainError.NotEnoughGold, s.BuyDraft.CanConfirm.Error);
            var result = s.ConfirmBuy();
            Assert.AreEqual(DomainError.NotEnoughGold, result.Error);
            Assert.AreEqual(events, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig), "한 줄도 사지 않았다");
            Assert.AreEqual(0, s.Shop.Workshop.Used);
        }

        [Test]
        public void ConfirmBuy_rejects_a_line_over_the_daily_quota_without_buying_the_others()
        {
            // 할당은 sim 안에서만 줄어든다: 세션 초안을 세운 뒤 같은 재료를 도메인에서 직접 사 버리면 잔여가 초안보다 작아진다.
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            int quota = s.Quote.RowOf(ItemId.Herb).AvailableToBuy;

            s.SetBuy(ItemId.Herb, quota);
            s.SetBuy(ItemId.IronOre, 2);
            rig.Sim.Buy(ItemId.Herb, 1);
            string before = SessionTestFactory.Fingerprint(rig);

            Assert.AreEqual(DomainError.QuotaExceeded, s.ConfirmBuy().Error);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig), "철광석도 사지 않았다");
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.IronOre).InWorkshop);
        }

        [Test]
        public void Spending_gold_elsewhere_pulls_the_draft_back_within_budget()
        {
            var rig = SessionTestFactory.NewRig(p: Poor(600));
            var s = rig.Session;
            foreach (var material in ItemIds.Materials) s.SetBuyMax(material);
            Assert.Greater(s.BuyDraft.TotalCost, 200);

            Assert.IsTrue(s.Expand(ExpansionZone.Workshop).Ok); // 170 골드
            Assert.LessOrEqual(s.BuyDraft.TotalCost, s.Shop.Gold, "확장으로 줄어든 예산에 맞게 초안이 다시 잡힌다");
            Assert.IsTrue(s.BuyDraft.CanConfirm.Ok);
        }

        [Test]
        public void Unconfirmed_drafts_are_discarded_when_business_opens()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            long gold = s.Shop.Gold;

            s.SetBuy(ItemId.IronOre, 5);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok); // Business → Settlement
            var settlement = s.Settlement;
            Assert.AreEqual(0, settlement.PurchaseCost, "확정하지 않은 초안은 사지 않은 것이다");
            Assert.AreEqual(gold + settlement.Revenue - settlement.UpkeepPaid, settlement.GoldNow);

            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok); // → Night
            Assert.IsTrue(s.Continue().Ok); // → ShopOps
            Assert.AreEqual(GamePhase.ShopOps, s.Phase);
            Assert.AreEqual(0, s.BuyDraft.TotalUnits, "다음 날 초안은 0에서 시작한다");
        }
    }
}
