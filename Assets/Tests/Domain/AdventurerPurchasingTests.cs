using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class AdventurerPurchasingTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        // 결핍이 큰 상황(CP_total 100 / CP_opt 12000)이라 티어 2·3이 열려 있다. MarketScale · deficit ≈ 9917.
        const long HighDanger = 10000;
        const double LowCp = 100;

        static DailyQuote Prices(int rations = 8, int sword = 60, int armor = 90, int potion = 15)
            => QuoteBuilder.Default()
                .Price(ItemId.Rations, rations).Price(ItemId.IronSword, sword)
                .Price(ItemId.LeatherArmor, armor).Price(ItemId.Potion, potion).Build();

        // 플레이어 매대와 경쟁 진열대에 재고를 깐다.
        static PlayerShop ShopWith(params (ItemId id, int qty)[] counter)
        {
            var shop = DomainTestFactory.Shop(gold: 0, counterCapacity: 100000, warehouseCapacity: 1000000);
            foreach (var (id, qty) in counter)
            {
                shop.AddToWarehouse(id, qty);
                shop.SetCounter(id, qty);
            }
            return shop;
        }

        static CompetitorShop CompetitorWith(params (ItemId id, int qty)[] shelf)
        {
            var competitor = DomainTestFactory.Competitor(cash: 0);
            foreach (var (id, qty) in shelf) competitor.AddToShelf(id, qty);
            return competitor;
        }

        static PurchaseResult Run(AdventurerMarket market, DailyQuote quote, PlayerShop player, CompetitorShop competitor,
            long danger = HighDanger, double cp = LowCp, EventScheduler events = null, ResearchState research = null,
            SimulationParameters p = null)
            => AdventurerPurchasing.Run(market, quote, player, competitor, research ?? new ResearchState(), danger, cp, events, p ?? P);

        static long TotalGold(AdventurerMarket m, PlayerShop s, CompetitorShop c) => m.Cash + s.Gold + c.Cash;

        #region 티어 순서

        [Test]
        public void TightBudget_RationsAreBoughtFirst_AndNothingElse()
        {
            // 예산 = 1500 · 0.4 = 600. 식량 100개(800원)도 다 못 산다 → 75개에 전액.
            var market = DomainTestFactory.Market(population: 100, cash: 1500, weapons: 0, armors: 0);
            var player = ShopWith((ItemId.Rations, 100), (ItemId.IronSword, 100), (ItemId.LeatherArmor, 100), (ItemId.Potion, 100));

            var result = Run(market, Prices(), player, CompetitorWith());

            Assert.AreEqual(75, result.PlayerSold[ItemId.Rations]);
            Assert.AreEqual(0, result.PlayerSold[ItemId.IronSword]);
            Assert.AreEqual(0, result.PlayerSold[ItemId.LeatherArmor]);
            Assert.AreEqual(0, result.PlayerSold[ItemId.Potion]);
            Assert.AreEqual(600, result.AdventurerSpent);
            Assert.AreEqual(75, market.RationsToday);
        }

        [Test]
        public void RationsAreNotBoundedByDeficit_ButEquipmentAndPotionsAre()
        {
            // 결핍 0(전투력이 권장치를 넘김) → V_demand 0 → 식량만 산다(Q5).
            var market = DomainTestFactory.Market(population: 100, cash: 20000, weapons: 0, armors: 0);
            var player = ShopWith((ItemId.Rations, 100), (ItemId.IronSword, 100), (ItemId.LeatherArmor, 100), (ItemId.Potion, 100));

            var result = Run(market, Prices(), player, CompetitorWith(), danger: 1000, cp: 5000);

            Assert.AreEqual(100, result.PlayerSold[ItemId.Rations]);
            Assert.AreEqual(0, result.PlayerSold[ItemId.IronSword] + result.PlayerSold[ItemId.LeatherArmor] + result.PlayerSold[ItemId.Potion]);
        }

        [Test]
        public void Equipment_IsBoughtByPreference_ArmorBeforeSword_WhenBelowOptimum()
        {
            // 예산 8000 − 식량 800 = 7200. 선호(β 1.5): 갑옷 15^1.5/90 = 0.645 > 검 10^1.5/60 = 0.527 → 갑옷 먼저.
            var market = DomainTestFactory.Market(population: 100, cash: 20000, weapons: 60, armors: 40);
            var player = ShopWith((ItemId.Rations, 100), (ItemId.IronSword, 100), (ItemId.LeatherArmor, 100));

            var result = Run(market, Prices(), player, CompetitorWith());

            Assert.AreEqual(60, result.PlayerSold[ItemId.LeatherArmor], "빈 슬롯 60 · 90원 = 5400");
            Assert.AreEqual(30, result.PlayerSold[ItemId.IronSword], "남은 1800원 → 30개(빈 슬롯은 40)");
            Assert.AreEqual(100, market.EquippedArmors);
            Assert.AreEqual(90, market.EquippedWeapons);
        }

        [Test]
        public void EquipmentPreference_DependsOnBetaAndPrice()
        {
            double swordLow = AdventurerPurchasing.EquipmentPreference(10, 60, true, P);
            double armorLow = AdventurerPurchasing.EquipmentPreference(15, 90, true, P);
            double swordHigh = AdventurerPurchasing.EquipmentPreference(10, 60, false, P);
            double armorHigh = AdventurerPurchasing.EquipmentPreference(15, 90, false, P);

            Assert.Greater(armorLow, swordLow, "성능 중시(β 1.5)에서는 갑옷");
            Assert.Greater(swordHigh, armorHigh, "가격 중시(β 0.5)에서는 검");
        }

        [Test]
        public void Tiers2And3_ShareTheDemandCap()
        {
            // CP_total 1900 / CP_opt 1920 → deficit 0.0104 → 상한 104골드. 갑옷(90)은 한 개, 이후엔 검(60)도 못 산다.
            var market = DomainTestFactory.Market(population: 100, cash: 20000, weapons: 60, armors: 40);
            var player = ShopWith((ItemId.IronSword, 100), (ItemId.LeatherArmor, 100), (ItemId.Potion, 100));

            // MarketScale의 기본값은 Step 4에서 사실상 무제한(1e9)이 됐다 — 상한이 걸리는 기획서 값(10000)을 명시적으로 고정한다.
            var spec = new SimulationParameters { MarketScale = 10000 };
            var result = Run(market, Prices(), player, CompetitorWith(), danger: 1600, cp: 1900, p: spec);

            Assert.AreEqual(1, result.PlayerSold[ItemId.LeatherArmor]);
            Assert.AreEqual(0, result.PlayerSold[ItemId.IronSword], "남은 상한 14골드");
            Assert.AreEqual(0, result.PlayerSold[ItemId.Potion], "포션(15)도 상한 14를 못 넘긴다");
        }

        [Test]
        public void Potions_TakeWhatTheRemainingBudgetAllows()
        {
            // 장비를 다 갖춘 모험가 → 식량 800 뒤에 남은 7200으로 포션(15원) 최대 480개, 재고 200개가 한도.
            var market = DomainTestFactory.Market(population: 100, cash: 20000, weapons: 100, armors: 100);
            var player = ShopWith((ItemId.Rations, 100), (ItemId.Potion, 200));

            var result = Run(market, Prices(), player, CompetitorWith());

            Assert.AreEqual(200, result.PlayerSold[ItemId.Potion]);
            Assert.AreEqual(200, market.PotionsToday);
            Assert.AreEqual(800 + 3000, result.AdventurerSpent);
        }

        #endregion

        #region 필요량 · 유보가격

        [Test]
        public void Equipment_IsCappedByEmptySlots()
        {
            var market = DomainTestFactory.Market(population: 100, cash: 200000, weapons: 98, armors: 99);
            var player = ShopWith((ItemId.IronSword, 100), (ItemId.LeatherArmor, 100));

            var result = Run(market, Prices(), player, CompetitorWith());

            Assert.AreEqual(2, result.PlayerSold[ItemId.IronSword]);
            Assert.AreEqual(1, result.PlayerSold[ItemId.LeatherArmor]);
            Assert.AreEqual(100, market.EquippedWeapons);
            Assert.AreEqual(100, market.EquippedArmors);
        }

        [Test]
        public void DemandShock_CannotPushEquipmentPastEmptySlots()
        {
            var events = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000, maxConcurrentEvents: 2),
                new[] { new EventDefinitionData(0, ShockVariable.Demand, ItemId.IronSword, 100, 3, null) });
            events.Advance(FixedRandom.AlwaysRoll(0));
            var market = DomainTestFactory.Market(population: 100, cash: 200000, weapons: 90, armors: 100);
            var player = ShopWith((ItemId.IronSword, 100));

            var result = Run(market, Prices(), player, CompetitorWith(), events: events);

            Assert.AreEqual(10, result.PlayerSold[ItemId.IronSword], "want 10 · 200% = 20이지만 빈 슬롯은 10");
        }

        [Test]
        public void ReservationPrice_SkipsOverpricedProducts()
        {
            // 검 유보가격 = 60 · (1 + 0.5 · 20000 / (100 · 43.25)) ≈ 198. 500원짜리 검은 건너뛰고 갑옷은 산다.
            var market = DomainTestFactory.Market(population: 100, cash: 20000, weapons: 60, armors: 40);
            var player = ShopWith((ItemId.IronSword, 100), (ItemId.LeatherArmor, 100));

            var result = Run(market, Prices(sword: 500), player, CompetitorWith());

            Assert.AreEqual(0, result.PlayerSold[ItemId.IronSword]);
            Assert.Greater(result.PlayerSold[ItemId.LeatherArmor], 0);
        }

        [Test]
        public void ReservationPrice_GrowsWithCash_AndFollowsTheFormula()
        {
            double poor = AdventurerPurchasing.ReservationPrice(60, 1000, 100, P);
            double rich = AdventurerPurchasing.ReservationPrice(60, 100000, 100, P);

            Assert.Less(poor, rich);
            Assert.AreEqual(60 * (1 + 0.5 * 20000 / (100 * 43.25)), AdventurerPurchasing.ReservationPrice(60, 20000, 100, P), 1e-9);
        }

        [Test]
        public void ProductWithNoStock_IsSimplySkipped()
        {
            var market = DomainTestFactory.Market(population: 100, cash: 20000, weapons: 60, armors: 40);

            var result = Run(market, Prices(), ShopWith(), CompetitorWith());

            Assert.IsTrue(result.PlayerSold.IsEmpty);
            Assert.IsTrue(result.CompetitorSold.IsEmpty);
            Assert.AreEqual(0, result.AdventurerSpent);
            Assert.AreEqual(20000, market.Cash);
        }

        #endregion

        #region 두 상점 사이 배분

        [Test]
        public void Split_IsProportionalToWhatEachShopOffers()
        {
            // 빈 검 슬롯 20 → 20개를 산다. 제공량 플레이어 30 : 경쟁 10 → 15 : 5.
            var market = DomainTestFactory.Market(population: 100, cash: 200000, weapons: 80, armors: 100);
            var player = ShopWith((ItemId.IronSword, 30));
            var competitor = CompetitorWith((ItemId.IronSword, 10));

            var result = Run(market, Prices(), player, competitor);

            Assert.AreEqual(15, result.PlayerSold[ItemId.IronSword]);
            Assert.AreEqual(5, result.CompetitorSold[ItemId.IronSword]);
            Assert.AreEqual(15, player.CounterOf(ItemId.IronSword));
            Assert.AreEqual(5, competitor.ShelfOf(ItemId.IronSword));
            Assert.AreEqual(15 * 60, result.PlayerRevenue);
            Assert.AreEqual(5 * 60, result.CompetitorRevenue);
        }

        [Test]
        public void Split_WhenOnlyOneShopHasStock_ItAllComesFromThere()
        {
            var market = DomainTestFactory.Market(population: 100, cash: 200000, weapons: 80, armors: 100);
            var competitor = CompetitorWith((ItemId.IronSword, 8));

            var result = Run(market, Prices(), ShopWith(), competitor);

            Assert.AreEqual(0, result.PlayerSold[ItemId.IronSword]);
            Assert.AreEqual(8, result.CompetitorSold[ItemId.IronSword]);
        }

        [Test]
        public void Allocate_AlwaysFillsTheQuantityWithinEachShopsOffer()
        {
            for (int po = 0; po <= 12; po++)
            {
                for (int co = 0; co <= 12; co++)
                {
                    for (int qty = 0; qty <= po + co; qty++)
                    {
                        AdventurerPurchasing.Allocate(qty, po, co, out int fromPlayer, out int fromCompetitor);

                        string ctx = $"po {po} co {co} qty {qty}";
                        Assert.AreEqual(qty, fromPlayer + fromCompetitor, ctx);
                        Assert.IsTrue(fromPlayer >= 0 && fromPlayer <= po, ctx);
                        Assert.IsTrue(fromCompetitor >= 0 && fromCompetitor <= co, ctx);
                    }
                }
            }
        }

        [Test]
        public void Allocate_TopsUpFromWhicheverStillHasStock_PlayerFirst()
        {
            // 호출자 계약(qty ≤ 합계)을 벗어난 입력에서도 남는 쪽에서 채운다(안전망).
            AdventurerPurchasing.Allocate(9, 5, 3, out int fromPlayer, out int fromCompetitor);

            Assert.AreEqual(5, fromPlayer);
            Assert.AreEqual(3, fromCompetitor);
        }

        #endregion

        #region 골드 보존

        [Test]
        public void GoldIsConserved_BetweenAdventurersAndBothShops()
        {
            var market = DomainTestFactory.Market(population: 100, cash: 20000, weapons: 60, armors: 40);
            var player = ShopWith((ItemId.Rations, 40), (ItemId.IronSword, 20), (ItemId.LeatherArmor, 20), (ItemId.Potion, 50));
            var competitor = CompetitorWith((ItemId.Rations, 70), (ItemId.IronSword, 10), (ItemId.LeatherArmor, 30), (ItemId.Potion, 25));
            long before = TotalGold(market, player, competitor);

            var result = Run(market, Prices(), player, competitor);

            Assert.AreEqual(before, TotalGold(market, player, competitor));
            Assert.AreEqual(result.PlayerRevenue + result.CompetitorRevenue, result.AdventurerSpent);
            Assert.AreEqual(20000 - result.AdventurerSpent, market.Cash);
            Assert.AreEqual(result.PlayerRevenue, player.Gold);
            Assert.AreEqual(result.CompetitorRevenue, competitor.Cash);
            Assert.Greater(result.AdventurerSpent, 0);
        }

        [Test]
        public void SoldTallies_MatchTheStockRemoved()
        {
            var market = DomainTestFactory.Market(population: 100, cash: 20000, weapons: 60, armors: 40);
            var player = ShopWith((ItemId.Rations, 40), (ItemId.LeatherArmor, 20));
            var competitor = CompetitorWith((ItemId.Rations, 70), (ItemId.LeatherArmor, 30));

            var result = Run(market, Prices(), player, competitor);

            Assert.AreEqual(40 - player.CounterOf(ItemId.Rations), result.PlayerSold[ItemId.Rations]);
            Assert.AreEqual(70 - competitor.ShelfOf(ItemId.Rations), result.CompetitorSold[ItemId.Rations]);
            Assert.AreEqual(result.PlayerSold[ItemId.Rations] + result.CompetitorSold[ItemId.Rations], market.RationsToday);
        }

        #endregion
    }
}
