using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class ShopStateTests
    {
        #region 생성

        [Test]
        public void Constructor_NegativeGold_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DomainTestFactory.Shop(gold: -1));
        }

        [Test]
        public void Constructor_NegativeStorageCapacity_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DomainTestFactory.Shop(storageCapacity: -1));
        }

        [Test]
        public void Constructor_NegativeStallCapacity_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DomainTestFactory.Shop(stallCapacity: -1));
        }

        [Test]
        public void Constructor_NegativeWorkshopCapacity_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DomainTestFactory.Shop(workshopCapacity: -1));
        }

        [Test]
        public void Constructor_NullRecipes_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ShopState(1000, 100, 20, 10, null));
        }

        [Test]
        public void Constructor_ZeroCapacities_Allowed()
        {
            Assert.DoesNotThrow(() => DomainTestFactory.Shop(storageCapacity: 0, stallCapacity: 0, workshopCapacity: 0));
        }

        [Test]
        public void Constructor_FreshShop_IsEmpty()
        {
            var shop = DomainTestFactory.Shop();

            Assert.AreEqual(0, shop.StorageUsed, "새 상점의 창고 사용량은 0이어야 한다.");
            Assert.AreEqual(shop.StorageCapacity, shop.StorageFree, "창고 여유분은 용량과 같아야 한다.");
            Assert.IsFalse(shop.IsStorageOver, "새 상점은 창고 초과가 아니어야 한다.");
            Assert.AreEqual(0, shop.StorageOverflow, "새 상점의 초과분은 0이어야 한다.");
            Assert.AreEqual(0, shop.DisplayedTotal, "새 상점의 진열 총량은 0이어야 한다.");
            Assert.AreEqual(shop.StallCapacity, shop.StallFree, "매대 여유분은 용량과 같아야 한다.");
            Assert.AreEqual(0, shop.WorkshopUsed, "새 상점의 공방 사용량은 0이어야 한다.");
            Assert.AreEqual(shop.WorkshopCapacity, shop.WorkshopFree, "공방 여유분은 용량과 같아야 한다.");

            foreach (var material in ItemIds.Materials)
            {
                Assert.AreEqual(0, shop.StockOf(material), $"{material} 재고는 0이어야 한다.");
                Assert.AreEqual(0, shop.DisplayedOf(material), $"{material} 진열량은 0이어야 한다.");
                Assert.AreEqual(0, shop.InWorkshopOf(material), $"{material} 공방 투입량은 0이어야 한다.");
            }

            foreach (var product in ItemIds.Products)
            {
                Assert.AreEqual(0, shop.StockOf(product), $"{product} 재고는 0이어야 한다.");
                Assert.AreEqual(0, shop.DisplayedOf(product), $"{product} 진열량은 0이어야 한다.");
                Assert.AreEqual(0, shop.InWorkshopOf(product), $"{product} 공방 투입량은 0이어야 한다.");
            }
        }

        #endregion

        #region 매입 (Buy · CanBuy)

        [Test]
        public void Buy_NegativeQuantity_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Buy(ItemId.IronOre, -1, 10));
        }

        [Test]
        public void Buy_NegativeUnitPrice_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Buy(ItemId.IronOre, 1, -1));
        }

        [Test]
        public void Buy_ZeroQuantity_DoesNothing()
        {
            var shop = DomainTestFactory.Shop(gold: 0);

            Assert.DoesNotThrow(() => shop.Buy(ItemId.IronOre, 0, 10));
            Assert.AreEqual(0, shop.Gold, "수량 0은 소지금 검사보다 먼저 빠져나가야 한다.");
            Assert.AreEqual(0, shop.StockOf(ItemId.IronOre));
        }

        [Test]
        public void Buy_WithinLimits_MovesGoldIntoStock()
        {
            var shop = DomainTestFactory.Shop(gold: 1000);

            shop.Buy(ItemId.IronOre, 10, 10);

            Assert.AreEqual(900, shop.Gold);
            Assert.AreEqual(10, shop.StockOf(ItemId.IronOre));
            Assert.AreEqual(10, shop.StorageUsed);
        }

        [Test]
        public void Buy_CostExceedsGold_ThrowsAndLeavesStateUntouched()
        {
            var shop = DomainTestFactory.Shop(gold: 50);

            Assert.Throws<InvalidOperationException>(() => shop.Buy(ItemId.IronOre, 10, 10));
            Assert.AreEqual(50, shop.Gold);
            Assert.AreEqual(0, shop.StockOf(ItemId.IronOre));
        }

        [Test]
        public void Buy_QuantityExceedsStorageFree_ThrowsAndLeavesStateUntouched()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 5);
            int goldBefore = shop.Gold;

            Assert.Throws<InvalidOperationException>(() => shop.Buy(ItemId.IronOre, 6, 1));
            Assert.AreEqual(goldBefore, shop.Gold);
            Assert.AreEqual(0, shop.StockOf(ItemId.IronOre));
        }

        [Test]
        public void Buy_ExactlyAffordable_Succeeds()
        {
            var shop = DomainTestFactory.Shop(gold: 100);

            shop.Buy(ItemId.IronOre, 10, 10);

            Assert.AreEqual(0, shop.Gold);
            Assert.AreEqual(10, shop.StockOf(ItemId.IronOre));
        }

        [Test]
        public void Buy_ExactlyFillsStorage_Succeeds()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10);

            shop.Buy(ItemId.IronOre, 10, 1);

            Assert.AreEqual(0, shop.StorageFree);
            Assert.IsFalse(shop.IsStorageOver);
        }

        [Test]
        public void Buy_CostOverflowsInt_StillRejected()
        {
            // 100000개 @100000 = 10^10, int 범위(약 21억)를 넘는다.
            // 판정을 long으로 하는 CostOf(ShopState.cs:337) 덕분에 음수로 감싸지 않고 정상적으로 거부된다.
            var shop = DomainTestFactory.Shop(gold: int.MaxValue, storageCapacity: int.MaxValue);

            Assert.Throws<InvalidOperationException>(() => shop.Buy(ItemId.IronOre, 100000, 100000));
            Assert.AreEqual(int.MaxValue, shop.Gold);
            Assert.AreEqual(0, shop.StockOf(ItemId.IronOre));
        }

        [TestCase(1000, 100, 10, 10)]
        [TestCase(50, 100, 10, 10)]
        [TestCase(1000, 5, 6, 1)]
        [TestCase(1000, 100, 0, 10)]
        [TestCase(1000, 100, -1, 10)]
        [TestCase(1000, 100, 10, -1)]
        [TestCase(0, 100, 0, 0)]
        [TestCase(100, 100, 10, 10)]
        public void CanBuy_AgreesWithBuy(int gold, int storageCapacity, int quantity, int unitPrice)
        {
            var queryShop = DomainTestFactory.Shop(gold: gold, storageCapacity: storageCapacity);
            var actShop = DomainTestFactory.Shop(gold: gold, storageCapacity: storageCapacity);

            bool canBuy = queryShop.CanBuy(quantity, unitPrice);

            if (canBuy)
                Assert.DoesNotThrow(() => actShop.Buy(ItemId.IronOre, quantity, unitPrice));
            else
                Assert.Catch(() => actShop.Buy(ItemId.IronOre, quantity, unitPrice));
        }

        #endregion

        #region 공방 투입 (PutInWorkshop)

        [Test]
        public void PutInWorkshop_Product_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentException>(() => shop.PutInWorkshop(ItemId.IronSword, 1));
        }

        [Test]
        public void PutInWorkshop_ProductWithZeroQuantity_StillThrows()
        {
            // 재료 검사(ShopState.cs:105)가 수량 0 조기 반환(:107)보다 먼저다.
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentException>(() => shop.PutInWorkshop(ItemId.IronSword, 0));
        }

        [Test]
        public void PutInWorkshop_NegativeQuantity_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.PutInWorkshop(ItemId.IronOre, -1));
        }

        [Test]
        public void PutInWorkshop_ZeroQuantity_DoesNothing()
        {
            var shop = DomainTestFactory.Shop();

            Assert.DoesNotThrow(() => shop.PutInWorkshop(ItemId.IronOre, 0));
            Assert.AreEqual(0, shop.WorkshopUsed);
        }

        [Test]
        public void PutInWorkshop_ExceedsStock_Throws()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 3);

            Assert.Throws<InvalidOperationException>(() => shop.PutInWorkshop(ItemId.IronOre, 4));
        }

        [Test]
        public void PutInWorkshop_ExceedsWorkshopFree_Throws()
        {
            var shop = DomainTestFactory.Shop(workshopCapacity: 3);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);

            Assert.Throws<InvalidOperationException>(() => shop.PutInWorkshop(ItemId.IronOre, 4));
        }

        [Test]
        public void PutInWorkshop_MovesStockIntoWorkshopAndFreesStorage()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);

            shop.PutInWorkshop(ItemId.IronOre, 4);

            Assert.AreEqual(6, shop.StockOf(ItemId.IronOre));
            Assert.AreEqual(4, shop.InWorkshopOf(ItemId.IronOre));
            Assert.AreEqual(6, shop.StorageUsed);
            Assert.AreEqual(4, shop.WorkshopUsed);
            Assert.AreEqual(shop.WorkshopCapacity - 4, shop.WorkshopFree);
        }

        [Test]
        public void PutInWorkshop_DoesNotChangeGold()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);
            int goldBefore = shop.Gold;

            shop.PutInWorkshop(ItemId.IronOre, 4);

            Assert.AreEqual(goldBefore, shop.Gold);
        }

        #endregion

        #region 가공 (CraftOvernight)

        [Test]
        public void CraftOvernight_EmptyWorkshop_ReturnsZero()
        {
            var shop = DomainTestFactory.Shop();

            int crafted = shop.CraftOvernight();

            Assert.AreEqual(0, crafted);
            Assert.AreEqual(0, shop.StorageUsed);
            Assert.AreEqual(0, shop.WorkshopUsed);
        }

        [Test]
        public void CraftOvernight_OneToOne_TurnsMaterialIntoSameCountOfProduct()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 4);
            shop.PutInWorkshop(ItemId.IronOre, 4);

            int crafted = shop.CraftOvernight();

            Assert.AreEqual(4, crafted);
            Assert.AreEqual(4, shop.StockOf(ItemId.IronSword));
            Assert.AreEqual(0, shop.InWorkshopOf(ItemId.IronOre));
            Assert.AreEqual(0, shop.WorkshopUsed);
        }

        [Test]
        public void CraftOvernight_AllMaterials_AreCraftedInOnePass()
        {
            var shop = DomainTestFactory.Shop(workshopCapacity: 10);
            foreach (var material in ItemIds.Materials)
            {
                DomainTestFactory.GiveStock(shop, material, 2);
                shop.PutInWorkshop(material, 2);
            }

            int crafted = shop.CraftOvernight();

            Assert.AreEqual(6, crafted);
            foreach (var product in ItemIds.Products)
                Assert.AreEqual(2, shop.StockOf(product), $"{product} 재고는 2여야 한다.");
            Assert.AreEqual(0, shop.WorkshopUsed);
        }

        [Test]
        public void CraftOvernight_MaterialWithoutRecipe_StaysInWorkshop()
        {
            var recipes = new[] { new CraftingRecipe(ItemId.IronOre, ItemId.IronSword) };
            var shop = DomainTestFactory.Shop(recipes: recipes);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 2);
            DomainTestFactory.GiveStock(shop, ItemId.Leather, 2);
            shop.PutInWorkshop(ItemId.IronOre, 2);
            shop.PutInWorkshop(ItemId.Leather, 2);

            int crafted = shop.CraftOvernight();

            Assert.AreEqual(2, crafted);
            Assert.AreEqual(2, shop.StockOf(ItemId.IronSword));
            Assert.AreEqual(2, shop.InWorkshopOf(ItemId.Leather), "레시피가 없는 재료는 공방에 그대로 남아야 한다.");
            Assert.AreEqual(0, shop.StockOf(ItemId.LeatherArmor));
        }

        [Test]
        public void CraftOvernight_DoesNotChangeGoldOrDisplay()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 4);
            shop.PutInWorkshop(ItemId.IronOre, 4);
            int goldBefore = shop.Gold;
            int displayBefore = shop.DisplayedTotal;

            shop.CraftOvernight();

            Assert.AreEqual(goldBefore, shop.Gold);
            Assert.AreEqual(displayBefore, shop.DisplayedTotal);
        }

        // ★ 결정 2(가공 수율 1:1 고정)의 회귀 테스트.
        // 재료가 공방에 들어갈 때 이미 창고에서 빠졌으므로, 1:1 수율에서는 가공이 창고를 순증시키지 않는다.
        // 수율을 1:N으로 바꾸면 이 테스트가 깨진다 — 그때는 창고 초과 처리를 새로 만들어야 한다
        // (프로젝트_개요.md §11 기획 확인 항목, 프로토타입_구현_로드맵.md §2).
        // ShopState.cs:120의 "완제품이 창고를 넘칠 수 있다"는 주석은 현재 1:1 기준으로는 사실이 아니다.
        [Test]
        public void CraftOvernight_FullStorage_NeverOverflowsUnderOneToOneYield()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10, workshopCapacity: 10);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);
            shop.PutInWorkshop(ItemId.IronOre, 10);

            int crafted = shop.CraftOvernight();

            Assert.AreEqual(10, crafted);
            Assert.AreEqual(10, shop.StorageUsed);
            Assert.IsFalse(shop.IsStorageOver);
            Assert.AreEqual(0, shop.StorageOverflow);
        }

        #endregion

        #region 진열 (Display)

        [Test]
        public void Display_Material_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentException>(() => shop.Display(ItemId.IronOre, 1));
        }

        [Test]
        public void Display_MaterialWithZeroQuantity_StillThrows()
        {
            // 완제품 검사가 0 조기 반환보다 먼저다.
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentException>(() => shop.Display(ItemId.IronOre, 0));
        }

        [Test]
        public void Display_NegativeQuantity_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Display(ItemId.IronSword, -1));
        }

        [Test]
        public void Display_ZeroQuantity_DoesNothing()
        {
            var shop = DomainTestFactory.Shop();

            Assert.DoesNotThrow(() => shop.Display(ItemId.IronSword, 0));
            Assert.AreEqual(0, shop.DisplayedTotal);
        }

        [Test]
        public void Display_ExceedsStock_Throws()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 3);

            Assert.Throws<InvalidOperationException>(() => shop.Display(ItemId.IronSword, 4));
        }

        [Test]
        public void Display_ExceedsStallFree_Throws()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 3);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);

            Assert.Throws<InvalidOperationException>(() => shop.Display(ItemId.IronSword, 4));
        }

        [Test]
        public void Display_MovesStockToStallAndFreesStorage()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);

            shop.Display(ItemId.IronSword, 4);

            Assert.AreEqual(6, shop.StockOf(ItemId.IronSword));
            Assert.AreEqual(4, shop.DisplayedOf(ItemId.IronSword));
            Assert.AreEqual(6, shop.StorageUsed);
            Assert.AreEqual(4, shop.DisplayedTotal);
            Assert.AreEqual(shop.StallCapacity - 4, shop.StallFree);
        }

        [Test]
        public void Display_ExactlyFillsStall_Succeeds()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 5);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);

            Assert.DoesNotThrow(() => shop.Display(ItemId.IronSword, 5));
            Assert.AreEqual(0, shop.StallFree);
        }

        #endregion

        #region 진열 내리기 (Undisplay)

        [Test]
        public void Undisplay_Material_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentException>(() => shop.Undisplay(ItemId.IronOre, 1));
        }

        [Test]
        public void Undisplay_MaterialWithZeroQuantity_StillThrows()
        {
            // 완제품 검사가 0 조기 반환보다 먼저다 — Display와 대칭.
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentException>(() => shop.Undisplay(ItemId.IronOre, 0));
        }

        [Test]
        public void Undisplay_NegativeQuantity_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Undisplay(ItemId.IronSword, -1));
        }

        [Test]
        public void Undisplay_ZeroQuantity_DoesNothing()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 3);

            Assert.DoesNotThrow(() => shop.Undisplay(ItemId.IronSword, 0));
            Assert.AreEqual(3, shop.DisplayedOf(ItemId.IronSword));
        }

        [Test]
        public void Undisplay_ExceedsDisplayed_Throws()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 3);

            Assert.Throws<InvalidOperationException>(() => shop.Undisplay(ItemId.IronSword, 4));
        }

        [Test]
        public void Undisplay_ExceedsStorageFree_Throws()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 5);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10); // 창고를 꽉 채운다 (StorageFree == 0)

            Assert.Throws<InvalidOperationException>(() => shop.Undisplay(ItemId.IronSword, 1));
        }

        [Test]
        public void Undisplay_MovesStallToStorageAndFillsStorage()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 10);
            int storageBefore = shop.StorageUsed;

            shop.Undisplay(ItemId.IronSword, 4);

            Assert.AreEqual(6, shop.DisplayedOf(ItemId.IronSword));
            Assert.AreEqual(4, shop.StockOf(ItemId.IronSword));
            Assert.AreEqual(storageBefore + 4, shop.StorageUsed);
        }

        [Test]
        public void Undisplay_ExactlyFillsStorage_Succeeds()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 5);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 5);

            Assert.DoesNotThrow(() => shop.Undisplay(ItemId.IronSword, 5));
            Assert.AreEqual(0, shop.StorageFree);
            Assert.IsFalse(shop.IsStorageOver);
        }

        #endregion

        #region 판매 (SellFromDisplay)

        [Test]
        public void SellFromDisplay_NegativeQuantity_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.SellFromDisplay(ItemId.IronSword, -1, 10));
        }

        [Test]
        public void SellFromDisplay_NegativeUnitPrice_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.SellFromDisplay(ItemId.IronSword, 1, -1));
        }

        [Test]
        public void SellFromDisplay_ZeroQuantity_ReturnsZero()
        {
            var shop = DomainTestFactory.Shop();
            int goldBefore = shop.Gold;

            int revenue = shop.SellFromDisplay(ItemId.IronSword, 0, 10);

            Assert.AreEqual(0, revenue);
            Assert.AreEqual(goldBefore, shop.Gold);
        }

        [Test]
        public void SellFromDisplay_ExceedsDisplayed_Throws()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 2);
            shop.Display(ItemId.IronSword, 2);

            Assert.Throws<InvalidOperationException>(() => shop.SellFromDisplay(ItemId.IronSword, 3, 10));
        }

        [Test]
        public void SellFromDisplay_ReturnsRevenueAndAddsGold()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 5);
            shop.Display(ItemId.IronSword, 5);
            int goldBefore = shop.Gold;

            int revenue = shop.SellFromDisplay(ItemId.IronSword, 3, 20);

            Assert.AreEqual(60, revenue);
            Assert.AreEqual(goldBefore + 60, shop.Gold);
            Assert.AreEqual(2, shop.DisplayedOf(ItemId.IronSword));
        }

        [Test]
        public void SellFromDisplay_DoesNotTouchStorage()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 5);
            shop.Display(ItemId.IronSword, 5);
            int storageBefore = shop.StorageUsed;

            shop.SellFromDisplay(ItemId.IronSword, 3, 10);

            // 팔린 물건은 창고가 아니라 매대에서 빠진다.
            Assert.AreEqual(storageBefore, shop.StorageUsed);
        }

        #endregion

        #region 미판매분 반환 (ReturnDisplayToStorage)

        [Test]
        public void ReturnDisplayToStorage_NothingDisplayed_ReturnsZero()
        {
            var shop = DomainTestFactory.Shop();

            int returned = shop.ReturnDisplayToStorage();

            Assert.AreEqual(0, returned);
        }

        [Test]
        public void ReturnDisplayToStorage_MovesEverythingBack()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 3);
            DomainTestFactory.GiveStock(shop, ItemId.LeatherArmor, 3);
            shop.Display(ItemId.IronSword, 3);
            shop.Display(ItemId.LeatherArmor, 3);

            int returned = shop.ReturnDisplayToStorage();

            Assert.AreEqual(6, returned);
            Assert.AreEqual(0, shop.DisplayedTotal);
            Assert.AreEqual(shop.StallCapacity, shop.StallFree);
            Assert.AreEqual(3, shop.StockOf(ItemId.IronSword));
            Assert.AreEqual(3, shop.StockOf(ItemId.LeatherArmor));
        }

        // ★ 창고 초과의 유일한 경로.
        // 창고 용량 검사가 없는 유일한 메서드다. 매입(Buy)·공방 투입·가공(1:1)·습격은 모두 창고를
        // 채우지 않거나 막으므로, 초과는 여기서만 생긴다(프로토타입_구현_로드맵.md §2).
        //
        // 프로토타입은 "안 팔린 진열품을 매대에 그대로 남긴다"로 결정해서 이 메서드를 호출하지 않는다.
        // 기획 확인 항목 ①이 "매일 창고로 반환"으로 확정되면 되살리고, 그때 초과 처리를 같이 만든다.
        // 그날을 위해 동작을 여기에 고정해 둔다.
        [Test]
        public void ReturnDisplayToStorage_CanPushStorageOverCapacity()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10, stallCapacity: 20);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            shop.Display(ItemId.IronSword, 5);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 5);

            int returned = 0;
            Assert.DoesNotThrow(() => returned = shop.ReturnDisplayToStorage());

            Assert.AreEqual(5, returned);
            Assert.AreEqual(15, shop.StorageUsed);
            Assert.IsTrue(shop.IsStorageOver);
            Assert.AreEqual(5, shop.StorageOverflow);
        }

        #endregion

        #region 창고에서 덜어내기 (RemoveFromStorage)

        [Test]
        public void RemoveFromStorage_NegativeQuantity_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.RemoveFromStorage(ItemId.IronOre, -1));
        }

        [Test]
        public void RemoveFromStorage_WithinStock_RemovesAndReturnsCount()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);

            int removed = shop.RemoveFromStorage(ItemId.IronOre, 4);

            Assert.AreEqual(4, removed);
            Assert.AreEqual(6, shop.StockOf(ItemId.IronOre));
        }

        [Test]
        public void RemoveFromStorage_MoreThanStock_RemovesOnlyWhatExists()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 3);

            int removed = 0;
            Assert.DoesNotThrow(() => removed = shop.RemoveFromStorage(ItemId.IronOre, 10));

            Assert.AreEqual(3, removed);
            Assert.AreEqual(0, shop.StockOf(ItemId.IronOre));
        }

        [Test]
        public void RemoveFromStorage_DoesNotTouchGold()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);
            int goldBefore = shop.Gold;

            shop.RemoveFromStorage(ItemId.IronOre, 4);

            Assert.AreEqual(goldBefore, shop.Gold);
        }

        [Test]
        public void RemoveFromStorage_ClearsOverflow()
        {
            // ReturnDisplayToStorage_CanPushStorageOverCapacity와 같은 초과 상태를 만든 뒤 초과분을 덜어낸다.
            var shop = DomainTestFactory.Shop(storageCapacity: 10, stallCapacity: 20);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            shop.Display(ItemId.IronSword, 5);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 5);
            shop.ReturnDisplayToStorage();

            shop.RemoveFromStorage(ItemId.IronSword, 5);

            Assert.IsFalse(shop.IsStorageOver, "결산의 폐기 경로다.");
            Assert.AreEqual(0, shop.StorageOverflow);
        }

        #endregion

        #region 소지금 (Pay · Earn · CanPay)

        [Test]
        public void Pay_NegativeAmount_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Pay(-1));
        }

        [Test]
        public void Pay_MoreThanGold_ThrowsAndLeavesGold()
        {
            var shop = DomainTestFactory.Shop(gold: 100);

            Assert.Throws<InvalidOperationException>(() => shop.Pay(101));
            Assert.AreEqual(100, shop.Gold);
        }

        [Test]
        public void Pay_ExactGold_LeavesZero()
        {
            var shop = DomainTestFactory.Shop(gold: 100);

            shop.Pay(100);

            Assert.AreEqual(0, shop.Gold);
        }

        [Test]
        public void Earn_NegativeAmount_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Earn(-1));
        }

        [Test]
        public void Earn_AddsGold()
        {
            var shop = DomainTestFactory.Shop(gold: 100);

            shop.Earn(50);

            Assert.AreEqual(150, shop.Gold);
        }

        [TestCase(100, 0)]
        [TestCase(100, 100)]
        [TestCase(100, 101)]
        [TestCase(100, -1)]
        [TestCase(0, 0)]
        public void CanPay_AgreesWithPay(int gold, int amount)
        {
            var queryShop = DomainTestFactory.Shop(gold: gold);
            var actShop = DomainTestFactory.Shop(gold: gold);

            bool canPay = queryShop.CanPay(amount);

            if (canPay)
                Assert.DoesNotThrow(() => actShop.Pay(amount));
            else
                Assert.Catch(() => actShop.Pay(amount));
        }

        #endregion

        #region 확장 (ExpandStorage · ExpandStall · ExpandWorkshop)

        // ★ ShopState.cs:223의 "검증이 지불보다 먼저다"를 고정한다.
        // Pay를 앞세우면 돈만 나가고 예외가 터진다(롤백이 없다). 그 회귀를 막는 테스트다.
        [TestCase(0)]
        [TestCase(-1)]
        public void ExpandStorage_NonPositiveAmount_ThrowsWithoutCharging(int amount)
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            int capacityBefore = shop.StorageCapacity;

            Assert.Throws<ArgumentOutOfRangeException>(() => shop.ExpandStorage(amount, 100));
            Assert.AreEqual(1000, shop.Gold);
            Assert.AreEqual(capacityBefore, shop.StorageCapacity);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void ExpandStall_NonPositiveAmount_ThrowsWithoutCharging(int amount)
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            int capacityBefore = shop.StallCapacity;

            Assert.Throws<ArgumentOutOfRangeException>(() => shop.ExpandStall(amount, 100));
            Assert.AreEqual(1000, shop.Gold);
            Assert.AreEqual(capacityBefore, shop.StallCapacity);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void ExpandWorkshop_NonPositiveAmount_ThrowsWithoutCharging(int amount)
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            int capacityBefore = shop.WorkshopCapacity;

            Assert.Throws<ArgumentOutOfRangeException>(() => shop.ExpandWorkshop(amount, 100));
            Assert.AreEqual(1000, shop.Gold);
            Assert.AreEqual(capacityBefore, shop.WorkshopCapacity);
        }

        [Test]
        public void ExpandStorage_CostExceedsGold_ThrowsAndDoesNotExpand()
        {
            var shop = DomainTestFactory.Shop(gold: 50);
            int capacityBefore = shop.StorageCapacity;

            Assert.Throws<InvalidOperationException>(() => shop.ExpandStorage(10, 100));
            Assert.AreEqual(capacityBefore, shop.StorageCapacity);
            Assert.AreEqual(50, shop.Gold);
        }

        [Test]
        public void ExpandStorage_NegativeCost_ThrowsAndDoesNotExpand()
        {
            var shop = DomainTestFactory.Shop();
            int capacityBefore = shop.StorageCapacity;

            Assert.Throws<ArgumentOutOfRangeException>(() => shop.ExpandStorage(10, -1));
            Assert.AreEqual(capacityBefore, shop.StorageCapacity);
        }

        [Test]
        public void ExpandStorage_RaisesCapacityAndChargesGold()
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            int capacityBefore = shop.StorageCapacity;
            int freeBefore = shop.StorageFree;

            shop.ExpandStorage(10, 100);

            Assert.AreEqual(capacityBefore + 10, shop.StorageCapacity);
            Assert.AreEqual(900, shop.Gold);
            Assert.AreEqual(freeBefore + 10, shop.StorageFree);
        }

        [Test]
        public void ExpandStall_RaisesCapacityAndChargesGold()
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            int capacityBefore = shop.StallCapacity;
            int freeBefore = shop.StallFree;

            shop.ExpandStall(10, 100);

            Assert.AreEqual(capacityBefore + 10, shop.StallCapacity);
            Assert.AreEqual(900, shop.Gold);
            Assert.AreEqual(freeBefore + 10, shop.StallFree);
        }

        [Test]
        public void ExpandWorkshop_RaisesCapacityAndChargesGold()
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            int capacityBefore = shop.WorkshopCapacity;
            int freeBefore = shop.WorkshopFree;

            shop.ExpandWorkshop(10, 100);

            Assert.AreEqual(capacityBefore + 10, shop.WorkshopCapacity);
            Assert.AreEqual(900, shop.Gold);
            Assert.AreEqual(freeBefore + 10, shop.WorkshopFree);
        }

        #endregion

        #region 습격 (Shrink · Loot · DiscardOverflow · Raid)

        [Test]
        public void ShrinkStorage_WithinCapacity_ReducesCapacityAndCreatesOverflow()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);

            int shrunk = shop.ShrinkStorage(4);

            Assert.AreEqual(4, shrunk);
            Assert.AreEqual(6, shop.StorageCapacity);
            Assert.IsTrue(shop.IsStorageOver);
            Assert.AreEqual(4, shop.StorageOverflow);
        }

        [Test]
        public void ShrinkStorage_Zero_ReturnsZeroAndIsNotAnError()
        {
            // "조용한 밤"은 정상 결과다 — ExpandStorage의 RequirePositive와 다른 지점.
            var shop = DomainTestFactory.Shop(storageCapacity: 10);

            int shrunk = 0;
            Assert.DoesNotThrow(() => shrunk = shop.ShrinkStorage(0));
            Assert.AreEqual(0, shrunk);
            Assert.AreEqual(10, shop.StorageCapacity);
        }

        [Test]
        public void ShrinkStorage_NegativeAmount_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.ShrinkStorage(-1));
        }

        [Test]
        public void ShrinkStorage_MoreThanCapacity_ClampsToZero()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10);

            int shrunk = shop.ShrinkStorage(999);

            Assert.AreEqual(10, shrunk);
            Assert.AreEqual(0, shop.StorageCapacity);
        }

        [Test]
        public void ShrinkStall_WithinCapacity_ReducesCapacity()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 10);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 10);

            int shrunk = shop.ShrinkStall(4);

            Assert.AreEqual(4, shrunk);
            Assert.AreEqual(6, shop.StallCapacity);
        }

        [Test]
        public void ShrinkStall_Zero_ReturnsZero()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 10);

            int shrunk = shop.ShrinkStall(0);

            Assert.AreEqual(0, shrunk);
            Assert.AreEqual(10, shop.StallCapacity);
        }

        [Test]
        public void ShrinkStall_NegativeAmount_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.ShrinkStall(-1));
        }

        [Test]
        public void ShrinkStall_MoreThanCapacity_ClampsToZero()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 10);

            int shrunk = shop.ShrinkStall(999);

            Assert.AreEqual(10, shrunk);
            Assert.AreEqual(0, shop.StallCapacity);
        }

        [Test]
        public void Loot_NullRng_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentNullException>(() => shop.Loot(null, 1));
        }

        [Test]
        public void Loot_NegativeCount_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Loot(new Random(1), -1));
        }

        [Test]
        public void Loot_TakesExactlyCount()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 20);

            var looted = shop.Loot(new Random(1), 5);

            Assert.AreEqual(5, looted.Total);
            Assert.AreEqual(15, shop.StockOf(ItemId.IronOre));
        }

        [Test]
        public void Loot_MoreThanPool_TakesOnlyWhatExists()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 3);

            var looted = shop.Loot(new Random(1), 10);

            Assert.AreEqual(3, looted.Total);
            Assert.AreEqual(0, shop.StockOf(ItemId.IronOre));
        }

        // ★ 확정 5번의 회귀 테스트 — 창고가 0이어도 매대는 여전히 습격 대상이어야 한다.
        [Test]
        public void Loot_AlsoTakesFromStall_WhenStorageIsEmpty()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 10);

            var looted = shop.Loot(new Random(1), 4);

            Assert.AreEqual(4, looted.Total);
            Assert.AreEqual(6, shop.DisplayedOf(ItemId.IronSword), "창고가 0인 상태에서도 매대가 털려야 한다.");
        }

        [Test]
        public void DiscardOverflow_NullRng_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentNullException>(() => shop.DiscardOverflow(null));
        }

        [Test]
        public void DiscardOverflow_ReducesStorageBackToCapacity()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10); // 창고를 정확히 꽉 채운다
            shop.ShrinkStorage(4); // 확정 2번 — 용량이 줄어 초과가 생긴다

            var discarded = shop.DiscardOverflow(new Random(1));

            Assert.AreEqual(4, discarded.Total);
            Assert.IsFalse(shop.IsStorageOver);
            Assert.AreEqual(0, shop.StorageOverflow);
        }

        [Test]
        public void DiscardOverflow_ResolvesStallOverflow()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 10);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 10);
            shop.ShrinkStall(3);

            var discarded = shop.DiscardOverflow(new Random(1));

            Assert.AreEqual(3, discarded.Total);
            Assert.AreEqual(7, shop.DisplayedTotal);
            Assert.LessOrEqual(shop.DisplayedTotal, shop.StallCapacity);
        }

        [Test]
        public void DiscardOverflow_StallOverflow_DoesNotReturnToStorage()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 100, stallCapacity: 10);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 10);
            shop.ShrinkStall(3);
            int storageBefore = shop.StorageUsed;

            shop.DiscardOverflow(new Random(1));

            Assert.AreEqual(storageBefore, shop.StorageUsed, "매대 초과분은 창고로 되돌아가면 안 된다 — 폐기돼야 한다.");
        }

        // ★ 로드맵 §6 Stage 1 검증 항목 — 결정론. 같은 시드는 같은 결과를 내야 밸런싱 재현이 가능하다.
        [Test]
        public void Loot_SameSeed_ProducesIdenticalResultsAcrossShops()
        {
            var shopA = DomainTestFactory.Shop();
            var shopB = DomainTestFactory.Shop();
            foreach (var material in ItemIds.Materials)
            {
                DomainTestFactory.GiveStock(shopA, material, 20);
                DomainTestFactory.GiveStock(shopB, material, 20);
            }
            DomainTestFactory.GiveDisplayed(shopA, ItemId.IronSword, 5);
            DomainTestFactory.GiveDisplayed(shopB, ItemId.IronSword, 5);

            var lootA = shopA.Loot(new Random(12345), 15);
            var lootB = shopB.Loot(new Random(12345), 15);

            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.AreEqual(lootA[id], lootB[id], $"{id} 결과가 같은 시드인데 달라졌다.");
            }
        }

        [Test]
        public void DiscardOverflow_SameSeed_ProducesIdenticalResults()
        {
            var shopA = DomainTestFactory.Shop(storageCapacity: 10);
            var shopB = DomainTestFactory.Shop(storageCapacity: 10);
            DomainTestFactory.GiveStock(shopA, ItemId.IronOre, 5);
            DomainTestFactory.GiveStock(shopA, ItemId.Leather, 5);
            DomainTestFactory.GiveStock(shopB, ItemId.IronOre, 5);
            DomainTestFactory.GiveStock(shopB, ItemId.Leather, 5);
            shopA.ShrinkStorage(6);
            shopB.ShrinkStorage(6);

            var discardedA = shopA.DiscardOverflow(new Random(777));
            var discardedB = shopB.DiscardOverflow(new Random(777));

            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.AreEqual(discardedA[id], discardedB[id], $"{id} 결과가 같은 시드인데 달라졌다.");
            }
        }

        [Test]
        public void Raid_SameSeed_ProducesIdenticalResults()
        {
            // storageCapacity는 GiveStock + GiveDisplayed 준비 단계(임시로 창고를 거쳐 간다)가
            // 넉넉히 통과할 만큼 크게 잡는다 — 검증 대상은 Raid의 결정론이지 창고 한도가 아니다.
            var shopA = DomainTestFactory.Shop(storageCapacity: 30, stallCapacity: 20);
            var shopB = DomainTestFactory.Shop(storageCapacity: 30, stallCapacity: 20);
            DomainTestFactory.GiveStock(shopA, ItemId.IronOre, 15);
            DomainTestFactory.GiveDisplayed(shopA, ItemId.IronSword, 10);
            DomainTestFactory.GiveStock(shopB, ItemId.IronOre, 15);
            DomainTestFactory.GiveDisplayed(shopB, ItemId.IronSword, 10);

            var raidA = shopA.Raid(new Random(2026), 5, 8, 5);
            var raidB = shopB.Raid(new Random(2026), 5, 8, 5);

            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.AreEqual(raidA.Looted[id], raidB.Looted[id], $"Looted {id}가 같은 시드인데 달라졌다.");
                Assert.AreEqual(raidA.Discarded[id], raidB.Discarded[id], $"Discarded {id}가 같은 시드인데 달라졌다.");
            }
            Assert.AreEqual(raidA.StorageCapacityLost, raidB.StorageCapacityLost);
            Assert.AreEqual(raidA.StallCapacityLost, raidB.StallCapacityLost);
        }

        // ★ 확정 3번의 회귀 테스트 — 약탈이 끝난 뒤에 용량이 깎이고, 그 결과로 폐기가 일어난다.
        // 순서가 반대(용량 먼저 깎고 약탈)였다면 최종 창고 사용량과 폐기 수량이 달라졌을 것이다.
        [Test]
        public void Raid_LootHappensBeforeCapacityLoss_SoDiscardReflectsPostLootStock()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10, stallCapacity: 0);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10); // 창고를 정확히 꽉 채운다

            var raid = shop.Raid(new Random(9), lootCount: 3, storageLoss: 5, stallLoss: 0);

            // 약탈로 3개가 빠져 StorageUsed는 7. 그 다음 용량이 5로 깎이므로 초과는 2 — 폐기도 2여야 한다.
            Assert.AreEqual(3, raid.TotalLooted);
            Assert.AreEqual(5, raid.StorageCapacityLost);
            Assert.AreEqual(2, raid.TotalDiscarded, "약탈 뒤 남은 7개 중 용량 5칸을 넘는 2개만 폐기돼야 한다.");
            Assert.AreEqual(5, shop.StorageUsed);
            Assert.IsFalse(shop.IsStorageOver);
        }

        #endregion
    }
}
