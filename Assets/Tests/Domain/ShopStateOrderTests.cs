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

        // ★ Stage 1에서 의미가 바뀐 지점.
        // 진열 "목표를 올리면" 창고가 비고, "내리면" 찬다 — 순 델타 합(TotalDisplayDelta)이
        // byStorage에 들어간다(ShopState.cs 참고). 이 테스트는 목표를 올리는 쪽만 본다.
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

        // 목표를 내리는 쪽 — MaxBuyable_DisplayedQuantityFreesStorage의 형제.
        // 매대에 5개가 이미 올라가 있는데 목표를 0으로 내리면, 그 5개가 창고로 돌아오므로
        // 창고 여유가 오히려 5만큼 줄어든다.
        [Test]
        public void MaxBuyable_LoweringDisplayTargetConsumesStorage()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 10, gold: 1000);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 5); // 매대 5, 창고 0
            var order = DomainTestFactory.Order(shop);                 // ResetOrder → 목표 = 5(현재 매대)
            var quote = DomainTestFactory.Quote(price: 1, marketStock: 1000);
            order.SetDisplay(ItemId.IronSword, 0);                     // 목표를 0으로 내린다

            // StorageFree(10) - 델타(0-5=-5) = 10 - (-5)... 아니다: byStorage = StorageFree - otherQuantity + delta.
            // otherQuantity(재료 쪽 자기 몫)는 0이고 delta = TotalDisplayDelta(order) = -5이므로
            // byStorage = 10 - 0 + (-5) = 5.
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

        // Stage 1에서 Preview가 MarketStock을 직접 보게 되면서, 시장 물량이 구속 상한인 경우에도
        // 위 성질이 성립한다 — 예전에는 예외였던 케이스다.
        [Test]
        public void MaxBuyable_ResultPlusOneBreaksPreview_WhenMarketStockIsTheBindingLimit()
        {
            var shop = DomainTestFactory.Shop(gold: 100000, storageCapacity: 1000);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 1, marketStock: 3);

            int max = shop.MaxBuyable(ItemId.IronOre, order, quote);
            Assert.AreEqual(3, max);
            order.SetBuy(ItemId.IronOre, max + 1);

            Assert.IsFalse(shop.Preview(order, quote).IsValid);
            Assert.IsTrue(shop.Preview(order, quote).IsMarketShort);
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

        // 이름 변경: Stage 1 전에는 "이미 매대에 있는 몫"을 또 빼서 이중 차감하는 버그가 있었다
        // (StallFree를 썼기 때문 — 현재 진열량을 한 번, byStall 계산에서 또 한 번 뺐다).
        // 목표 수량 계약에서는 "이미 매대에 있는 것도 목표를 유지하는 선택"이므로, 상한은
        // StallCapacity - otherTargets여야 한다. 기대값이 15 → 20으로 늘어난 것이 그 정정이다.
        [Test]
        public void MaxDisplayable_TargetIncludesWhatIsAlreadyOnTheStall()
        {
            var shop = DomainTestFactory.Shop(stallCapacity: 20);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 30);
            shop.Display(ItemId.IronSword, 5);
            var order = new PlayerOrder();

            Assert.AreEqual(20, shop.MaxDisplayable(ItemId.IronSword, order));
        }

        [Test]
        public void MaxDisplayable_NeverNegative()
        {
            // LeatherArmor 목표를 8로 크게 잡아 otherTargets(8) > StallCapacity(5)를 만든다.
            // byStall = 5 - 8 = -3인데 clamp로 0이 되는지를 본다(3으로는 byStall이 2가 되어
            // clamp를 타지 않는다).
            var shop = DomainTestFactory.Shop(stallCapacity: 5);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 20);
            shop.Display(ItemId.IronSword, 5);
            var order = new PlayerOrder();
            order.SetDisplay(ItemId.LeatherArmor, 8);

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
            Assert.AreEqual(4, preview.TotalDisplayTarget);
            Assert.AreEqual(4, preview.DisplayUpQuantity);
            Assert.AreEqual(0, preview.DisplayDownQuantity);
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

        // ShopStateTests.Buy_CostOverflowsInt_StillRejected의 Preview 쪽 짝. 이전에는 TotalBuyCost가
        // int였으므로 100000 * 100000(10^10)이 int 범위(약 21억)를 감아 양수/작은 값으로 잘못 계산되어
        // IsAffordable이 참이 될 수 있었다. long 승격 이후에는 정상적으로 거부된다.
        [Test]
        public void Preview_BuyCostOverflowsInt_IsNotAffordable()
        {
            var shop = DomainTestFactory.Shop(gold: int.MaxValue, storageCapacity: int.MaxValue);
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote(price: 100000, marketStock: int.MaxValue);
            order.SetBuy(ItemId.IronOre, 100000);

            var preview = shop.Preview(order, quote);

            Assert.IsFalse(preview.IsAffordable);
            Assert.IsFalse(preview.IsValid);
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
            shop.ResetOrder(order); // 목표 수량 계약에서는 Clear가 아니라 ResetOrder로 하루를 다시 시작한다

            var preview = shop.Preview(order, quote);

            Assert.AreEqual(shop.Gold, preview.GoldAfter);
            Assert.AreEqual(shop.StorageUsed, preview.StorageUsedAfter);
            Assert.AreEqual(shop.DisplayedTotal, preview.StallUsedAfter);
        }

        // 함정을 고정한다: `order.Clear()`로 하루를 시작하면(즉 ResetOrder를 쓰지 않으면)
        // 모든 완제품 목표가 0이 되어 "매대를 전부 비워라"는 주문이 된다. Clear는 여전히
        // 존재하지만(테스트/특수 목적), 하루 시작 절차로 쓰면 이렇게 매대가 빈다.
        [Test]
        public void Preview_ClearedOrderWithGoodsOnStall_MeansEmptyTheStall()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 100, stallCapacity: 20);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 5);
            var order = new PlayerOrder();
            order.Clear(); // 이미 비어 있지만, 의도를 드러내기 위해 명시적으로 호출한다.
            var quote = DomainTestFactory.Quote();

            var preview = shop.Preview(order, quote);

            Assert.AreEqual(0, preview.TotalDisplayTarget);
            Assert.AreEqual(0, preview.DisplayUpQuantity);
            Assert.AreEqual(5, preview.DisplayDownQuantity); // 매대에 있던 5개가 전부 내려간다
            Assert.IsTrue(preview.IsValid);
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

        // ★ 예전 이름(Apply_ProcessesDisplayBeforeBuy_SoFullStorageStillAccepts)의 근거였던
        // "매입을 먼저 처리하면 창고가 꽉 찬 상태라 Buy에서 터진다"는 이제 거짓이다 — Apply는
        // 더 이상 검사가 있는 Buy/Display를 쓰지 않고, Preview가 상계해서 검증을 이미 끝낸 뒤
        // 검사 없는 내부 이동만 한다. 이 테스트가 실제로 고정하는 것은 "Preview의 상계 자체가
        // 유효한 주문으로 판정한다"는 것이다.
        [Test]
        public void Apply_BuyFitsBecauseDisplayFreedStorage()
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

        #region 메워진 구멍 (Preview가 Apply의 성공을 보장한다)

        // Stage 1 전에는 Preview.IsValid가 Apply의 성공을 보장하지 않았다. Preview가 소지금·창고·매대만
        // 보고 재고와 시장 물량은 보지 않았기 때문이다 — 그 두 상한은 MaxBuyable/MaxDisplayable이
        // UI에서 막고 있을 뿐, 도메인 계약이 아니었다.
        //
        // Stage 1에서 닫혔다: Preview가 StockShort/MarketShort를 직접 보므로,
        // IsValid == true는 이제 Apply 성공을 보장한다.

        [Test]
        public void Apply_DisplayMoreThanStock_IsCaughtByPreview()
        {
            var shop = DomainTestFactory.Shop();
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();
            order.SetDisplay(ItemId.IronSword, 10);

            var preview = shop.Preview(order, quote);
            Assert.IsFalse(preview.IsValid);
            Assert.IsTrue(preview.IsStockShort);
            Assert.Throws<InvalidOperationException>(() => shop.Apply(order, quote));
            Assert.AreEqual(0, shop.DisplayedTotal);
        }

        [Test]
        public void Apply_InvalidOrder_LeavesStateUntouched()
        {
            // 더는 ItemIds.Products 순서에 의존하지 않는다 — Preview가 관문에서 이미 막으므로
            // Apply의 내부 이동 루프는 아예 실행되지 않는다.
            var shop = DomainTestFactory.Shop(stallCapacity: 20);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 3);
            // LeatherArmor는 재고 0
            var order = new PlayerOrder();
            var quote = DomainTestFactory.Quote();
            order.SetDisplay(ItemId.IronSword, 3);
            order.SetDisplay(ItemId.LeatherArmor, 5);

            Assert.Throws<InvalidOperationException>(() => shop.Apply(order, quote));
            Assert.AreEqual(0, shop.DisplayedOf(ItemId.IronSword));
            Assert.AreEqual(3, shop.StockOf(ItemId.IronSword));
            Assert.AreEqual(0, shop.DisplayedTotal);
        }

        [Test]
        public void Apply_BuyBeyondMarketStock_IsRejected()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 100, gold: 1000);
            var order = new PlayerOrder();
            var quote = QuoteBuilder.Default(price: 1).Stock(ItemId.IronOre, 3).Build();
            order.SetBuy(ItemId.IronOre, 10);

            var preview = shop.Preview(order, quote);
            Assert.Throws<InvalidOperationException>(() => shop.Apply(order, quote));
            Assert.AreEqual(0, shop.StockOf(ItemId.IronOre));
            Assert.IsTrue(preview.IsMarketShort);
            Assert.AreEqual(1000, shop.Gold);
        }

        #endregion

        #region 목표 수량 계약

        [Test]
        public void Apply_LoweringDisplayTarget_ReturnsGoodsToStorage()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 100, stallCapacity: 20);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 10);
            var order = DomainTestFactory.Order(shop); // 목표 = 10(현재 매대)
            var quote = DomainTestFactory.Quote();
            order.SetDisplay(ItemId.IronSword, 4);

            shop.Apply(order, quote);

            Assert.AreEqual(4, shop.DisplayedOf(ItemId.IronSword));
            Assert.AreEqual(6, shop.StockOf(ItemId.IronSword));
        }

        [Test]
        public void Apply_ResetOrderThenUntouchedOrder_LeavesStallUnchanged()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 100, stallCapacity: 20);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 7);
            var order = DomainTestFactory.Order(shop); // 손대지 않는다
            var quote = DomainTestFactory.Quote();

            Assert.DoesNotThrow(() => shop.Apply(order, quote));
            Assert.AreEqual(7, shop.DisplayedOf(ItemId.IronSword));
        }

        // 로드맵 §4-1 예시: 창고 100/100(철광석 80 + 갑옷 재고 20으로 가득 찬 상태) · 매대에는
        // 철검 20이 이미 올라가 있다. 철검 목표를 0으로 내리고(매대→창고 20) 갑옷 목표를 20으로
        // 올리면(창고→매대 20), 중간 상태는 창고 120/100로 용량을 넘지만 검사 없는 내부 이동
        // (①내리기 → ②올리기)이 최종 상태(100/100)만 보므로 성공한다.
        [Test]
        public void Apply_RoadmapExample_FullStorageSwapBetweenProducts_Succeeds()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 100, stallCapacity: 100);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 80);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 20); // 매대 20, 창고는 여전히 80
            DomainTestFactory.GiveStock(shop, ItemId.LeatherArmor, 20);  // 창고 100/100로 꽉 찬다
            var order = DomainTestFactory.Order(shop);                  // 목표: 철검 20
            var quote = DomainTestFactory.Quote();
            order.SetDisplay(ItemId.IronSword, 0);
            order.SetDisplay(ItemId.LeatherArmor, 20);

            var preview = shop.Preview(order, quote);
            Assert.IsTrue(preview.IsValid);
            Assert.DoesNotThrow(() => shop.Apply(order, quote));

            Assert.AreEqual(0, shop.DisplayedOf(ItemId.IronSword));
            Assert.AreEqual(20, shop.DisplayedOf(ItemId.LeatherArmor));
            Assert.AreEqual(100, shop.StorageUsed);
        }

        [Test]
        public void MinDisplayable_PreventsLoweringThatWouldOverflowStorage()
        {
            // 매대에 갑옷 20개(창고와 무관), 그 뒤 철검으로 창고를 100/100까지 채운다.
            // 갑옷 목표를 내리면 그만큼 창고가 차야 하는데 이미 꽉 찼으니 조금도 못 내린다 —
            // MinDisplayable은 현재 목표(20) 그대로를 바닥으로 잡아야 한다.
            var shop = DomainTestFactory.Shop(storageCapacity: 100, stallCapacity: 120);
            DomainTestFactory.GiveDisplayed(shop, ItemId.LeatherArmor, 20);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 100); // 창고를 꽉 채운다
            var order = DomainTestFactory.Order(shop); // 목표: 갑옷 20

            int min = shop.MinDisplayable(ItemId.LeatherArmor, order);

            Assert.AreEqual(20, min);
        }

        [Test]
        public void MinDisplayable_Result_KeepsPreviewValid()
        {
            // 창고에 5칸 여유를 남겨서 min이 현재 목표(20)보다 작게 나오게 한다(15) —
            // 그래야 "내리는" 경계값을 실제로 검증하게 된다.
            var shop = DomainTestFactory.Shop(storageCapacity: 105, stallCapacity: 120);
            DomainTestFactory.GiveDisplayed(shop, ItemId.LeatherArmor, 20);
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 100);
            var order = DomainTestFactory.Order(shop);
            var quote = DomainTestFactory.Quote();

            int min = shop.MinDisplayable(ItemId.LeatherArmor, order);
            Assert.AreEqual(15, min);
            order.SetDisplay(ItemId.LeatherArmor, min);

            Assert.IsTrue(shop.Preview(order, quote).IsValid);
        }

        #endregion

        #region 확정 후 재고·보유 예상 (ProjectedStockOf / ProjectedOnHandOf)

        [Test]
        public void ProjectedStockOf_NullOrder_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentNullException>(() => shop.ProjectedStockOf(ItemId.IronOre, null));
        }

        [Test]
        public void ProjectedStockOf_Material_AddsBuyQuantity()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 1000);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 5);
            var order = new PlayerOrder();
            order.SetBuy(ItemId.IronOre, 3);

            Assert.AreEqual(8, shop.ProjectedStockOf(ItemId.IronOre, order));
        }

        [Test]
        public void ProjectedStockOf_Product_RaisingTargetLowersStock()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 1000, stallCapacity: 1000);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 2); // 매대 2
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);    // GiveDisplayed가 창고를 거쳐 갔으므로 창고는 지금 0이다 — 여기서 10을 채운다
            var order = DomainTestFactory.Order(shop);                  // 목표 = 현재 매대(2)
            order.SetDisplay(ItemId.IronSword, 5);                      // 목표를 5로 올린다(델타 +3)

            Assert.AreEqual(7, shop.ProjectedStockOf(ItemId.IronSword, order));
        }

        [Test]
        public void ProjectedStockOf_Product_LoweringTargetRaisesStock()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 1000, stallCapacity: 1000);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 10); // 매대 10, 창고 0
            var order = DomainTestFactory.Order(shop);                  // 목표 = 10
            order.SetDisplay(ItemId.IronSword, 4);                      // 목표를 4로 내린다(델타 -6)

            Assert.AreEqual(6, shop.ProjectedStockOf(ItemId.IronSword, order));
        }

        [Test]
        public void ProjectedStockOf_DefaultOrderAfterResetOrder_MatchesCurrentStock()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 1000, stallCapacity: 1000);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 5);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 3);
            var order = DomainTestFactory.Order(shop); // ResetOrder 직후

            Assert.AreEqual(shop.StockOf(ItemId.IronOre), shop.ProjectedStockOf(ItemId.IronOre, order));
            Assert.AreEqual(shop.StockOf(ItemId.IronSword), shop.ProjectedStockOf(ItemId.IronSword, order));
        }

        [Test]
        public void ProjectedOnHandOf_NullOrder_Throws()
        {
            var shop = DomainTestFactory.Shop();
            Assert.Throws<ArgumentNullException>(() => shop.ProjectedOnHandOf(ItemId.IronOre, null));
        }

        [Test]
        public void ProjectedOnHandOf_Material_MatchesProjectedStockOf()
        {
            // 재료는 매대에 오르지 않으므로 ProjectedStockOf와 같다.
            var shop = DomainTestFactory.Shop(storageCapacity: 1000);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 5);
            var order = new PlayerOrder();
            order.SetBuy(ItemId.IronOre, 3);

            Assert.AreEqual(8, shop.ProjectedOnHandOf(ItemId.IronOre, order));
        }

        // 창고 10 · 매대 2에서 진열 목표를 올리거나 내려도 합계(12)는 그대로다 —
        // 진열은 창고와 매대 사이를 오갈 뿐, 합계에는 영향을 주지 않는다는 것이 이 메서드의 요지다.
        [Test]
        public void ProjectedOnHandOf_Product_UnaffectedByRaisingDisplayTarget()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 1000, stallCapacity: 1000);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 2); // 매대 2, 창고 0
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);    // 창고 10 · 매대 2
            var order = DomainTestFactory.Order(shop);                  // 목표 = 현재 매대(2)
            order.SetDisplay(ItemId.IronSword, 5);                      // 목표를 5로 올린다

            Assert.AreEqual(12, shop.ProjectedOnHandOf(ItemId.IronSword, order));
        }

        [Test]
        public void ProjectedOnHandOf_Product_UnaffectedByLoweringDisplayTarget()
        {
            var shop = DomainTestFactory.Shop(storageCapacity: 1000, stallCapacity: 1000);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 2); // 매대 2, 창고 0
            DomainTestFactory.GiveStock(shop, ItemId.IronSword, 10);    // 창고 10 · 매대 2
            var order = DomainTestFactory.Order(shop);                  // 목표 = 현재 매대(2)
            order.SetDisplay(ItemId.IronSword, 4);                      // 목표를 4로 내린다

            Assert.AreEqual(12, shop.ProjectedOnHandOf(ItemId.IronSword, order));
        }

        #endregion
    }
}
