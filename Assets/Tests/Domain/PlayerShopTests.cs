using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class PlayerShopTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;
        static readonly RecipeBook Recipes = RecipeBook.Default;

        // 창고에 재고를 넣고 그중 일부를 매대에 올린다. 골드는 움직이지 않는다.
        static void Stock(PlayerShop shop, ItemId item, int inWarehouse, int onCounter = 0)
        {
            shop.AddToWarehouse(item, inWarehouse + onCounter);
            if (onCounter > 0) shop.SetCounter(item, onCounter);
        }

        #region 매입: 작업장 → 창고 (§3.9)

        [Test]
        public void Buy_FillsWorkshopFirst_ThenWarehouse_AndPays()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, craftCapacity: 10);

            long cost = shop.Buy(ItemId.IronOre, 15, 10);

            Assert.AreEqual(150, cost);
            Assert.AreEqual(850, shop.Gold);
            Assert.AreEqual(10, shop.WorkshopOf(ItemId.IronOre));
            Assert.AreEqual(5, shop.WarehouseOf(ItemId.IronOre));
        }

        [Test]
        public void Buy_WorkshopCapacityIsSharedAcrossMaterials()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10);

            shop.Buy(ItemId.IronOre, 6, 10);
            shop.Buy(ItemId.Leather, 6, 12);

            Assert.AreEqual(6, shop.WorkshopOf(ItemId.IronOre));
            Assert.AreEqual(4, shop.WorkshopOf(ItemId.Leather));
            Assert.AreEqual(2, shop.WarehouseOf(ItemId.Leather));
        }

        [Test]
        public void CanBuy_ReportsEachRefusalReason()
        {
            var shop = DomainTestFactory.Shop(gold: 100);

            Assert.AreEqual(DomainError.None, shop.CanBuy(ItemId.IronOre, 10, 10));
            Assert.AreEqual(DomainError.NotEnoughGold, shop.CanBuy(ItemId.IronOre, 11, 10));
            Assert.AreEqual(DomainError.NotAMaterial, shop.CanBuy(ItemId.IronSword, 1, 10));
            Assert.AreEqual(DomainError.InvalidQuantity, shop.CanBuy(ItemId.IronOre, 0, 10));
            Assert.AreEqual(DomainError.InvalidQuantity, shop.CanBuy(ItemId.IronOre, 1, 0));
        }

        [Test]
        public void Buy_Refused_ThrowsAndLeavesStateUntouched()
        {
            var shop = DomainTestFactory.Shop(gold: 100);

            Assert.Throws<InvalidOperationException>(() => shop.Buy(ItemId.IronOre, 11, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Buy(ItemId.IronOre, -1, 10));

            Assert.AreEqual(100, shop.Gold);
            Assert.AreEqual(0, shop.WarehouseOf(ItemId.IronOre) + shop.WorkshopOf(ItemId.IronOre));
        }

        #endregion

        #region 과적 허용 → 폐기 (§3.3, §4.3-3)

        [Test]
        public void Buy_MayOverflowTheWarehouse_ThenDiscardClearsIt()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 0, warehouseCapacity: 10);

            shop.Buy(ItemId.IronOre, 15, 10);
            Assert.AreEqual(15, shop.WarehouseUsed);
            Assert.AreEqual(5, shop.Overflow);

            shop.Discard(ItemId.IronOre, 5);
            Assert.AreEqual(0, shop.Overflow);
        }

        [Test]
        public void Discard_MoreThanStocked_IsRefused()
        {
            var shop = DomainTestFactory.Shop();
            Stock(shop, ItemId.Herb, 3);

            Assert.AreEqual(DomainError.NotEnoughStock, shop.CanDiscard(ItemId.Herb, 4));
            Assert.AreEqual(DomainError.InvalidQuantity, shop.CanDiscard(ItemId.Herb, 0));
            Assert.Throws<InvalidOperationException>(() => shop.Discard(ItemId.Herb, 4));
            Assert.AreEqual(3, shop.WarehouseOf(ItemId.Herb));
        }

        [Test]
        public void Expand_Warehouse_ClearsOverflow_AndEmergencyPriceAppliesOnlyWhileOverflowing()
        {
            var shop = DomainTestFactory.Shop(gold: 100000, craftCapacity: 0, warehouseCapacity: 10);
            var table = P.ExpansionCosts;
            long normal = table.CostOf(ExpansionZone.Warehouse, 10, 10);

            Assert.AreEqual(normal, shop.QuoteExpansion(table, ExpansionZone.Warehouse, 10));

            shop.Buy(ItemId.IronOre, 15, 10); // 과적 5
            long emergency = shop.QuoteExpansion(table, ExpansionZone.Warehouse, 10);
            Assert.AreEqual((long)Math.Ceiling(normal * 1.5), emergency);
            Assert.AreEqual(table.CostOf(ExpansionZone.Counter, 30, 5), shop.QuoteExpansion(table, ExpansionZone.Counter, 5),
                "긴급 할증은 창고 확장에만 붙는다");

            long goldBefore = shop.Gold;
            shop.Expand(ExpansionZone.Warehouse, 10, emergency);

            Assert.AreEqual(20, shop.WarehouseBaseCapacity);
            Assert.AreEqual(0, shop.Overflow);
            Assert.AreEqual(goldBefore - emergency, shop.Gold);
        }

        [Test]
        public void Expand_Zones_RaiseTheirOwnCapacities_AndWarehouseRaisesLevel()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, craftCapacity: 20, counterCapacity: 30, warehouseCapacity: 100);

            shop.Expand(ExpansionZone.Counter, 5, 100);
            shop.Expand(ExpansionZone.Workshop, 2, 100);
            Assert.AreEqual(35, shop.CounterCapacity);
            Assert.AreEqual(22, shop.CraftCapacity);
            Assert.AreEqual(1, shop.WarehouseLevel);

            shop.Expand(ExpansionZone.Warehouse, 10, 100);
            Assert.AreEqual(110, shop.WarehouseBaseCapacity);
            Assert.AreEqual(2, shop.WarehouseLevel);
            Assert.AreEqual(700, shop.Gold);
        }

        [Test]
        public void Expand_NotEnoughGold_IsRefusedAndChangesNothing()
        {
            var shop = DomainTestFactory.Shop(gold: 50);

            Assert.AreEqual(DomainError.NotEnoughGold, shop.CanExpand(ExpansionZone.Counter, 5, 100));
            Assert.Throws<InvalidOperationException>(() => shop.Expand(ExpansionZone.Counter, 5, 100));

            Assert.AreEqual(30, shop.CounterCapacity);
            Assert.AreEqual(50, shop.Gold);
        }

        #endregion

        #region 매대

        [Test]
        public void SetCounter_MovesUnitsBetweenWarehouseAndCounter()
        {
            var shop = DomainTestFactory.Shop();
            Stock(shop, ItemId.IronSword, 10);

            shop.SetCounter(ItemId.IronSword, 6);
            Assert.AreEqual(6, shop.CounterOf(ItemId.IronSword));
            Assert.AreEqual(4, shop.WarehouseOf(ItemId.IronSword));

            shop.SetCounter(ItemId.IronSword, 2);
            Assert.AreEqual(2, shop.CounterOf(ItemId.IronSword));
            Assert.AreEqual(8, shop.WarehouseOf(ItemId.IronSword));
        }

        [Test]
        public void SetCounter_TotalIsBoundedByCounterCapacityAcrossProducts()
        {
            var shop = DomainTestFactory.Shop(counterCapacity: 5);
            Stock(shop, ItemId.IronSword, 10);
            Stock(shop, ItemId.LeatherArmor, 10);

            shop.SetCounter(ItemId.IronSword, 3);

            Assert.AreEqual(DomainError.CounterFull, shop.CanSetCounter(ItemId.LeatherArmor, 3), "3 + 3 > 5");
            Assert.AreEqual(DomainError.None, shop.CanSetCounter(ItemId.LeatherArmor, 2));
            Assert.AreEqual(DomainError.CounterFull, shop.CanSetCounter(ItemId.IronSword, 6));
        }

        [Test]
        public void SetCounter_NeedsWarehouseStock_AndAProduct()
        {
            var shop = DomainTestFactory.Shop();
            Stock(shop, ItemId.IronSword, 3);

            Assert.AreEqual(DomainError.NotEnoughStock, shop.CanSetCounter(ItemId.IronSword, 4));
            Assert.AreEqual(DomainError.NotAProduct, shop.CanSetCounter(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.InvalidQuantity, shop.CanSetCounter(ItemId.IronSword, -1));
        }

        [Test]
        public void SetCounter_LoweringMayNotCreateOverflow()
        {
            var shop = DomainTestFactory.Shop(counterCapacity: 10, warehouseCapacity: 10);
            Stock(shop, ItemId.IronSword, 0, onCounter: 5);
            Stock(shop, ItemId.Herb, 10); // 창고가 정확히 가득

            Assert.AreEqual(DomainError.WouldOverflow, shop.CanSetCounter(ItemId.IronSword, 0));
            Assert.Throws<InvalidOperationException>(() => shop.SetCounter(ItemId.IronSword, 0));
            Assert.AreEqual(5, shop.CounterOf(ItemId.IronSword));
        }

        [Test]
        public void SellFromCounter_PaysGold_AndCannotSellMoreThanDisplayed()
        {
            var shop = DomainTestFactory.Shop(gold: 100);
            Stock(shop, ItemId.Potion, 0, onCounter: 5);

            long revenue = shop.SellFromCounter(ItemId.Potion, 3, 15);

            Assert.AreEqual(45, revenue);
            Assert.AreEqual(145, shop.Gold);
            Assert.AreEqual(2, shop.CounterOf(ItemId.Potion));
            Assert.Throws<InvalidOperationException>(() => shop.SellFromCounter(ItemId.Potion, 3, 15));
        }

        #endregion

        #region 제작 (Q9, Q14)

        [Test]
        public void Craft_AutoPullsWarehouseMaterialsIntoFreeWorkshop_ThenCrafts()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 100);
            Stock(shop, ItemId.IronOre, 12);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(5, result.Crafted[ItemId.IronSword], "작업장 용량 10 → 재료 10개 → 철검 5");
            Assert.AreEqual(2, shop.WarehouseOf(ItemId.IronOre), "당겨 오지 못한 2개는 창고에 그대로");
            Assert.AreEqual(0, shop.WorkshopOf(ItemId.IronOre));
        }

        [Test]
        public void Craft_RemainderReturnsToWarehouse()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 20, counterCapacity: 100);
            Stock(shop, ItemId.IronOre, 9);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(4, result.Crafted[ItemId.IronSword]);
            Assert.AreEqual(1, shop.WarehouseOf(ItemId.IronOre), "9 = 2·4 + 1");
        }

        [Test]
        public void Craft_WorkshopCapacityIsCountedInMaterialUnits_AndPullFollowsMaterialOrder()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 6, counterCapacity: 100);
            Stock(shop, ItemId.IronOre, 4);
            Stock(shop, ItemId.Leather, 6);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(2, result.Crafted[ItemId.IronSword], "철광석 4개가 먼저 들어간다");
            Assert.AreEqual(0, result.Crafted[ItemId.LeatherArmor], "가죽은 남은 2칸만 들어가고 3개 미만이라 못 만든다");
            Assert.AreEqual(6, shop.WarehouseOf(ItemId.Leather), "가죽 2개는 창고로 돌아온다");
        }

        [Test]
        public void Craft_CountsMaterialsAlreadyBoughtIntoTheWorkshop()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 6, counterCapacity: 100);
            shop.Buy(ItemId.IronOre, 6, 10); // 전부 작업장으로
            Stock(shop, ItemId.Leather, 9);  // 작업장이 가득이라 못 당겨 온다

            var result = shop.Craft(Recipes);

            Assert.AreEqual(3, result.Crafted[ItemId.IronSword]);
            Assert.AreEqual(0, result.Crafted[ItemId.LeatherArmor]);
            Assert.AreEqual(9, shop.WarehouseOf(ItemId.Leather));
        }

        [Test]
        public void Craft_ProductsFillTheCounterFirst_ThenSpillIntoTheWarehouse()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 3, warehouseCapacity: 100);
            Stock(shop, ItemId.IronOre, 10);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(3, shop.CounterOf(ItemId.IronSword));
            Assert.AreEqual(2, shop.WarehouseOf(ItemId.IronSword));
            Assert.AreEqual(3, result.PlacedOnCounter[ItemId.IronSword]);
            Assert.AreEqual(2, result.PlacedInWarehouse[ItemId.IronSword]);
        }

        [Test]
        public void Craft_CounterSpaceIsSharedByAllProducts()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 20, counterCapacity: 4, warehouseCapacity: 100);
            Stock(shop, ItemId.IronOre, 6);  // 검 3
            Stock(shop, ItemId.Herb, 3);     // 포션 3

            shop.Craft(Recipes);

            Assert.AreEqual(3, shop.CounterOf(ItemId.IronSword));
            Assert.AreEqual(1, shop.CounterOf(ItemId.Potion), "남은 한 칸만");
            Assert.AreEqual(2, shop.WarehouseOf(ItemId.Potion));
        }

        [Test]
        public void Craft_ReportsOverflowAfterCrafting()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 0, warehouseCapacity: 2);
            Stock(shop, ItemId.IronOre, 2);
            shop.Buy(ItemId.IronOre, 8, 10); // 작업장으로

            var result = shop.Craft(Recipes); // 재료 10 → 검 5 → 창고 5 (재고 0으로 시작한 창고는 2칸)

            Assert.AreEqual(5, result.Crafted[ItemId.IronSword]);
            Assert.AreEqual(3, result.OverflowAfter);
            Assert.AreEqual(3, shop.Overflow);
        }

        [Test]
        public void Craft_RationsRecipeIsOneToOne()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 100);
            Stock(shop, ItemId.Foodstuff, 7);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(7, result.Crafted[ItemId.Rations]);
        }

        [Test]
        public void Craft_NothingToCraft_IsEmpty()
        {
            var result = DomainTestFactory.Shop().Craft(Recipes);

            Assert.IsTrue(result.Crafted.IsEmpty);
            Assert.AreEqual(0, result.OverflowAfter);
        }

        #endregion

        #region 습격 (§4.3-2)

        [Test]
        public void Raid_TakesThirtyPercentOfEachWarehouseItem_AndDamagesTheWarehouse()
        {
            var shop = DomainTestFactory.Shop(warehouseCapacity: 100);
            Stock(shop, ItemId.IronOre, 50);
            Stock(shop, ItemId.Potion, 10);

            var loss = shop.Raid();

            Assert.AreEqual(15, loss.Looted[ItemId.IronOre]);
            Assert.AreEqual(3, loss.Looted[ItemId.Potion]);
            Assert.AreEqual(35, shop.WarehouseOf(ItemId.IronOre));
            Assert.IsTrue(loss.NewlyDamaged);
            Assert.IsTrue(shop.WarehouseDamaged);
            Assert.AreEqual(60, shop.EffectiveWarehouseCapacity, "손상되면 60%");
        }

        [Test]
        public void Raid_FloorsSmallStacks()
        {
            var shop = DomainTestFactory.Shop();
            Stock(shop, ItemId.Herb, 3);

            var loss = shop.Raid();

            Assert.AreEqual(0, loss.Looted[ItemId.Herb], "floor(3 · 0.3) = 0");
            Assert.AreEqual(3, shop.WarehouseOf(ItemId.Herb));
        }

        [Test]
        public void Raid_DoesNotTouchCounterOrWorkshop()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10);
            Stock(shop, ItemId.IronSword, 0, onCounter: 10);
            shop.Buy(ItemId.IronOre, 10, 10); // 전부 작업장

            shop.Raid();

            Assert.AreEqual(10, shop.CounterOf(ItemId.IronSword));
            Assert.AreEqual(10, shop.WorkshopOf(ItemId.IronOre));
        }

        [Test]
        public void Raid_DamageDoesNotStack_ButLootStillApplies()
        {
            var shop = DomainTestFactory.Shop(warehouseCapacity: 100);
            Stock(shop, ItemId.IronOre, 100);

            shop.Raid();
            var second = shop.Raid();

            Assert.IsFalse(second.NewlyDamaged);
            Assert.AreEqual(21, second.Looted[ItemId.IronOre], "70의 30%");
            Assert.AreEqual(49, shop.WarehouseOf(ItemId.IronOre));
            Assert.AreEqual(60, shop.EffectiveWarehouseCapacity, "36%로 더 줄지 않는다");
        }

        [Test]
        public void Raid_ShrinkingCapacityCanCreateOverflow()
        {
            var shop = DomainTestFactory.Shop(warehouseCapacity: 100);
            Stock(shop, ItemId.IronOre, 90);

            shop.Raid(); // 90 → 63, 용량 60

            Assert.AreEqual(3, shop.Overflow);
        }

        #endregion

        #region 수리

        [Test]
        public void Repair_IsPaidNow_AppliedOnlyWhenTheDayTurns()
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            shop.Raid();

            Assert.AreEqual(DomainError.None, shop.CanScheduleRepair());
            long cost = shop.ScheduleRepair();

            Assert.AreEqual(200, cost, "200 · 창고 등급 1");
            Assert.AreEqual(800, shop.Gold);
            Assert.IsTrue(shop.RepairScheduled);
            Assert.IsTrue(shop.WarehouseDamaged, "아직 복구 전");

            Assert.IsTrue(shop.ApplyScheduledRepair());
            Assert.IsFalse(shop.WarehouseDamaged);
            Assert.IsFalse(shop.RepairScheduled);
            Assert.AreEqual(100, shop.EffectiveWarehouseCapacity);
        }

        [Test]
        public void Repair_RefusalReasons()
        {
            var shop = DomainTestFactory.Shop(gold: 100);
            Assert.AreEqual(DomainError.NothingToRepair, shop.CanScheduleRepair());

            shop.Raid();
            Assert.AreEqual(DomainError.NotEnoughGold, shop.CanScheduleRepair());

            shop.Earn(1000);
            shop.ScheduleRepair();
            Assert.AreEqual(DomainError.AlreadyScheduled, shop.CanScheduleRepair());
            Assert.Throws<InvalidOperationException>(() => shop.ScheduleRepair());
        }

        [Test]
        public void Repair_CostScalesWithWarehouseLevel()
        {
            var shop = DomainTestFactory.Shop(gold: 10000);
            shop.Expand(ExpansionZone.Warehouse, 10, 0);
            shop.Expand(ExpansionZone.Warehouse, 10, 0);
            shop.Raid();

            Assert.AreEqual(600, shop.RepairCost, "200 · 등급 3");
        }

        [Test]
        public void ApplyScheduledRepair_WithoutSchedule_DoesNothing()
        {
            var shop = DomainTestFactory.Shop();
            shop.Raid();

            Assert.IsFalse(shop.ApplyScheduledRepair());
            Assert.IsTrue(shop.WarehouseDamaged);
        }

        #endregion

        #region 유지비 · 골드

        [Test]
        public void PayUpkeep_PaysFullWhenAffordable()
        {
            var shop = DomainTestFactory.Shop(gold: 100, warehouseCapacity: 100);

            var (paid, unpaid) = shop.PayUpkeep();

            Assert.AreEqual(70, paid, "floor(20 + 100 · 0.5)");
            Assert.AreEqual(0, unpaid);
            Assert.AreEqual(30, shop.Gold);
        }

        [Test]
        public void PayUpkeep_PartialWhenShortOfGold_RecordsTheUnpaidPart()
        {
            var shop = DomainTestFactory.Shop(gold: 30, warehouseCapacity: 100);

            var (paid, unpaid) = shop.PayUpkeep();

            Assert.AreEqual(30, paid);
            Assert.AreEqual(40, unpaid);
            Assert.AreEqual(0, shop.Gold, "빚은 지지 않는다");
        }

        [Test]
        public void Spend_And_Earn_MoveGold()
        {
            var shop = DomainTestFactory.Shop(gold: 100);

            shop.Earn(50);
            shop.Spend(120);

            Assert.AreEqual(30, shop.Gold);
            Assert.AreEqual(DomainError.NotEnoughGold, shop.CanSpend(31));
            Assert.Throws<InvalidOperationException>(() => shop.Spend(31));
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Earn(-1));
        }

        [Test]
        public void Constructor_FromParameters_UsesInitialValues()
        {
            var shop = new PlayerShop(P);

            Assert.AreEqual(5000, shop.Gold);
            Assert.AreEqual(20, shop.CraftCapacity);
            Assert.AreEqual(30, shop.CounterCapacity);
            Assert.AreEqual(100, shop.WarehouseBaseCapacity);
            Assert.AreEqual(1, shop.WarehouseLevel);
        }

        #endregion
    }
}
