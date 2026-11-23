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

        #region 매입: 전부 창고로 (§3.9)

        [Test]
        public void Buy_GoesToTheWarehouseOnly_AndPays()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, craftCapacity: 10);

            long cost = shop.Buy(ItemId.IronOre, 15, 10);

            Assert.AreEqual(150, cost);
            Assert.AreEqual(850, shop.Gold);
            Assert.AreEqual(15, shop.WarehouseOf(ItemId.IronOre));
            Assert.AreEqual(0, shop.WorkshopOf(ItemId.IronOre), "작업장 투입은 LoadWorkshop으로 따로 한다");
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
        public void CanBuy_IsCappedByTheFreeWarehouseSpace()
        {
            var shop = DomainTestFactory.Shop(gold: 100000, warehouseCapacity: 10);
            Stock(shop, ItemId.Herb, 4);

            Assert.AreEqual(DomainError.None, shop.CanBuy(ItemId.IronOre, 6, 1), "빈 자리 6칸을 꼭 채운다");
            Assert.AreEqual(DomainError.WouldOverflow, shop.CanBuy(ItemId.IronOre, 7, 1));
            Assert.Throws<InvalidOperationException>(() => shop.Buy(ItemId.IronOre, 7, 1));
            Assert.AreEqual(100000, shop.Gold);
            Assert.AreEqual(0, shop.WarehouseOf(ItemId.IronOre));
        }

        [Test]
        public void CanBuy_UsesTheEffectiveCapacityOfADamagedWarehouse()
        {
            var shop = DomainTestFactory.Shop(warehouseCapacity: 100);
            shop.Raid(); // 창고 손상 → 유효 용량 60

            Assert.AreEqual(DomainError.None, shop.CanBuy(ItemId.IronOre, 60, 1));
            Assert.AreEqual(DomainError.WouldOverflow, shop.CanBuy(ItemId.IronOre, 61, 1));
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

        #region 과적 허용 → 폐기 (§5.7-2)

        [Test]
        public void Overflow_CanOnlyComeFromOtherSources_AndDiscardClearsIt()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 0, warehouseCapacity: 10);

            Assert.AreEqual(DomainError.WouldOverflow, shop.CanBuy(ItemId.IronOre, 15, 10), "매입으로는 과적이 생기지 않는다");
            shop.AddToWarehouse(ItemId.IronOre, 15); // 습격으로 용량이 줄거나 제작 결과가 쌓이는 경우의 대역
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

        #region 작업장 투입 · 제작 (Q9, Q14)

        [Test]
        public void CanLoadWorkshop_ReportsEachRefusalReason()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 6);
            Stock(shop, ItemId.IronOre, 20); // 가공 횟수 단위: 철광석은 1회에 2개

            Assert.AreEqual(DomainError.None, shop.CanLoadWorkshop(ItemId.IronOre, 6));
            Assert.AreEqual(DomainError.InvalidQuantity, shop.CanLoadWorkshop(ItemId.IronOre, 0));
            Assert.AreEqual(DomainError.InvalidQuantity, shop.CanLoadWorkshop(ItemId.IronOre, -1));
            Assert.AreEqual(DomainError.NotAMaterial, shop.CanLoadWorkshop(ItemId.IronSword, 1));
            Assert.AreEqual(DomainError.NotEnoughStock, shop.CanLoadWorkshop(ItemId.Leather, 1), "창고에 없다");
            Assert.AreEqual(DomainError.NotEnoughStock, shop.CanLoadWorkshop(ItemId.IronOre, 11), "11회 = 철광석 22개");
            Assert.AreEqual(DomainError.WorkshopFull, shop.CanLoadWorkshop(ItemId.IronOre, 7), "재고는 있지만 작업장이 6회");
        }

        [Test]
        public void LoadWorkshop_MovesBatchesOfMaterialIntoTheWorkshop_AndSharesTheCapacity()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 6);
            Stock(shop, ItemId.IronOre, 8);
            Stock(shop, ItemId.Leather, 12);

            shop.LoadWorkshop(ItemId.IronOre, 3); // 3회 = 철광석 6개
            Assert.AreEqual(6, shop.WorkshopOf(ItemId.IronOre));
            Assert.AreEqual(2, shop.WarehouseOf(ItemId.IronOre));
            Assert.AreEqual(3, shop.WorkshopUsed, "자리는 재료 개수가 아니라 가공 횟수");
            Assert.AreEqual(3, shop.FreeWorkshopSpace);

            Assert.AreEqual(DomainError.WorkshopFull, shop.CanLoadWorkshop(ItemId.Leather, 4));
            shop.LoadWorkshop(ItemId.Leather, 3); // 3회 = 가죽 9개
            Assert.AreEqual(0, shop.FreeWorkshopSpace);
            Assert.AreEqual(3, shop.WarehouseOf(ItemId.Leather));
            Assert.Throws<InvalidOperationException>(() => shop.LoadWorkshop(ItemId.Leather, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.LoadWorkshop(ItemId.Leather, 0));
        }

        [Test]
        public void Craft_DoesNotPullFromTheWarehouse()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 100);
            Stock(shop, ItemId.IronOre, 12);

            var result = shop.Craft(Recipes);

            Assert.IsTrue(result.Crafted.IsEmpty, "작업장에 넣지 않은 재료는 만들어지지 않는다");
            Assert.AreEqual(12, shop.WarehouseOf(ItemId.IronOre));
            Assert.AreEqual(0, shop.WorkshopOf(ItemId.IronOre));
        }

        [Test]
        public void Craft_RemainderReturnsToWarehouse()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 20, counterCapacity: 100);
            Stock(shop, ItemId.IronOre, 9);
            shop.LoadWorkshop(ItemId.IronOre, 4); // 4회 = 8개, 1개는 창고에 남는다

            var result = shop.Craft(Recipes);

            Assert.AreEqual(4, result.Crafted[ItemId.IronSword]);
            Assert.AreEqual(1, shop.WarehouseOf(ItemId.IronOre), "9 = 2·4 + 1");
            Assert.AreEqual(0, shop.WorkshopOf(ItemId.IronOre), "작업장은 비워진다");
        }

        [Test]
        public void Craft_WorkshopCapacityIsCountedInBatches_AndUsesOnlyWhatWasLoaded()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 4, counterCapacity: 100);
            Stock(shop, ItemId.IronOre, 8);
            Stock(shop, ItemId.Leather, 9);
            shop.LoadWorkshop(ItemId.IronOre, 2); // 철광석 4개로 2회
            shop.LoadWorkshop(ItemId.Leather, 2); // 가죽 6개로 2회 — 재료는 10개지만 자리는 4회

            Assert.AreEqual(4, shop.WorkshopUsed);
            Assert.AreEqual(0, shop.FreeWorkshopSpace);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(2, result.Crafted[ItemId.IronSword]);
            Assert.AreEqual(2, result.Crafted[ItemId.LeatherArmor]);
            Assert.AreEqual(4, shop.WarehouseOf(ItemId.IronOre), "넣지 않은 재료는 창고에 그대로");
            Assert.AreEqual(3, shop.WarehouseOf(ItemId.Leather));
        }

        [Test]
        public void Craft_ProductsGoToTheWarehouseOnly_NeverTheCounter()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 3, warehouseCapacity: 100);
            Stock(shop, ItemId.IronOre, 10);
            shop.LoadWorkshop(ItemId.IronOre, 5);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(5, result.Crafted[ItemId.IronSword]);
            Assert.AreEqual(0, shop.CounterOf(ItemId.IronSword), "진열은 플레이어가 한다");
            Assert.AreEqual(5, shop.WarehouseOf(ItemId.IronSword));
        }

        [Test]
        public void Craft_ReportsOverflowAfterCrafting()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 0, warehouseCapacity: 2);
            Stock(shop, ItemId.IronOre, 10);
            shop.LoadWorkshop(ItemId.IronOre, 5);

            var result = shop.Craft(Recipes); // 재료 10 → 검 5 → 창고 5 (창고는 2칸)

            Assert.AreEqual(5, result.Crafted[ItemId.IronSword]);
            Assert.AreEqual(3, result.OverflowAfter);
            Assert.AreEqual(3, shop.Overflow);
        }

        [Test]
        public void Craft_RationsRecipeIsOneToThree()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 100);
            Stock(shop, ItemId.Foodstuff, 7);
            shop.LoadWorkshop(ItemId.Foodstuff, 7);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(21, result.Crafted[ItemId.Rations], "고기 1개 → 식량 3개 (§4.2)");
        }

        [Test]
        public void Craft_HerbBatchGivesTwoPotions()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 100);
            Stock(shop, ItemId.Herb, 4);
            shop.LoadWorkshop(ItemId.Herb, 4);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(8, result.Crafted[ItemId.Potion], "약초 4회 → 포션 8병 (§5.5 예시)");
            Assert.AreEqual(8, shop.WarehouseOf(ItemId.Potion));
            Assert.AreEqual(0, shop.WarehouseOf(ItemId.Herb));
        }

        [Test]
        public void Craft_IronAndLeatherKeepOneProductPerBatch()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10, counterCapacity: 100);
            Stock(shop, ItemId.IronOre, 6);
            Stock(shop, ItemId.Leather, 6);
            shop.LoadWorkshop(ItemId.IronOre, 3);
            shop.LoadWorkshop(ItemId.Leather, 2);

            var result = shop.Craft(Recipes);

            Assert.AreEqual(3, result.Crafted[ItemId.IronSword], "철광석 6개 = 3회 → 철검 3");
            Assert.AreEqual(2, result.Crafted[ItemId.LeatherArmor], "가죽 6개 = 2회 → 갑옷 2");
        }

        [Test]
        public void ManaStone_CanBeBought_ButHasNoRecipe()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, craftCapacity: 10);

            Assert.AreEqual(DomainError.None, shop.CanBuy(ItemId.ManaStone, 4, 200));
            shop.Buy(ItemId.ManaStone, 4, 200);

            Assert.AreEqual(4, shop.WarehouseOf(ItemId.ManaStone));
            Assert.AreEqual(200, shop.Gold);
            Assert.IsFalse(Recipes.HasRecipeFor(ItemId.ManaStone));
            Assert.AreEqual(DomainError.NotAMaterial, shop.CanLoadWorkshop(ItemId.ManaStone, 1), "마석은 가공할 수 없다");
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
        public void Raid_TakesThirtyPercentOfCounter_ButNotWorkshop()
        {
            var shop = DomainTestFactory.Shop(craftCapacity: 10);
            Stock(shop, ItemId.IronSword, 0, onCounter: 10);
            Stock(shop, ItemId.IronOre, 10);
            shop.LoadWorkshop(ItemId.IronOre, 5); // 전부 작업장(5회)

            var loss = shop.Raid();

            Assert.AreEqual(7, shop.CounterOf(ItemId.IronSword), "매대 10의 30% = 3");
            Assert.AreEqual(3, loss.Looted[ItemId.IronSword]);
            Assert.AreEqual(10, shop.WorkshopOf(ItemId.IronOre), "작업장은 털리지 않는다");
            Assert.AreEqual(0, loss.Looted[ItemId.IronOre]);
        }

        [Test]
        public void Raid_FloorsWarehouseAndCounterSeparately_AndSumsTheReport()
        {
            var shop = DomainTestFactory.Shop(warehouseCapacity: 100);
            Stock(shop, ItemId.Potion, 10, onCounter: 7);

            var loss = shop.Raid();

            Assert.AreEqual(7, shop.WarehouseOf(ItemId.Potion), "창고 floor(10 · 0.3) = 3");
            Assert.AreEqual(5, shop.CounterOf(ItemId.Potion), "매대 floor(7 · 0.3) = 2");
            Assert.AreEqual(5, loss.Looted[ItemId.Potion], "리포트는 3 + 2");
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

        #region 수리 (§5.9-2: 즉시 반영)

        [Test]
        public void Repair_IsPaidAndAppliedImmediately()
        {
            var shop = DomainTestFactory.Shop(gold: 5000, warehouseCapacity: 100);
            shop.Raid();
            Assert.AreEqual(60, shop.EffectiveWarehouseCapacity);

            Assert.AreEqual(DomainError.None, shop.CanRepair());
            long cost = shop.Repair();

            Assert.AreEqual(1000, cost, "10 × 창고 기본 용량 100");
            Assert.AreEqual(4000, shop.Gold);
            Assert.IsFalse(shop.WarehouseDamaged, "예약이 아니라 즉시 해제");
            Assert.AreEqual(100, shop.EffectiveWarehouseCapacity);
        }

        [Test]
        public void Repair_RefusalReasons_AndNothingChangesWhenRefused()
        {
            var shop = DomainTestFactory.Shop(gold: 100);
            Assert.AreEqual(DomainError.NothingToRepair, shop.CanRepair());
            Assert.Throws<InvalidOperationException>(() => shop.Repair());

            shop.Raid();
            Assert.AreEqual(DomainError.NotEnoughGold, shop.CanRepair());
            Assert.Throws<InvalidOperationException>(() => shop.Repair());
            Assert.IsTrue(shop.WarehouseDamaged, "소지금이 모자라면 눌러도 작동하지 않는다");
            Assert.AreEqual(100, shop.Gold);

            shop.Earn(5000);
            shop.Repair();
            Assert.AreEqual(DomainError.NothingToRepair, shop.CanRepair(), "고친 뒤에는 다시 고칠 게 없다");
        }

        [Test]
        public void Repair_CostFollowsRepairFeeBase()
        {
            var shop = new PlayerShop(new SimulationParameters { RepairFeeBase = 350 }, 1000, 20, 20, 50);
            shop.Raid();

            Assert.AreEqual(350 * 50, shop.RepairCost, "RepairFeeBase × 창고 기본 용량(50)");
        }

        [Test]
        public void DeferredRepair_LeavesTheWarehouseDamaged_UntilPaid()
        {
            var shop = DomainTestFactory.Shop(gold: 5000, warehouseCapacity: 100);
            Stock(shop, ItemId.IronOre, 90);
            shop.Raid(); // 90 → 63 (용량 60 → 과적 3). [닫기]로 보류했다고 치고 아무것도 호출하지 않는다.

            Assert.IsTrue(shop.WarehouseDamaged);
            Assert.AreEqual(3, shop.Overflow);

            shop.Repair();
            Assert.AreEqual(0, shop.Overflow, "수리하면 용량이 돌아와 과적이 풀린다");
        }

        #endregion

        #region 유지비 · 골드

        [Test]
        public void PayUpkeep_IsDisabledByDefault()
        {
            var shop = DomainTestFactory.Shop(gold: 100, warehouseCapacity: 100);

            var (paid, unpaid) = shop.PayUpkeep();

            Assert.AreEqual(0, paid, "MaintBase = MaintPerSlot = 0 (§7.1)");
            Assert.AreEqual(0, unpaid);
            Assert.AreEqual(100, shop.Gold);
        }

        [Test]
        public void PayUpkeep_PaysFullWhenAffordable()
        {
            var p = new SimulationParameters { MaintBase = 20, MaintPerSlot = 1 };
            var shop = new PlayerShop(p, 100, 20, 20, 50);

            var (paid, unpaid) = shop.PayUpkeep();

            Assert.AreEqual(70, paid, "20 + 50 · 1 (§5.7-3)");
            Assert.AreEqual(0, unpaid);
            Assert.AreEqual(30, shop.Gold);
        }

        [Test]
        public void PayUpkeep_PartialWhenShortOfGold_RecordsTheUnpaidPart()
        {
            var p = new SimulationParameters { MaintBase = 20, MaintPerSlot = 1 };
            var shop = new PlayerShop(p, 30, 20, 20, 50);

            var (paid, unpaid) = shop.PayUpkeep();

            Assert.AreEqual(30, paid);
            Assert.AreEqual(40, unpaid);
            Assert.AreEqual(0, shop.Gold, "빚은 지지 않는다(Gold는 음수가 되지 않는다)");
        }

        [Test]
        public void Earn_AddsGold_AndRejectsNegative()
        {
            var shop = DomainTestFactory.Shop(gold: 100);

            shop.Earn(50);

            Assert.AreEqual(150, shop.Gold);
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Earn(-1));
        }

        [Test]
        public void Constructor_FromParameters_UsesInitialValues()
        {
            var shop = new PlayerShop(P);

            Assert.AreEqual(2000, shop.Gold);
            Assert.AreEqual(20, shop.CraftCapacity);
            Assert.AreEqual(20, shop.CounterCapacity);
            Assert.AreEqual(50, shop.WarehouseBaseCapacity);
            Assert.AreEqual(1, shop.WarehouseLevel);
        }

        #endregion
    }
}
