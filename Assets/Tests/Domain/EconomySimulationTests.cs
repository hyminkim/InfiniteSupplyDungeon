using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class EconomySimulationTests
    {
        #region 초기화 계약

        [Test]
        public void AdvanceDay_BeforeInitialize_Throws()
        {
            var shop = DomainTestFactory.Shop();
            var sim = new EconomySimulation(DomainTestFactory.Params(), shop, new Random(1));
            var order = new PlayerOrder();

            Assert.Throws<InvalidOperationException>(() => sim.AdvanceDay(order));
        }

        [Test]
        public void Initialize_CalledTwice_Throws()
        {
            var shop = DomainTestFactory.Shop();
            var sim = new EconomySimulation(DomainTestFactory.Params(), shop, new Random(1));

            sim.Initialize();

            Assert.Throws<InvalidOperationException>(() => sim.Initialize());
        }

        [Test]
        public void Initialize_GivesDay1BasePriceQuote()
        {
            var p = DomainTestFactory.Params();
            var shop = DomainTestFactory.Shop();
            var sim = new EconomySimulation(p, shop, new Random(1));

            var quote = sim.Initialize();

            Assert.AreEqual(1, quote.Day);
            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.AreEqual(p.BasePriceOf(id), quote[id].Price, $"{id} 기준가가 다르다.");
            }
        }

        #endregion

        #region 유효하지 않은 주문

        [Test]
        public void AdvanceDay_InvalidOrder_ThrowsAndStateUnchanged()
        {
            var p = DomainTestFactory.Params();
            var shop = DomainTestFactory.Shop(gold: 100, storageCapacity: 50);
            var sim = new EconomySimulation(p, shop, new Random(1));
            sim.Initialize();

            var order = DomainTestFactory.Order(shop);
            order.SetBuy(ItemId.IronOre, 1_000_000); // 소지금·창고·시장 물량 전부를 넘는 값

            int goldBefore = shop.Gold;
            int partyGoldBefore = sim.Party.Gold;
            int dayBefore = sim.Day;
            int storageBefore = shop.StorageUsed;

            Assert.Throws<InvalidOperationException>(() => sim.AdvanceDay(order));

            Assert.AreEqual(goldBefore, shop.Gold, "상점 소지금이 바뀌면 안 된다.");
            Assert.AreEqual(partyGoldBefore, sim.Party.Gold, "모험가 지갑이 바뀌면 안 된다.");
            Assert.AreEqual(dayBefore, sim.Day, "Day가 진행되면 안 된다.");
            Assert.AreEqual(storageBefore, shop.StorageUsed, "창고 재고가 바뀌면 안 된다.");
        }

        #endregion

        #region 폐쇄계 — 매입 대금

        [Test]
        public void AdvanceDay_BuyCost_CreditedToPartyWallet()
        {
            var p = DomainTestFactory.Params();
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 1000);
            var sim = new EconomySimulation(p, shop, new Random(5));
            var quote = sim.Initialize();

            // ResetOrder 직후라 진열 목표 == 현재 진열량(0)이다 → 오늘 판매가 전혀 일어나지 않는다.
            // 그래야 매입 대금만 순수하게 지갑에 더해지는지 격리해서 볼 수 있다.
            var order = DomainTestFactory.Order(shop);
            int buyQty = Math.Min(5, shop.MaxBuyable(ItemId.IronOre, order, quote));
            Assert.Greater(buyQty, 0, "테스트 전제: 살 수 있는 수량이 있어야 한다.");
            order.SetBuy(ItemId.IronOre, buyQty);

            var preview = shop.Preview(order, quote);
            int expectedBuyCost = (int)preview.TotalBuyCost;
            int partyGoldBefore = sim.Party.Gold;

            sim.AdvanceDay(order);

            Assert.AreEqual(partyGoldBefore + expectedBuyCost, sim.Party.Gold,
                "매입 대금이 그대로 모험가 지갑으로 들어가야 한다(폐쇄계).");
        }

        #endregion

        #region 저녁 판매 — 수요/지갑 상한

        [Test]
        public void AdvanceDay_EveningSale_CappedByDemand_NotByWallet()
        {
            var p = DomainTestFactory.Params(adventurerInitialPopulation: 10);
            p.BasePrice[(int)ItemId.IronSword] = 1; // 지갑이 걸리지 않도록 가격을 아주 낮게 잡는다
            int expectedDemand = p.MarketProductDemandReference * p.AdventurerInitialPopulation / p.AdventurerInitialPopulation;

            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, stallCapacity: 100);
            // 진열량을 수요보다 훨씬 크게 만들어 둔다 — 수요만 걸리게 하려는 것.
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, expectedDemand + 45);

            var sim = new EconomySimulation(p, shop, new Random(2));
            sim.Initialize();
            var order = DomainTestFactory.Order(shop); // 진열 목표 = 현재 진열량(변화 없음)

            var result = sim.AdvanceDay(order);

            Assert.AreEqual(expectedDemand, result.SoldQuantity[ItemId.IronSword],
                "지갑이 넉넉하면 수요 상한에서 막혀야 한다.");
        }

        [Test]
        public void AdvanceDay_EveningSale_CappedByWallet_NotByDemand()
        {
            var p = DomainTestFactory.Params(adventurerInitialPopulation: 10);
            // 수요(5개)보다 지갑이 먼저 걸리도록 가격을 높게 잡는다. AdventurerInitialGold는
            // DomainTestFactory.Params 기본값 500이다. 500 / 120 = 4 < 수요 5.
            p.BasePrice[(int)ItemId.IronSword] = 120;
            int expectedDemand = p.MarketProductDemandReference * p.AdventurerInitialPopulation / p.AdventurerInitialPopulation;
            int expectedWalletCap = p.AdventurerInitialGold / p.BasePriceOf(ItemId.IronSword);
            Assert.Less(expectedWalletCap, expectedDemand, "테스트 전제: 지갑 상한이 수요보다 작아야 한다.");

            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, stallCapacity: 100);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, expectedDemand + 45);

            var sim = new EconomySimulation(p, shop, new Random(2));
            sim.Initialize();
            var order = DomainTestFactory.Order(shop);

            var result = sim.AdvanceDay(order);

            Assert.AreEqual(expectedWalletCap, result.SoldQuantity[ItemId.IronSword],
                "수요가 넉넉하면 지갑 상한에서 막혀야 한다.");
        }

        #endregion

        #region 파산 유예

        [Test]
        public void AdvanceDay_GoldLessThanUpkeep_DoesNotThrow_AndGoldStaysNonNegative()
        {
            var p = DomainTestFactory.Params(); // UpkeepPerDay = 50
            var shop = DomainTestFactory.Shop(gold: 10); // 유지비보다 훨씬 적다
            var sim = new EconomySimulation(p, shop, new Random(3));
            sim.Initialize();
            var order = DomainTestFactory.Order(shop); // 매입 0 · 판매 없음(진열 0)

            DayResult result = null;
            Assert.DoesNotThrow(() => result = sim.AdvanceDay(order));

            Assert.GreaterOrEqual(shop.Gold, 0);
            Assert.AreEqual(0, shop.Gold, "10 G뿐이었으니 유지비로 전부 나가야 한다.");
            Assert.AreEqual(10, sim.UpkeepPaidTotal, "유지비를 우선 채우고 나머지(0)를 세금으로 낸다.");
            Assert.AreEqual(0, sim.TaxPaidTotal);
            Assert.IsNotNull(result);
        }

        #endregion

        #region Stage 1 함정 회귀 — ResetOrder 시점

        [Test]
        public void AdvanceDay_AfterCall_OrderDisplayTargetsMatchEndOfDayStall()
        {
            var p = DomainTestFactory.Params(adventurerInitialPopulation: 10);
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, stallCapacity: 50);
            DomainTestFactory.GiveDisplayed(shop, ItemId.IronSword, 10);

            var sim = new EconomySimulation(p, shop, new Random(9));
            sim.Initialize();
            var order = DomainTestFactory.Order(shop); // 목표 = 현재 진열량(10)

            sim.AdvanceDay(order);

            // 저녁 판매로 IronSword 매대가 줄었을 것이다. ResetOrder가 Apply 직후가 아니라
            // 하루가 끝난 시점(밤까지 다 끝난 뒤)에 불려야, 목표가 "오늘 실제로 남은 매대 수량"과
            // 같아져서 내일 주문이 StockShort로 막히지 않는다.
            foreach (var product in ItemIds.Products)
            {
                Assert.AreEqual(shop.DisplayedOf(product), order.DisplayOf(product),
                    $"{product}의 목표 수량이 하루가 끝난 시점의 매대 수량과 달라졌다.");
            }
        }

        #endregion

        #region 1000일 루프

        [Test]
        public void ThousandDayLoop_NoExceptions_AllInvariantsHold()
        {
            var p = DomainTestFactory.Params();
            const int initialShopGold = 1000;
            var shop = DomainTestFactory.Shop(gold: initialShopGold, storageCapacity: 500, stallCapacity: 100, workshopCapacity: 50);
            var sim = new EconomySimulation(p, shop, new Random(12345));
            sim.Initialize();
            var order = DomainTestFactory.Order(shop);

            int initialTotal = initialShopGold + p.AdventurerInitialGold;

            int raidCount = 0;
            int bankruptDays = 0;
            int minPopulation = int.MaxValue;
            int maxPopulation = int.MinValue;

            for (int day = 1; day <= 1000; day++)
            {
                var quote = sim.CurrentQuote;
                AutoOrder(shop, order, quote);

                DayResult result = null;
                Assert.DoesNotThrow(() => result = sim.AdvanceDay(order), $"Day {day}에서 예외가 발생했다.");

                Assert.GreaterOrEqual(shop.Gold, 0, $"Day {day}: 상점 소지금이 음수다.");
                Assert.GreaterOrEqual(sim.Party.Gold, 0, $"Day {day}: 모험가 지갑이 음수다.");
                Assert.GreaterOrEqual(sim.Party.Population, 0, $"Day {day}: 인구가 음수다.");
                Assert.GreaterOrEqual(sim.Dungeon.Resources, 0, $"Day {day}: 던전 매장량이 음수다.");

                for (int i = 0; i < ItemIds.Count; i++)
                {
                    var id = (ItemId)i;
                    Assert.GreaterOrEqual(shop.StockOf(id), 0, $"Day {day}: {id} 창고 재고가 음수다.");
                    Assert.GreaterOrEqual(shop.DisplayedOf(id), 0, $"Day {day}: {id} 진열 수량이 음수다.");
                    Assert.GreaterOrEqual(shop.InWorkshopOf(id), 0, $"Day {day}: {id} 공방 수량이 음수다.");
                }

                // 가격 밴드: MarketModel.ComputePrice의 클램프 식을 그대로 재현해 확인한다.
                for (int i = 0; i < ItemIds.Count; i++)
                {
                    var id = (ItemId)i;
                    int b = p.BasePriceOf(id);
                    long lo = Math.Max(1, (long)b * (100 - p.PriceSwingPercent) / 100);
                    long hi = Math.Max(lo, (long)b * (100 + p.PriceSwingPercent) / 100);
                    int price = sim.CurrentQuote[id].Price;
                    Assert.GreaterOrEqual(price, lo, $"Day {day}: {id} 가격이 하한 밴드 아래다.");
                    Assert.LessOrEqual(price, hi, $"Day {day}: {id} 가격이 상한 밴드 위다.");
                }

                // ★ 폐쇄계 총량 보존: 유지비·세금만이 계 밖으로 나가는 유일한 통로다.
                int total = shop.Gold + sim.Party.Gold + sim.UpkeepPaidTotal + sim.TaxPaidTotal;
                Assert.AreEqual(initialTotal, total, $"Day {day}: 폐쇄계 총량이 어긋났다.");

                if (!result.Raid.IsQuiet) raidCount++;
                if (shop.Gold == 0) bankruptDays++;
                minPopulation = Math.Min(minPopulation, sim.Party.Population);
                maxPopulation = Math.Max(maxPopulation, sim.Party.Population);
            }

            TestContext.Out.WriteLine($"1000일 루프 관측: 습격 {raidCount}회, 소지금 0(파산 유예) {bankruptDays}일, " +
                                       $"인구 {minPopulation}~{maxPopulation}, 최종 인구 {sim.Party.Population}, " +
                                       $"최종 상점 소지금 {shop.Gold}, 최종 모험가 지갑 {sim.Party.Gold}, " +
                                       $"누적 유지비 {sim.UpkeepPaidTotal}, 누적 세금 {sim.TaxPaidTotal}");
        }

        #endregion

        #region 결정성

        [Test]
        public void Determinism_SameSeed_ProducesIdenticalDayResultSequence()
        {
            var results1 = RunDays(seed: 999, days: 100);
            var results2 = RunDays(seed: 999, days: 100);

            for (int i = 0; i < results1.Length; i++)
                AssertDayResultEqual(results1[i], results2[i], i);
        }

        static DayResult[] RunDays(int seed, int days)
        {
            var p = DomainTestFactory.Params();
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, stallCapacity: 100, workshopCapacity: 50);
            var sim = new EconomySimulation(p, shop, new Random(seed));
            sim.Initialize();
            var order = DomainTestFactory.Order(shop);

            var results = new DayResult[days];
            for (int i = 0; i < days; i++)
            {
                AutoOrder(shop, order, sim.CurrentQuote);
                results[i] = sim.AdvanceDay(order);
            }
            return results;
        }

        static void AssertDayResultEqual(DayResult a, DayResult b, int index)
        {
            string ctx = $"day index {index}";
            Assert.AreEqual(a.Day, b.Day, $"{ctx}: Day");

            AssertItemTallyEqual(a.SoldQuantity, b.SoldQuantity, $"{ctx}: SoldQuantity");
            AssertItemTallyEqual(a.SoldRevenue, b.SoldRevenue, $"{ctx}: SoldRevenue");

            Assert.AreEqual(a.Revenue, b.Revenue, $"{ctx}: Revenue");
            Assert.AreEqual(a.BuyCost, b.BuyCost, $"{ctx}: BuyCost");
            Assert.AreEqual(a.Upkeep, b.Upkeep, $"{ctx}: Upkeep");
            Assert.AreEqual(a.Tax, b.Tax, $"{ctx}: Tax");
            Assert.AreEqual(a.NetProfit, b.NetProfit, $"{ctx}: NetProfit");
            Assert.AreEqual(a.CraftedQuantity, b.CraftedQuantity, $"{ctx}: CraftedQuantity");
            Assert.AreEqual(a.NewsPhraseId, b.NewsPhraseId, $"{ctx}: NewsPhraseId");

            // CombatOutcome — 7개 필드 전부.
            Assert.AreEqual(a.Combat.Succeeded, b.Combat.Succeeded, $"{ctx}: Combat.Succeeded");
            Assert.AreEqual(a.Combat.Casualties, b.Combat.Casualties, $"{ctx}: Combat.Casualties");
            AssertItemTallyEqual(a.Combat.ResourceInflow, b.Combat.ResourceInflow, $"{ctx}: Combat.ResourceInflow");
            Assert.AreEqual(a.Combat.RaidTriggered, b.Combat.RaidTriggered, $"{ctx}: Combat.RaidTriggered");
            Assert.AreEqual(a.Combat.PartyPower, b.Combat.PartyPower, $"{ctx}: Combat.PartyPower");
            Assert.AreEqual(a.Combat.DungeonRisk, b.Combat.DungeonRisk, $"{ctx}: Combat.DungeonRisk");
            Assert.AreEqual(a.Combat.SuccessChancePercent, b.Combat.SuccessChancePercent, $"{ctx}: Combat.SuccessChancePercent");

            // RaidLoss — 4개 필드 전부.
            AssertItemTallyEqual(a.Raid.Looted, b.Raid.Looted, $"{ctx}: Raid.Looted");
            AssertItemTallyEqual(a.Raid.Discarded, b.Raid.Discarded, $"{ctx}: Raid.Discarded");
            Assert.AreEqual(a.Raid.StorageCapacityLost, b.Raid.StorageCapacityLost, $"{ctx}: Raid.StorageCapacityLost");
            Assert.AreEqual(a.Raid.StallCapacityLost, b.Raid.StallCapacityLost, $"{ctx}: Raid.StallCapacityLost");

            AssertItemTallyEqual(a.StallRemaining, b.StallRemaining, $"{ctx}: StallRemaining");

            // TomorrowQuote — 품목별 가격·등락·물량 전부.
            Assert.AreEqual(a.TomorrowQuote.Day, b.TomorrowQuote.Day, $"{ctx}: TomorrowQuote.Day");
            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.AreEqual(a.TomorrowQuote[id].Price, b.TomorrowQuote[id].Price, $"{ctx}: TomorrowQuote[{id}].Price");
                Assert.AreEqual(a.TomorrowQuote[id].Delta, b.TomorrowQuote[id].Delta, $"{ctx}: TomorrowQuote[{id}].Delta");
                Assert.AreEqual(a.TomorrowQuote[id].MarketStock, b.TomorrowQuote[id].MarketStock, $"{ctx}: TomorrowQuote[{id}].MarketStock");
            }
        }

        static void AssertItemTallyEqual(ItemTally a, ItemTally b, string context)
        {
            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.AreEqual(a[id], b[id], $"{context}[{id}]");
            }
        }

        #endregion

        #region 공급 충격 (Stage 7 3단계)

        // 이 region의 이벤트는 전부 IronOre에 거는 공급(Supply) 충격이다. chance를 10000으로 두면
        // roll(0~9999)이 항상 chance보다 작아 매일 반드시 발동한다(EventSchedulerTests의 ⚠️ 주석과
        // 같은 이유) — 그래서 실제 System.Random을 그대로 써도 발동 여부가 흔들리지 않는다.
        // maxConcurrentEvents=1, durationTurns=3으로 둔 것은 이 테스트들이 하루만 진행하므로
        // 상한/만료 어느 쪽도 걸리지 않게 하기 위해서다.
        //
        // seed=999·adventurerInitialPopulation=24는 임의로 고른 값이 아니다 — 이 조합이 아니면
        // 기본 BaseStock(IronOre=80)·MarketSupplySensitivityPercent(80)·PriceSwingPercent(20) 밑에서
        // 이벤트 없이도 이미 가격이 ±20% 밴드 상한(54)에 clamp돼 있어(그날 채취량이 워낙 적어 pressure가
        // 크다), 이벤트가 물량을 더 줄여도 상한에서 상한으로 움직이는 꼴이라 "이벤트가 가격을 올렸다"는
        // 차이가 밴드에 묻혀 사라진다. adventurerInitialPopulation을 24로 올려 채취량(IronOre 유입량)을
        // 73까지 끌어올리면 이벤트 없는 날의 가격이 48(밴드 안쪽)로 내려와, 이벤트가 물량을 절반으로
        // 줄였을 때(73→36) 가격이 48보다 뚜렷하게 높은 54로 갈리는 걸 볼 수 있다.
        static readonly EventDefinitionData[] IronOreSupplyShock =
            { new EventDefinitionData(0, ShockVariable.Supply, ItemId.IronOre, -50, 3, null) };

        [Test]
        public void AdvanceDay_SupplyShock_LowersTomorrowsMarketStock()
        {
            var noEvent = RunOneDayWithEvents(seed: 999, eventDefinitions: null);
            var withEvent = RunOneDayWithEvents(seed: 999, eventDefinitions: IronOreSupplyShock);

            Assert.Less(withEvent.TomorrowQuote[ItemId.IronOre].MarketStock,
                noEvent.TomorrowQuote[ItemId.IronOre].MarketStock,
                "공급 충격이 걸린 재료는 다음날 시장 물량이 이벤트가 없을 때보다 줄어야 한다.");
        }

        [Test]
        public void AdvanceDay_SupplyShock_RaisesTomorrowsPrice()
        {
            var noEvent = RunOneDayWithEvents(seed: 999, eventDefinitions: null);
            var withEvent = RunOneDayWithEvents(seed: 999, eventDefinitions: IronOreSupplyShock);

            // 위 IronOreSupplyShock 주석대로, adventurerInitialPopulation=24로 물량을 밴드 안쪽
            // (48)까지 낮춰 뒀기 때문에 이벤트 유무의 차이가 ±20% 밴드에 가려지지 않는다.
            Assert.Greater(withEvent.TomorrowQuote[ItemId.IronOre].Price,
                noEvent.TomorrowQuote[ItemId.IronOre].Price,
                "물량이 얇아지면 (baseStock - marketStock) × sensitivity / baseStock 압력이 커져 가격이 더 올라야 한다.");
        }

        [Test]
        public void AdvanceDay_SupplyShock_LeavesProductStockUntouched()
        {
            var withEvent = RunOneDayWithEvents(seed: 999, eventDefinitions: IronOreSupplyShock);

            foreach (var product in ItemIds.Products)
                Assert.AreEqual(0, withEvent.TomorrowQuote[product].MarketStock,
                    $"{product}: 완제품은 공급 충격과 무관하게 시장 물량이 항상 0이어야 한다.");
        }

        [Test]
        public void AdvanceDay_NoEventDefinitions_ProducesIdenticalSequenceToNoScheduler()
        {
            // null과 빈 배열 둘 다 "authoring된 이벤트가 없다"는 같은 뜻이어야 한다 — Task A에서 고친
            // "definitions가 비어 있으면 rng를 전혀 소비하지 않는다" 규칙이 지켜지는지를 보는
            // 회귀 방지 테스트다. 두 실행이 조금이라도 다른 rng 소비를 하면 200일 뒤에는 반드시
            // 어긋난 값이 나온다.
            var results1 = RunDaysWithEvents(seed: 777, days: 200, eventDefinitions: null);
            var results2 = RunDaysWithEvents(seed: 777, days: 200, eventDefinitions: Array.Empty<EventDefinitionData>());

            for (int i = 0; i < results1.Length; i++)
                AssertDayResultEqual(results1[i], results2[i], i);
        }

        static DayResult RunOneDayWithEvents(int seed, EventDefinitionData[] eventDefinitions)
            => RunDaysWithEvents(seed, days: 1, eventDefinitions)[0];

        static DayResult[] RunDaysWithEvents(int seed, int days, EventDefinitionData[] eventDefinitions)
        {
            var p = DomainTestFactory.Params(adventurerInitialPopulation: 24, eventDailyChancePerMyriad: 10000, maxConcurrentEvents: 1);
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, stallCapacity: 100, workshopCapacity: 50);
            var sim = new EconomySimulation(p, shop, new Random(seed), null, eventDefinitions);
            sim.Initialize();
            var order = DomainTestFactory.Order(shop);

            var results = new DayResult[days];
            for (int i = 0; i < days; i++)
            {
                AutoOrder(shop, order, sim.CurrentQuote);
                results[i] = sim.AdvanceDay(order);
            }
            return results;
        }

        #endregion

        #region 자동 주문 봇

        /// <summary>
        /// 매일 유효한 주문을 자동으로 만든다. ShopState.MaxDisplayable/MaxBuyable/MaxCraftable을
        /// 최대치로 채워, 매대·창고·지갑·공방 네 상한을 매일 다르게 건드리는 공격적인 봇이다.
        /// </summary>
        static void AutoOrder(ShopState shop, PlayerOrder order, DailyQuote quote)
        {
            foreach (var product in ItemIds.Products)
            {
                int max = shop.MaxDisplayable(product, order);
                order.SetDisplay(product, max);
            }
            foreach (var material in ItemIds.Materials)
            {
                int max = shop.MaxBuyable(material, order, quote);
                order.SetBuy(material, max);
            }
            // 가공 지시가 없으면 완제품이 영영 생기지 않아 루프가 판매 경로를 못 밟는다.
            foreach (var material in ItemIds.Materials)
                order.SetCraft(material, shop.MaxCraftable(material, order));
        }

        #endregion

        #region 가공 지시

        [Test]
        public void AdvanceDay_NoCraftOrder_CraftsNothing()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);
            var sim = new EconomySimulation(DomainTestFactory.Params(), shop, new Random(1));
            sim.Initialize();
            var order = DomainTestFactory.Order(shop); // SetCraft를 부르지 않는다

            var result = sim.AdvanceDay(order);

            Assert.AreEqual(0, result.CraftedQuantity, "가공 지시가 없으면 가공된 개수는 0이어야 한다.");
            Assert.AreEqual(0, shop.StockOf(ItemId.IronSword), "가공 지시가 없으면 철검이 생기면 안 된다.");
            Assert.AreEqual(10, shop.StockOf(ItemId.IronOre), "가공하지 않은 철광석은 창고에 그대로 있어야 한다.");
        }

        [Test]
        public void AdvanceDay_CraftOrder_CraftsExactlyOrderedAmount()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, workshopCapacity: 50);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);
            var sim = new EconomySimulation(DomainTestFactory.Params(), shop, new Random(1));
            sim.Initialize();
            var order = DomainTestFactory.Order(shop);
            order.SetCraft(ItemId.IronOre, 4);

            var result = sim.AdvanceDay(order);

            Assert.AreEqual(4, result.CraftedQuantity, "지시한 만큼 가공돼야 한다.");
            Assert.AreEqual(4, shop.StockOf(ItemId.IronSword), "가공된 철검이 창고에 들어와야 한다.");
            Assert.AreEqual(6, shop.StockOf(ItemId.IronOre), "가공에 쓰인 철광석만큼 재고가 줄어야 한다.");
        }

        [Test]
        public void AdvanceDay_CraftOrder_IsClearedNextDay()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, workshopCapacity: 50);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);
            var sim = new EconomySimulation(DomainTestFactory.Params(), shop, new Random(1));
            sim.Initialize();
            var order = DomainTestFactory.Order(shop);
            order.SetCraft(ItemId.IronOre, 4);

            sim.AdvanceDay(order);

            foreach (var material in ItemIds.Materials)
                Assert.AreEqual(0, order.CraftOf(material), $"{material}의 가공 지시가 다음 날로 남으면 안 된다.");
        }

        [Test]
        public void Preview_CraftOverWorkshopCapacity_IsWorkshopOver()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, workshopCapacity: 5);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 10);
            var quote = DomainTestFactory.Quote();
            var order = DomainTestFactory.Order(shop);
            order.SetCraft(ItemId.IronOre, 10); // 공방 처리량(5)을 넘는다

            var preview = shop.Preview(order, quote);

            Assert.IsTrue(preview.IsWorkshopOver, "공방 처리량을 넘는 가공 지시는 WorkshopOver여야 한다.");
            Assert.IsFalse(preview.IsValid, "WorkshopOver가 서면 주문 전체가 유효하지 않아야 한다.");
        }

        [Test]
        public void Preview_CraftMoreThanStock_IsCraftShort()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, workshopCapacity: 50);
            DomainTestFactory.GiveStock(shop, ItemId.IronOre, 3);
            var quote = DomainTestFactory.Quote();
            var order = DomainTestFactory.Order(shop);
            order.SetCraft(ItemId.IronOre, 10); // 재고(3)+매입(0)보다 많다

            var preview = shop.Preview(order, quote);

            Assert.IsTrue(preview.IsCraftShort, "재고보다 많은 가공 지시는 CraftShort여야 한다.");
        }

        [Test]
        public void MaxCraftable_CountsTodaysPurchase()
        {
            var shop = DomainTestFactory.Shop(gold: 1000, storageCapacity: 500, workshopCapacity: 5);
            var quote = DomainTestFactory.Quote(price: 1, marketStock: 1000);
            var order = DomainTestFactory.Order(shop); // 재고 0

            int n = 3;
            order.SetBuy(ItemId.IronOre, n);

            int expected = Math.Min(n, shop.WorkshopCapacity);
            Assert.AreEqual(expected, shop.MaxCraftable(ItemId.IronOre, order), "오늘 매입분까지 가공 사정권에 들어가야 한다.");
        }

        #endregion
    }
}
