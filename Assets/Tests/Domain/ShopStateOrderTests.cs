using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // ③영업 주문 처리 면만 모아 둔 픽스처. ShopStateTests와 일부러 분리했다 —
    // 프로토타입_구현_로드맵.md Stage 1이 진열 슬라이더를 "오늘 올릴 개수"에서
    // "매대 목표 수량"으로 바꾸면서 이 네 메서드를 전부 수술하기 때문에,
    // 그때 깨지는 테스트가 이 파일 하나로 모이게 하려는 것이다.
    [TestFixture]
    public class ShopStateOrderTests
    {
        #region MaxBuyable

        [Test]
        public void MaxBuyable_NullOrder_Throws()
        {
            var shop = DomainTestFactory.Shop();
            var quote = DomainTestFactory.Quote();

            Assert.Throws<ArgumentNullException>(() => shop.MaxBuyable(ItemId.IronOre, null, quote));
        }

        [Test]
        public void MaxBuyable_Product_ReturnsZero()
        {
            var shop = DomainTestFactory.Shop();
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();

            Assert.AreEqual(0, shop.MaxBuyable(ItemId.IronSword, order, quote));
        }

        [Test]
        public void MaxBuyable_LimitedByGold()
        {
            var shop = DomainTestFactory.Shop(gold: 100, storageCapacity: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10, marketStock: 1000);

            Assert.AreEqual(10, shop.MaxBuyable(ItemId.IronOre, order, quote));
        }

        [Test]
        public void MaxBuyable_LimitedByStorageFree()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 7);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 1, marketStock: 1000);

            Assert.AreEqual(7, shop.MaxBuyable(ItemId.IronOre, order, quote));
        }

        [Test]
        public void MaxBuyable_LimitedByMarketStock()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 1, marketStock: 3);

            Assert.AreEqual(3, shop.MaxBuyable(ItemId.IronOre, order, quote));
        }

        [Test]
        public void MaxBuyable_ZeroPrice_IsNotLimitedByGold()
        {
            // 0으로 나누지 않고 int.MaxValue로 취급한다.
            var shop = DomainTestFactory.Shop(gold: 0, storageCapacity: 5);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 0, marketStock: 1000);

            Assert.AreEqual(5, shop.MaxBuyable(ItemId.IronOre, order, quote));
        }

        [Test]
        public void MaxBuyable_NeverNegative()
        {
            var shop = DomainTestFactory.Shop(gold: 0);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10);

            Assert.GreaterOrEqual(shop.MaxBuyable(ItemId.IronOre, order, quote), 0);
            Assert.AreEqual(0, shop.MaxBuyable(ItemId.IronOre, order, quote));
        }

        [Test]
        public void MaxBuyable_SubtractsOtherMaterialsBudget()
        {
            // 예산은 품목이 나눠 쓴다.
            var shop = DomainTestFactory.Shop(gold: 100, storageCapacity: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10);
            order.SetBuy(ItemId.IronOre, 5);

            Assert.AreEqual(5, shop.MaxBuyable(ItemId.Leather, order, quote));
        }

        [Test]
        public void MaxBuyable_SubtractsOtherMaterialsStorage()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 0);
            order.SetBuy(ItemId.IronOre, 4);

            Assert.AreEqual(6, shop.MaxBuyable(ItemId.Leather, order, quote));
        }

        // ★ 자기 몫을 빼지 않으면 슬라이더를 현재 값에서 다시 올릴 수 없다(ShopState.cs:261).
        [Test]
        public void MaxBuyable_ExcludesItsOwnShare()
        {
            var shop = DomainTestFactory.Shop(gold: 100, storageCapacity: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10);
            order.SetBuy(ItemId.IronOre, 5);

            Assert.AreEqual(10, shop.MaxBuyable(ItemId.IronOre, order, quote));
        }

        // ★ Stage 1에서 의미가 바뀌는 지점.
        // 진열은 창고를 비워주므로 그만큼 매입 여유가 늘어난다(ShopState.cs:267).
        // Stage 1에서 진열이 "목표 수량"이 되면 이 항은 순 델타 합으로 바뀌어야 한다 — 그때 이 테스트가 깨진다.
        [Test]
        public void MaxBuyable_DisplayedQuantityFreesStorage()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10, gold: 1000);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 1, marketStock: 1000);
            order.SetDisplay(ItemId.IronSword, 5);

            Assert.AreEqual(5, shop.MaxBuyable(ItemId.IronOre, order, quote));
        }

        [Test]
        public void MaxBuyable_ResultKeepsPreviewValid()
        {
            var shop = DomainTestFactory.Shop(gold: 100, storageCapacity: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10, marketStock: 1000);

            int max = shop.MaxBuyable(ItemId.IronOre, order, quote);
            order.SetBuy(ItemId.IronOre, max);

            Assert.IsTrue(shop.Preview(order, quote).IsValid);
        }

        // 시장 물량이 상한을 결정하는 경우에는 성립하지 않는다 — Preview가 MarketStock을 보지 않기 때문이다.
        [Test]
        public void MaxBuyable_ResultPlusOneBreaksPreview()
        {
            var shop = DomainTestFactory.Shop(gold: 100, storageCapacity: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10, marketStock: 1000);

            int max = shop.MaxBuyable(ItemId.IronOre, order, quote);
            order.SetBuy(ItemId.IronOre, max + 1);

            Assert.IsFalse(shop.Preview(order, quote).IsValid);
        }

        #endregion

        #region MaxDisplayable

        [Test]
        public void MaxDisplayable_NullOrder_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentNullException>(() => shop.MaxDisplayable(ItemId.IronSword, null));
        }

        [Test]
        public void MaxDisplayable_Material_ReturnsZero()
        {
            var shop = DomainTestFactory.Shop();
            var order = new PlayerOrder();

            Assert.AreEqual(0, shop.MaxDisplayable(ItemId.IronOre, order));
        }

        [Test]
        public void MaxDisplayable_LimitedByStock()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 20);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 7);
            var order = new PlayerOrder();

            Assert.AreEqual(7, shop.MaxDisplayable(ItemId.IronSword, order));
        }

        [Test]
        public void MaxDisplayable_LimitedByStallFree()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 5);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 20);
            var order = new PlayerOrder();

            Assert.AreEqual(5, shop.MaxDisplayable(ItemId.IronSword, order));
        }

        [Test]
        public void MaxDisplayable_SubtractsOtherProducts()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 10);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 20);
            DomainTestFactory.GiveStock(shop, ItemId.LeatherArmor, 20);
            var order = new PlayerOrder();
            order.SetDisplay(ItemId.LeatherArmor, 4);

            Assert.AreEqual(6, shop.MaxDisplayable(ItemId.IronSword, order));
        }

        [Test]
        public void MaxDisplayable_ExcludesItsOwnShare()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 10);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 20);
            var order = new PlayerOrder();
            order.SetDisplay(ItemId.IronSword, 4);

            Assert.AreEqual(10, shop.MaxDisplayable(ItemId.IronSword, order));
        }

        [Test]
        public void MaxDisplayable_CountsAlreadyDisplayedAgainstStall()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 20);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 30);
            shop.Display(ItemId.IronSword, 5);
            var order = new PlayerOrder();

            Assert.AreEqual(15, shop.MaxDisplayable(ItemId.IronSword, order));
        }

        [Test]
        public void MaxDisplayable_NeverNegative()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 5);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 20);
            shop.Display(ItemId.IronSword, 5);
            var order = new PlayerOrder();
            order.SetDisplay(ItemId.LeatherArmor, 3);

            Assert.AreEqual(0, shop.MaxDisplayable(ItemId.IronSword, order));
        }

        [Test]
        public void MaxDisplayable_ResultKeepsPreviewValid()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 10);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 20);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();

            int max = shop.MaxDisplayable(ItemId.IronSword, order);
            order.SetDisplay(ItemId.IronSword, max);

            Assert.IsTrue(shop.Preview(order, quote).IsValid);
        }

        #endregion

        #region Preview

        [Test]
        public void Preview_NullOrder_Throws()
        {
            var shop = DomainTestFactory.Shop();
            var quote = DomainTestFactory.Quote();

            Assert.Throws<ArgumentNullException>(() => shop.Preview(null, quote));
        }

        [Test]
        public void Preview_EmptyOrder_MirrorsCurrentState()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 5);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();

            var preview = shop.Preview(order, quote);

            Assert.AreEqual(shop.Gold, preview.GoldAfter);
            Assert.AreEqual(shop.StorageUsed, preview.StorageUsedAfter);
            Assert.AreEqual(shop.DisplayedTotal, preview.StallUsedAfter);
            Assert.IsTrue(preview.IsValid);
        }

        [Test]
        public void Preview_BuyRaisesStorageAndLowersGold()
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10);
            order.SetBuy(ItemId.IronOre, 5);

            var preview = shop.Preview(order, quote);

            Assert.AreEqual(5, preview.TotalBuyQuantity);
            Assert.AreEqual(50, preview.TotalBuyCost);
            Assert.AreEqual(950, preview.GoldAfter);
            Assert.AreEqual(5, preview.StorageUsedAfter);
        }

        [Test]
        public void Preview_DisplayLowersStorageAndRaisesStall()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();
            order.SetDisplay(ItemId.IronSword, 4);

            var preview = shop.Preview(order, quote);

            Assert.AreEqual(6, preview.StorageUsedAfter);
            Assert.AreEqual(4, preview.StallUsedAfter);
            Assert.AreEqual(4, preview.TotalDisplayQuantity);
        }

        [Test]
        public void Preview_OverBudget_IsNotAffordable()
        {
            var shop = DomainTestFactory.Shop(gold: 50);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10);
            order.SetBuy(ItemId.IronOre, 10);

            var preview = shop.Preview(order, quote);

            Assert.IsFalse(preview.IsAffordable);
            Assert.IsFalse(preview.IsValid);
        }

        [Test]
        public void Preview_OverStorage_IsStorageOver()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 5);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 1);
            order.SetBuy(ItemId.IronOre, 10);

            var preview = shop.Preview(order, quote);

            Assert.IsTrue(preview.IsStorageOver);
            Assert.IsFalse(preview.IsValid);
        }

        [Test]
        public void Preview_OverStall_IsStallOver()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 3);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();
            order.SetDisplay(ItemId.IronSword, 4);

            var preview = shop.Preview(order, quote);

            Assert.IsTrue(preview.IsStallOver);
            Assert.IsFalse(preview.IsValid);
        }

        [Test]
        public void Preview_DoesNotMutateState()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10);
            order.SetBuy(ItemId.IronOre, 3);
            order.SetDisplay(ItemId.IronSword, 3);

            int goldBefore = shop.Gold;
            int storageBefore = shop.StorageUsed;
            int displayBefore = shop.DisplayedTotal;
            int workshopBefore = shop.WorkshopUsed;

            shop.Preview(order, quote);
            shop.Preview(order, quote);
            shop.Preview(order, quote);

            Assert.AreEqual(goldBefore, shop.Gold);
            Assert.AreEqual(storageBefore, shop.StorageUsed);
            Assert.AreEqual(displayBefore, shop.DisplayedTotal);
            Assert.AreEqual(workshopBefore, shop.WorkshopUsed);
        }

        // 진열과 매입을 상계해서 본다(ShopState.cs:302). Apply가 진열을 먼저 처리하는 이유다.
        [Test]
        public void Preview_DisplayOffsetsBuyInStorage()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10, stallCapacity: 20, gold: 1000);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 1);
            order.SetDisplay(ItemId.IronSword, 5);
            order.SetBuy(ItemId.IronOre, 5);

            var preview = shop.Preview(order, quote);

            Assert.AreEqual(10, preview.StorageUsedAfter);
            Assert.IsFalse(preview.IsStorageOver);
            Assert.IsTrue(preview.IsValid);
        }

        #endregion

        #region Apply

        [Test]
        public void Apply_NullOrder_Throws()
        {
            var shop = DomainTestFactory.Shop();
            var quote = DomainTestFactory.Quote();

            Assert.Throws<ArgumentNullException>(() => shop.Apply(null, quote));
        }

        [Test]
        public void Apply_EmptyOrder_ChangesNothing()
        {
            var shop = DomainTestFactory.Shop();
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();

            int goldBefore = shop.Gold;
            int storageBefore = shop.StorageUsed;
            int displayBefore = shop.DisplayedTotal;

            shop.Apply(order, quote);

            Assert.AreEqual(goldBefore, shop.Gold);
            Assert.AreEqual(storageBefore, shop.StorageUsed);
            Assert.AreEqual(displayBefore, shop.DisplayedTotal);
        }

        [Test]
        public void Apply_BuyOnly_MatchesPreview()
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10);
            order.SetBuy(ItemId.IronOre, 5);
            var preview = shop.Preview(order, quote);

            shop.Apply(order, quote);

            Assert.AreEqual(preview.GoldAfter, shop.Gold);
            Assert.AreEqual(preview.StorageUsedAfter, shop.StorageUsed);
            Assert.AreEqual(5, shop.StockOf(ItemId.IronOre));
        }

        [Test]
        public void Apply_DisplayOnly_MatchesPreview()
        {
            var shop = DomainTestFactory.Shop();
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();
            order.SetDisplay(ItemId.IronSword, 4);
            var preview = shop.Preview(order, quote);

            shop.Apply(order, quote);

            Assert.AreEqual(preview.StorageUsedAfter, shop.StorageUsed);
            Assert.AreEqual(preview.StallUsedAfter, shop.DisplayedTotal);
            Assert.AreEqual(4, shop.DisplayedOf(ItemId.IronSword));
        }

        [Test]
        public void Apply_BuyAndDisplay_MatchesPreview()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10, stallCapacity: 20, gold: 1000);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 1);
            order.SetDisplay(ItemId.IronSword, 5);
            order.SetBuy(ItemId.IronOre, 5);
            var preview = shop.Preview(order, quote);

            shop.Apply(order, quote);

            Assert.AreEqual(preview.GoldAfter, shop.Gold);
            Assert.AreEqual(preview.StorageUsedAfter, shop.StorageUsed);
            Assert.AreEqual(preview.StallUsedAfter, shop.DisplayedTotal);
        }

        [Test]
        public void Apply_ThenOrderClear_LetsPreviewMirrorStateAgain()
        {
            var shop = DomainTestFactory.Shop(gold: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10);
            order.SetBuy(ItemId.IronOre, 5);

            shop.Apply(order, quote);
            order.Clear();

            var preview = shop.Preview(order, quote);

            Assert.AreEqual(shop.Gold, preview.GoldAfter);
            Assert.AreEqual(shop.StorageUsed, preview.StorageUsedAfter);
            Assert.AreEqual(shop.DisplayedTotal, preview.StallUsedAfter);
        }

        // ★ Preview 검사가 맨 앞이므로 아무것도 움직이지 않는다.
        [Test]
        public void Apply_InvalidOrder_ThrowsAndLeavesStateUntouched()
        {
            var shop = DomainTestFactory.Shop(gold: 50);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 10);
            order.SetBuy(ItemId.IronOre, 10);

            Assert.Throws<InvalidOperationException>(() => shop.Apply(order, quote));
            Assert.AreEqual(50, shop.Gold);
            Assert.AreEqual(0, shop.StockOf(ItemId.IronOre));
            Assert.AreEqual(0, shop.DisplayedTotal);
        }

        // ★ 매입을 먼저 처리하면 창고가 꽉 찬 상태라 Buy에서 터진다(ShopState.cs:319-320).
        [Test]
        public void Apply_ProcessesDisplayBeforeBuy_SoFullStorageStillAccepts()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10, gold: 1000);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 1);
            order.SetDisplay(ItemId.IronSword, 5);
            order.SetBuy(ItemId.IronOre, 5);

            Assert.DoesNotThrow(() => shop.Apply(order, quote));
            Assert.AreEqual(5, shop.StockOf(ItemId.IronOre));
            Assert.AreEqual(5, shop.DisplayedOf(ItemId.IronSword));
            Assert.AreEqual(10, shop.StorageUsed);
        }

        #endregion

        #region 알려진 구멍 (Preview가 잡지 못하는 것)

        // Preview.IsValid는 Apply의 성공을 보장하지 않는다. Preview는 소지금·창고·매대만 보고
        // 재고와 시장 물량은 보지 않는다 — 그 두 상한은 MaxBuyable/MaxDisplayable이 UI에서
        // 막고 있을 뿐, 도메인 계약이 아니다.
        //
        // 아래는 "현재 이렇게 동작한다"를 고정한 테스트다. 프로토타입_구현_로드맵.md Stage 1이
        // 이 구멍을 메우면 기대값이 뒤집힌다. 그때 깨지는 것이 의도된 신호다.

        [Test]
        public void Apply_DisplayMoreThanStock_PassesPreviewButThrows()
        {
            var shop = DomainTestFactory.Shop();
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();
            order.SetDisplay(ItemId.IronSword, 10);

            // 창고 사용량이 -10으로 계산되어 초과 판정을 빠져나간다.
            Assert.IsTrue(shop.Preview(order, quote).IsValid);
            Assert.Throws<InvalidOperationException>(() => shop.Apply(order, quote));
        }

        [Test]
        public void Apply_PartialFailure_LeavesStatePartiallyChanged()
        {
            // ItemIds.Products 순서가 IronSword, LeatherArmor, Potion이라 IronSword가 먼저 처리된다.
            // 이 테스트는 그 순서에 의존한다.
            var shop = DomainTestFactory.Shop(stallCapacity: 20);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 3);
            // LeatherArmor는 재고 0
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();
            order.SetDisplay(ItemId.IronSword, 3);
            order.SetDisplay(ItemId.LeatherArmor, 5);

            Assert.Throws<InvalidOperationException>(() => shop.Apply(order, quote));
            // Apply는 원자적이지 않다 — 먼저 처리된 품목은 이미 매대에 올라가 있다.
            Assert.AreEqual(3, shop.DisplayedOf(ItemId.IronSword));
        }

        [Test]
        public void Apply_BuyBeyondMarketStock_Succeeds()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 100, gold: 1000);
            var order = new PlayerOrder();
            var quote = QuoteBuilder.Default(price: 1).Stock(ItemId.IronOre, 3).Build();
            order.SetBuy(ItemId.IronOre, 10);

            // 시장에 3개뿐인데 10개를 샀다 — Preview도 Buy도 MarketStock을 보지 않는다. MaxBuyable만 본다.
            Assert.DoesNotThrow(() => shop.Apply(order, quote));
            Assert.AreEqual(10, shop.StockOf(ItemId.IronOre));
        }

        #endregion
    }
}
