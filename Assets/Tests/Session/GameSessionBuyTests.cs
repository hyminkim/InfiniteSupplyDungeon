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
            Assert.AreEqual(ShopCatalog.TradeMaterials.Count, draft.Lines.Count, "마석도 R&D 연구비로 사므로 매입 줄에 들어간다");
            Assert.AreEqual(5, draft.Lines.Count);
            Assert.AreEqual(ItemId.ManaStone, draft.Lines[4].Material, "마석은 맨 마지막 줄");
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

            Assert.IsTrue(s.SetBuy(ItemId.IronOre, 2).Ok);
            Assert.IsTrue(s.SetBuy(ItemId.Herb, 5).Ok);
            var draft = s.BuyDraft;

            int ironPrice = s.Quote.RowOf(ItemId.IronOre).Price;
            int herbPrice = s.Quote.RowOf(ItemId.Herb).Price;
            Assert.AreEqual(2L * ironPrice, draft.LineOf(ItemId.IronOre).Cost);
            Assert.AreEqual(5L * herbPrice, draft.LineOf(ItemId.Herb).Cost);
            Assert.AreEqual(2L * ironPrice + 5L * herbPrice, draft.TotalCost);
            Assert.AreEqual(7, draft.TotalUnits);
            Assert.AreEqual(shop.Gold - draft.TotalCost, draft.GoldAfter);
            Assert.AreEqual(shop.Warehouse.Used + 7, draft.WarehouseUsedAfter, "산 재료는 전부 창고로 들어온다");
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
            var p = new SimulationParameters { InitialCapCraft = 5, InitialCapWarehouse = 10, InitialPlayerGold = 20000 }; // 골드가 먼저 걸리지 않게 넉넉히
            var rig = SessionTestFactory.NewRig(p: p);
            var s = rig.Session;
            int free = s.Shop.Warehouse.EffectiveCapacity - s.Shop.Warehouse.Used;
            int quotaSum = 0;
            foreach (var material in ShopCatalog.CraftMaterials) quotaSum += s.Quote.RowOf(material).AvailableToBuy;
            Assert.Greater(quotaSum, free, "1일 차 시장 매물은 창고 빈 자리보다 많다");

            foreach (var material in ShopCatalog.CraftMaterials) Assert.IsTrue(s.SetBuyMax(material).Ok);
            var draft = s.BuyDraft;
            Assert.AreEqual(free, draft.TotalUnits, "총 수량은 창고 빈 자리에서 멈춘다");
            Assert.AreEqual(draft.WarehouseCapacity, draft.WarehouseUsedAfter);
            Assert.IsTrue(draft.CanConfirm.Ok);

            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.AreEqual(0, s.Shop.Warehouse.Overflow, "매입으로는 과적이 생기지 않는다");
            Assert.AreEqual(0, s.Shop.Workshop.Used, "작업장은 건드리지 않는다");
            foreach (var material in ShopCatalog.CraftMaterials) Assert.AreEqual(0, s.Shop.ItemOf(material).InWorkshop);

            // 창고가 찼으면 더 담을 수 없다.
            foreach (var material in ShopCatalog.CraftMaterials) Assert.IsTrue(s.SetBuyMax(material).Ok);
            Assert.AreEqual(0, s.BuyDraft.TotalUnits);
        }

        [Test]
        public void ValidateBuyDraft_rejects_a_total_over_the_free_warehouse_space()
        {
            var p = new SimulationParameters { InitialCapCraft = 5, InitialCapWarehouse = 6 };
            var rig = SessionTestFactory.NewRig(p: p);
            var s = rig.Session;
            int free = s.Shop.Warehouse.EffectiveCapacity - s.Shop.Warehouse.Used;
            Assert.LessOrEqual(free, s.Quote.RowOf(ItemId.Herb).AvailableToBuy, "약초 매물이 창고 빈 자리를 채울 만큼 있다");

            Assert.IsTrue(s.SetBuy(ItemId.Herb, free).Ok);
            Assert.AreEqual(free, s.BuyDraft.LineOf(ItemId.Herb).Quantity);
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
            var rig = SessionTestFactory.NewRig(p: Poor(1000));
            var s = rig.Session;
            int ironPrice = s.Quote.RowOf(ItemId.IronOre).Price;
            int leatherPrice = s.Quote.RowOf(ItemId.Leather).Price;
            int ironQuota = s.Quote.RowOf(ItemId.IronOre).AvailableToBuy;
            int leatherQuota = s.Quote.RowOf(ItemId.Leather).AvailableToBuy;

            Assert.IsTrue(s.SetBuy(ItemId.IronOre, 2).Ok);
            Assert.IsTrue(s.SetBuyMax(ItemId.Leather).Ok);
            long left = 1000 - 2L * ironPrice;
            Assert.AreEqual((int)Math.Min(leatherQuota, left / leatherPrice), s.BuyDraft.LineOf(ItemId.Leather).Quantity);
            Assert.Less(s.BuyDraft.LineOf(ItemId.Leather).Quantity, leatherQuota, "남은 골드가 매물보다 먼저 걸린다");
            Assert.LessOrEqual(s.BuyDraft.TotalCost, 1000);

            // 이미 세운 줄의 최대값도 다른 줄을 반영한다: 가죽을 늘리면 철광석이 더 못 늘어난다.
            int ironMax = s.BuyDraft.LineOf(ItemId.IronOre).MaxQuantity;
            long otherCost = s.BuyDraft.LineOf(ItemId.Leather).Cost;
            Assert.AreEqual((int)Math.Min(ironQuota, (1000 - otherCost) / ironPrice), ironMax);

            // 어떤 순서로 [Max]를 눌러도 총비용은 골드를 넘지 않는다.
            foreach (var material in ShopCatalog.CraftMaterials) s.SetBuyMax(material);
            Assert.LessOrEqual(s.BuyDraft.TotalCost, 1000);
            Assert.IsTrue(s.BuyDraft.CanConfirm.Ok);
        }

        [Test]
        public void SetBuy_after_other_lines_is_clamped_by_the_remaining_gold()
        {
            var rig = SessionTestFactory.NewRig(p: Poor(500));
            var s = rig.Session;

            Assert.IsTrue(s.SetBuy(ItemId.Herb, 3).Ok);
            long spentOnHerb = s.BuyDraft.LineOf(ItemId.Herb).Cost;
            Assert.IsTrue(s.SetBuy(ItemId.Foodstuff, 1000).Ok);
            long foodPrice = s.Quote.RowOf(ItemId.Foodstuff).Price;
            Assert.AreEqual((int)Math.Min(s.Quote.RowOf(ItemId.Foodstuff).AvailableToBuy, (500 - spentOnHerb) / foodPrice),
                s.BuyDraft.LineOf(ItemId.Foodstuff).Quantity);
            Assert.Greater(s.BuyDraft.LineOf(ItemId.Foodstuff).Quantity, 0);
            Assert.LessOrEqual(s.BuyDraft.TotalCost, 500);
        }

        [Test]
        public void ConfirmBuy_applies_the_whole_draft_and_clears_it()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            long goldBefore = s.Shop.Gold;
            long adventurerBefore = s.Debug.MarketCash;
            int ironQuota = s.Quote.RowOf(ItemId.IronOre).AvailableToBuy;

            s.SetBuy(ItemId.IronOre, 2);
            s.SetBuy(ItemId.Herb, 3);
            long cost = s.BuyDraft.TotalCost;
            Assert.IsTrue(s.ConfirmBuy().Ok);

            Assert.AreEqual(goldBefore - cost, s.Shop.Gold);
            Assert.AreEqual(2, s.Shop.ItemOf(ItemId.IronOre).InWarehouse);
            Assert.AreEqual(3, s.Shop.ItemOf(ItemId.Herb).InWarehouse);
            Assert.AreEqual(ironQuota - 2, s.Quote.RowOf(ItemId.IronOre).AvailableToBuy, "산 만큼 오늘 할당이 줄어든다");
            Assert.AreEqual(0, s.BuyDraft.TotalUnits, "확정하면 초안은 0으로 돌아간다");
            Assert.AreEqual(adventurerBefore + cost, s.Debug.MarketCash, "낸 골드는 모험가에게 간다(폐쇄계의 이동)");
            Assert.AreEqual(s.Debug.ExpectedTotalGold, s.Debug.TotalGold);
        }

        [Test]
        public void ConfirmBuy_is_all_or_nothing_when_one_line_has_become_unaffordable()
        {
            var rig = SessionTestFactory.NewRig(p: Poor(2500));
            var s = rig.Session;

            s.SetBuy(ItemId.IronOre, 3);
            s.SetBuy(ItemId.Leather, 3);
            s.SetBuy(ItemId.Herb, 3);
            long total = s.BuyDraft.TotalCost;
            Assert.AreEqual(3 * (s.Quote.RowOf(ItemId.IronOre).Price + s.Quote.RowOf(ItemId.Leather).Price + s.Quote.RowOf(ItemId.Herb).Price), total);
            Assert.IsTrue(s.BuyDraft.CanConfirm.Ok);

            // 초안을 세운 뒤 도메인 쪽에서 골드가 줄었다(세션 밖의 사건: 식재료 7개) — 합계가 골드를 넘는다.
            rig.Sim.Buy(ItemId.Foodstuff, 7);
            Assert.Less(rig.Sim.Shop.Gold, total);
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

            Assert.AreEqual(DomainError.MarketSupplyExceeded, s.ConfirmBuy().Error);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig), "철광석도 사지 않았다");
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.IronOre).InWorkshop);
        }

        [Test]
        public void Spending_gold_elsewhere_pulls_the_draft_back_within_budget()
        {
            // 환경 피로도가 큰 세계(Raided)는 1일 차 원정이 실패해 반드시 습격당한다. 수리비(500G)를 못 내 창고가 손상된 채 둘째 날 아침을 연다.
            // 그 뒤 외부에서 돈이 생긴 것으로 치고(테스트 설정, 원장은 보지 않는다) 수리비 500G가 예산을 줄이는 상황을 만든다.
            var rig = SessionTestFactory.NewRig(p: SessionTestFactory.Raided(300));
            var s = rig.Session;
            SessionTestFactory.FinishDay(s);
            Assert.IsTrue(s.Shop.Warehouse.Damaged, "수리비를 못 내 창고가 손상된 채 남았다");
            Assert.IsTrue(s.IsDefeated);
            rig.Sim.Shop.Earn(1800);
            Assert.AreEqual(2100, s.Shop.Gold);

            foreach (var material in ShopCatalog.CraftMaterials) s.SetBuyMax(material);
            Assert.Greater(s.BuyDraft.TotalCost, 1400, "예산이 매물보다 먼저 걸린다");
            Assert.LessOrEqual(s.BuyDraft.TotalCost, 2100);

            Assert.IsTrue(s.RepairWarehouse().Ok); // 500 골드
            Assert.AreEqual(1600, s.Shop.Gold);
            Assert.LessOrEqual(s.BuyDraft.TotalCost, s.Shop.Gold, "수리로 줄어든 예산에 맞게 초안이 다시 잡힌다");
            Assert.IsTrue(s.BuyDraft.CanConfirm.Ok);
        }

        [Test]
        public void Unconfirmed_drafts_are_discarded_when_business_opens()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            long gold = s.Shop.Gold;

            s.SetBuy(ItemId.IronOre, 3);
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

        [Test]
        public void ManaStone_is_the_last_buy_line_and_the_session_buys_it_like_any_material()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            var mana = s.Quote.RowOf(ItemId.ManaStone);
            Assert.IsTrue(mana.IsMaterial);
            Assert.AreEqual(141, mana.Price, "200 × exp(−0.7 × (15/10 − 1)) — 마석은 구매력 지수가 없다");
            Assert.Greater(mana.AvailableToBuy, 1);

            // 마석은 R&D 연구비라 매입 줄의 맨 마지막에 있다.
            Assert.AreEqual(ItemId.ManaStone, s.BuyDraft.Lines[s.BuyDraft.Lines.Count - 1].Material);
            Assert.AreEqual(0, s.BuyDraft.LineOf(ItemId.ManaStone).Quantity, "LineOf로도 찾는다");

            long gold = s.Shop.Gold;
            Assert.IsTrue(s.SetBuy(ItemId.ManaStone, 2).Ok, "도메인이 지원하므로 세션도 막지 않는다");
            Assert.AreEqual(2, s.BuyDraft.TotalUnits);
            Assert.AreEqual(2L * mana.Price, s.BuyDraft.TotalCost);
            Assert.AreEqual(s.Shop.Warehouse.Used + 2, s.BuyDraft.WarehouseUsedAfter);
            Assert.IsTrue(s.BuyDraft.CanConfirm.Ok);

            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.AreEqual(gold - 2L * mana.Price, s.Shop.Gold);
            Assert.AreEqual(2, s.Shop.ItemOf(ItemId.ManaStone).InWarehouse);
            Assert.AreEqual(2, s.Shop.Warehouse.Used);
            Assert.AreEqual(mana.AvailableToBuy - 2, s.Quote.RowOf(ItemId.ManaStone).AvailableToBuy);
            Assert.AreEqual(mana.Price, s.Shop.ItemOf(ItemId.ManaStone).AverageCost);
            Assert.AreEqual(s.Debug.ExpectedTotalGold, s.Debug.TotalGold);

            // 마석은 레시피가 없어 작업장에 넣을 수 없다. 가공 줄도 4종뿐.
            Assert.IsTrue(s.SetCraftMax(ItemId.ManaStone).Ok);
            Assert.AreEqual(4, s.CraftDraft.Lines.Count);
            Assert.AreEqual(DomainError.InvalidQuantity, s.CraftDraft.CanConfirm.Error);
        }
    }
}
