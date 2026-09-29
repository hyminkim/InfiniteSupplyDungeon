using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    /// <summary>
    /// 밸런싱 손잡이(기획서에 없는 튜닝 파라미터) 테스트. 손잡이마다 두 가지를 본다: 기획서 값에서 기획서 동작 그대로인지(Step 4에서 기본값이 바뀐 손잡이는 기획서 값을 명시해 고정한다),
    /// 값을 바꾸면 의도한 만큼만 달라지는지.
    /// </summary>
    [TestFixture]
    public class BalancingKnobTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        // Step 4(2026-09-29)에서 채택한 기본값 네 개를 못 박는다. 바꾸려면 이 테스트와 Docs/밸런싱_1차.md · 도메인_모델.md §7을 함께 고친다.
        [Test]
        public void Step4Defaults_AreThePinnedProposal()
        {
            var d = SimulationParameters.Default;

            Assert.AreEqual(1_000_000_000.0, d.MarketScale, "기획서 값 10000");
            Assert.AreEqual(0.05, d.DangerReductionOnFail, "기획서 값 0");
            Assert.AreEqual(0.1, d.CompetitorShelfDecayRate, "기획서 값 0");
            foreach (var item in (ItemId[])Enum.GetValues(typeof(ItemId)))
                Assert.AreEqual(item == ItemId.Rations ? 100 : 0, d.CompetitorInitialShelf[(int)item], $"CompetitorInitialShelf[{item}]");
        }

        // 손잡이를 도입하기 전의 Allocate 그대로(기준 구현).
        static void OldAllocate(int qty, int playerOffer, int competitorOffer, out int fromPlayer, out int fromCompetitor)
        {
            long total = (long)playerOffer + competitorOffer;
            fromPlayer = total == 0 ? 0 : (int)Math.Min(playerOffer, (long)qty * playerOffer / total);
            fromCompetitor = Math.Min(competitorOffer, qty - fromPlayer);

            int shortfall = qty - fromPlayer - fromCompetitor;
            if (shortfall > 0)
            {
                int extra = Math.Min(shortfall, playerOffer - fromPlayer);
                fromPlayer += extra;
                shortfall -= extra;
            }
            if (shortfall > 0)
                fromCompetitor += Math.Min(shortfall, competitorOffer - fromCompetitor);
        }

        // NextDouble()이 항상 같은 값을 돌려준다.
        sealed class ConstantRandom : Random
        {
            readonly double value;
            public ConstantRandom(double value) { this.value = value; }
            public override double NextDouble() => value;
        }

        sealed class CountingRandom : Random
        {
            public int Draws { get; private set; }
            public CountingRandom(int seed) : base(seed) { }
            public override double NextDouble() { Draws++; return base.NextDouble(); }
        }

        static double[] Ones()
        {
            var weights = new double[ItemIds.Count];
            for (int i = 0; i < weights.Length; i++) weights[i] = 1.0;
            return weights;
        }

        #region SalesSplitOfferExponent

        [Test]
        public void SalesSplitOfferExponent_DefaultsToOne()
        {
            Assert.AreEqual(1.0, P.SalesSplitOfferExponent);
        }

        [Test]
        public void Allocate_ExponentOne_EqualsTheOldProportionalSplit_OnAGrid()
        {
            for (int po = 0; po <= 40; po++)
            {
                for (int co = 0; co <= 40; co++)
                {
                    for (int qty = 0; qty <= po + co; qty++)
                    {
                        OldAllocate(qty, po, co, out int oldPlayer, out int oldCompetitor);

                        AdventurerPurchasing.Allocate(qty, po, co, out int a, out int b);
                        AdventurerPurchasing.Allocate(qty, po, co, 1.0, out int c, out int d);

                        string ctx = $"po {po} co {co} qty {qty}";
                        Assert.AreEqual(oldPlayer, a, ctx);
                        Assert.AreEqual(oldCompetitor, b, ctx);
                        Assert.AreEqual(oldPlayer, c, ctx);
                        Assert.AreEqual(oldCompetitor, d, ctx);
                    }
                }
            }
        }

        [Test]
        public void Allocate_ExponentZero_SplitsEvenlyWhenBothHaveEnough()
        {
            AdventurerPurchasing.Allocate(10, 20, 100, 0.0, out int fromPlayer, out int fromCompetitor);

            Assert.AreEqual(5, fromPlayer, "재고가 5배 차이 나도 절반씩");
            Assert.AreEqual(5, fromCompetitor);
        }

        [Test]
        public void Allocate_ExponentZero_OddQuantityRoundsTowardTheCompetitor()
        {
            AdventurerPurchasing.Allocate(9, 20, 20, 0.0, out int fromPlayer, out int fromCompetitor);

            Assert.AreEqual(4, fromPlayer, "floor(9 · 1/2)");
            Assert.AreEqual(5, fromCompetitor);
        }

        [Test]
        public void Allocate_ExponentZero_ShopWithoutStockGetsNothing()
        {
            // 0^0 = 1로 세면 빈 매대가 몫을 가져간다 — 재고가 0이면 가중치도 0이어야 한다.
            AdventurerPurchasing.Allocate(3, 0, 5, 0.0, out int fromPlayer, out int fromCompetitor);
            Assert.AreEqual(0, fromPlayer);
            Assert.AreEqual(3, fromCompetitor);

            AdventurerPurchasing.Allocate(3, 5, 0, 0.0, out fromPlayer, out fromCompetitor);
            Assert.AreEqual(3, fromPlayer);
            Assert.AreEqual(0, fromCompetitor);

            AdventurerPurchasing.Allocate(0, 0, 0, 0.0, out fromPlayer, out fromCompetitor);
            Assert.AreEqual(0, fromPlayer);
            Assert.AreEqual(0, fromCompetitor);
        }

        [Test]
        public void Allocate_ExponentZero_CapsAtEachShopsOffer_AndTopsUpFromTheOther()
        {
            // 플레이어 재고가 절반보다 적으면 상한에 걸리고 나머지는 경쟁 상점이 채운다.
            AdventurerPurchasing.Allocate(10, 3, 20, 0.0, out int fromPlayer, out int fromCompetitor);
            Assert.AreEqual(3, fromPlayer);
            Assert.AreEqual(7, fromCompetitor);

            // 경쟁 상점 재고가 절반보다 적으면 모자란 몫을 플레이어가 채운다.
            AdventurerPurchasing.Allocate(10, 20, 2, 0.0, out fromPlayer, out fromCompetitor);
            Assert.AreEqual(8, fromPlayer);
            Assert.AreEqual(2, fromCompetitor);
        }

        [Test]
        public void Allocate_LargerExponent_FavoursTheBiggerShelf()
        {
            // 30 : 10 → k = 2에서 900 : 100. floor(20 · 0.9) = 18.
            AdventurerPurchasing.Allocate(20, 30, 10, 2.0, out int fromPlayer, out int fromCompetitor);

            Assert.AreEqual(18, fromPlayer);
            Assert.AreEqual(2, fromCompetitor);
        }

        [Test]
        public void Allocate_AnyExponent_FillsTheQuantityWithinEachShopsOffer()
        {
            foreach (double k in new[] { 0.0, 0.5, 1.0, 2.0, 3.0 })
            {
                for (int po = 0; po <= 12; po++)
                {
                    for (int co = 0; co <= 12; co++)
                    {
                        for (int qty = 0; qty <= po + co; qty++)
                        {
                            AdventurerPurchasing.Allocate(qty, po, co, k, out int fromPlayer, out int fromCompetitor);

                            string ctx = $"k {k} po {po} co {co} qty {qty}";
                            Assert.AreEqual(qty, fromPlayer + fromCompetitor, ctx);
                            Assert.IsTrue(fromPlayer >= 0 && fromPlayer <= po, ctx);
                            Assert.IsTrue(fromCompetitor >= 0 && fromCompetitor <= co, ctx);
                        }
                    }
                }
            }
        }

        [Test]
        public void Run_UsesTheExponentFromParameters()
        {
            // 인구 20 → 식량 20개가 필요하다. 진열 재고는 플레이어 10 : 경쟁 90.
            PurchaseResult Buy(double k)
            {
                var p = new SimulationParameters { SalesSplitOfferExponent = k };
                var market = DomainTestFactory.Market(population: 20, cash: 20000, weapons: 0, armors: 0);
                var player = DomainTestFactory.Shop(gold: 0, counterCapacity: 100000, warehouseCapacity: 1000000, p: p);
                player.AddToWarehouse(ItemId.Rations, 10);
                player.SetCounter(ItemId.Rations, 10);
                var competitor = DomainTestFactory.Competitor(cash: 0);
                competitor.AddToShelf(ItemId.Rations, 90);
                var quote = QuoteBuilder.Default().Price(ItemId.Rations, 8).Build();
                return AdventurerPurchasing.Run(market, quote, player, competitor, new ResearchState(), 10000, 100, null, p);
            }

            var proportional = Buy(1.0);
            Assert.AreEqual(2, proportional.PlayerSold[ItemId.Rations], "비례: floor(20 · 10/100)");
            Assert.AreEqual(18, proportional.CompetitorSold[ItemId.Rations]);

            var even = Buy(0.0);
            Assert.AreEqual(10, even.PlayerSold[ItemId.Rations], "균등: 20개를 10 : 10");
            Assert.AreEqual(10, even.CompetitorSold[ItemId.Rations]);
        }

        #endregion

        #region CompetitorShelfDecayRate

        [Test]
        public void CompetitorShelfDecayRate_AtSpecValueZero_ChangesNothing()
        {
            var shop = DomainTestFactory.Competitor();
            shop.AddToShelf(ItemId.IronSword, 37);

            // 기본값은 Step 4에서 0.1로 바뀌었다 — 기획서 값(0)을 명시적으로 고정한다.
            var p = new SimulationParameters { CompetitorShelfDecayRate = 0 };
            Assert.AreEqual(0, shop.DecayShelf(p.CompetitorShelfDecayRate));
            Assert.AreEqual(37, shop.ShelfOf(ItemId.IronSword));
        }

        [Test]
        public void DecayShelf_RemovesFloorOfShelfTimesRate_PerProduct_WithoutMovingGold()
        {
            var shop = DomainTestFactory.Competitor(cash: 500);
            shop.AddToShelf(ItemId.IronSword, 37);   // floor(3.7) = 3
            shop.AddToShelf(ItemId.Rations, 100);    // floor(10) = 10
            shop.AddToShelf(ItemId.Potion, 9);       // floor(0.9) = 0

            int removed = shop.DecayShelf(0.1);

            Assert.AreEqual(13, removed);
            Assert.AreEqual(34, shop.ShelfOf(ItemId.IronSword));
            Assert.AreEqual(90, shop.ShelfOf(ItemId.Rations));
            Assert.AreEqual(9, shop.ShelfOf(ItemId.Potion));
            Assert.AreEqual(500, shop.Cash);
        }

        [Test]
        public void DecayShelf_RateOne_ClearsTheShelf()
        {
            var shop = DomainTestFactory.Competitor();
            shop.AddToShelf(ItemId.LeatherArmor, 25);

            shop.DecayShelf(1.0);

            Assert.AreEqual(0, shop.ShelfOf(ItemId.LeatherArmor));
        }

        [Test]
        public void DecayShelf_NegativeRate_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DomainTestFactory.Competitor().DecayShelf(-0.1));
        }

        [Test]
        public void OpenBusiness_DecaysTheShelfAfterTheCompetitorCrafts()
        {
            var shelf = new int[ItemIds.Count];
            shelf[(int)ItemId.IronSword] = 100;
            var p = new SimulationParameters { CompetitorShelfDecayRate = 0.1, CompetitorInitialShelf = shelf };
            var sim = new EconomySimulation(p, new Random(1));
            sim.Initialize();

            var business = sim.OpenBusiness();

            // 구매(진열대에서 팔림) → 제작(진열대에 올라감) → 감모(floor 10%).
            int afterCraft = 100 - business.Purchase.CompetitorSold[ItemId.IronSword] + business.CompetitorCrafted[ItemId.IronSword];
            int expected = afterCraft - (int)Math.Floor(afterCraft * 0.1);
            Assert.AreEqual(expected, sim.Competitor.ShelfOf(ItemId.IronSword));
            Assert.Less(expected, afterCraft, "감모가 실제로 일어났다");
        }

        [Test]
        public void OpenBusiness_WithSpecRateZero_KeepsTheShelf()
        {
            // 감모율 기본값은 Step 4에서 0.1로, 시작 진열대는 식량 100으로 바뀌었다 — 이 검증은 진열대가 비어 시작한다고 가정하므로
            // 기획서 값(감모 0, 빈 진열대)을 명시적으로 고정한다.
            var spec = new SimulationParameters { CompetitorShelfDecayRate = 0, CompetitorInitialShelf = new int[ItemIds.Count] };
            var sim = new EconomySimulation(spec, new Random(1));
            sim.Initialize();

            var business = sim.OpenBusiness();

            foreach (var product in ItemIds.Products)
                Assert.AreEqual(business.CompetitorCrafted[product] - business.Purchase.CompetitorSold[product],
                    sim.Competitor.ShelfOf(product), product.ToString());
        }

        #endregion

        #region CompetitorInitialShelf

        [Test]
        public void CompetitorInitialShelf_AtSpecValueAllZero_StartsEmpty()
        {
            // 기본값은 Step 4에서 식량 100으로 바뀌었다 — 기획서 값(전부 0)을 명시적으로 고정한다.
            var shop = new CompetitorShop(new SimulationParameters { CompetitorInitialShelf = new int[ItemIds.Count] });

            foreach (var product in ItemIds.Products) Assert.AreEqual(0, shop.ShelfOf(product), product.ToString());
        }

        [Test]
        public void CompetitorInitialShelf_IsPlacedOnTheShelfAtConstruction_WithoutTouchingCash()
        {
            var shelf = new int[ItemIds.Count];
            shelf[(int)ItemId.Rations] = 100;
            shelf[(int)ItemId.Potion] = 7;
            var p = new SimulationParameters { CompetitorInitialShelf = shelf };
            p.Validate();

            var shop = new CompetitorShop(p);

            Assert.AreEqual(100, shop.ShelfOf(ItemId.Rations));
            Assert.AreEqual(7, shop.ShelfOf(ItemId.Potion));
            Assert.AreEqual(0, shop.ShelfOf(ItemId.IronSword));
            Assert.AreEqual(p.CompetitorInitialCash, shop.Cash);
        }

        [Test]
        public void CompetitorInitialShelf_ReachesTheSimulation()
        {
            var shelf = new int[ItemIds.Count];
            shelf[(int)ItemId.Rations] = 100;
            var sim = new EconomySimulation(new SimulationParameters { CompetitorInitialShelf = shelf }, new Random(1));

            Assert.AreEqual(100, sim.Competitor.ShelfOf(ItemId.Rations));
        }

        #endregion

        #region SupplyRatioBaseWeight

        [Test]
        public void SupplyRatioBaseWeight_DefaultsToOneForEveryItem()
        {
            Assert.AreEqual(ItemIds.Count, P.SupplyRatioBaseWeight.Length);
            foreach (double weight in P.SupplyRatioBaseWeight) Assert.AreEqual(1.0, weight);
        }

        [Test]
        public void ProduceSupply_DefaultWeights_AreIdenticalToTheOldFormula_ForManySeeds()
        {
            // 옛 공식: w_i = Floor + U, share = w_i / Σw (가중치 곱셈 없음). 기본 가중치 1.0은 결과가 같아야 한다.
            var materials = ItemIds.Materials;
            for (int seed = 0; seed < 200; seed++)
            {
                var rng = new Random(seed);
                var w = new double[materials.Length];
                double sum = 0;
                for (int i = 0; i < w.Length; i++) { w[i] = P.SupplyRatioFloor + rng.NextDouble(); sum += w[i]; }
                double value = 123457 * P.SupplyValueRate * 1.5;

                var supply = new DungeonState(123457).ProduceSupply(1.5, new Random(seed), null, P);

                for (int i = 0; i < w.Length; i++)
                {
                    long expected = (long)Math.Floor(value * (w[i] / sum) / P.BaseBuyPriceOf(materials[i]));
                    Assert.AreEqual(expected, supply[materials[i]], $"seed {seed} {materials[i]}");
                }
            }
        }

        [Test]
        public void ProduceSupply_BaseWeightScalesThatMaterialsShareOfValue()
        {
            // 난수 0.5 고정 → w = 1.0 · 4개. Foodstuff만 2배면 w = (1, 1, 1, 2), 합 5 → 식재료 몫 0.4.
            var weights = Ones();
            weights[(int)ItemId.Foodstuff] = 2.0;
            var p = new SimulationParameters { SupplyRatioBaseWeight = weights };

            var supply = new DungeonState(1600).ProduceSupply(1.0, new ConstantRandom(0.5), null, p);

            Assert.AreEqual(128, supply[ItemId.Foodstuff]); // 1600 · 0.4 / 5
            Assert.AreEqual(32, supply[ItemId.IronOre]);    // 1600 · 0.2 / 10
        }

        [Test]
        public void ProduceSupply_ZeroWeight_MeansNoSupplyOfThatMaterial_ButStillFourDraws()
        {
            var weights = Ones();
            weights[(int)ItemId.Herb] = 0.0;
            var p = new SimulationParameters { SupplyRatioBaseWeight = weights };
            var rng = new CountingRandom(1);

            var supply = new DungeonState(5000).ProduceSupply(1.0, rng, null, p);

            Assert.AreEqual(0, supply[ItemId.Herb]);
            Assert.AreEqual(4, rng.Draws);
        }

        #endregion

        #region 실패 손잡이 (DangerReductionOnFail, PopulationRateOnFail)

        [Test]
        public void FailKnobs_AtSpecValueZero_MakeFailChangeNothing()
        {
            // DangerReductionOnFail의 기본값은 Step 4에서 0.05로 바뀌었다 — 기획서 값(0)을 명시적으로 고정한다.
            var spec = new SimulationParameters { DangerReductionOnFail = 0, PopulationRateOnFail = 0 };

            var dungeon = new DungeonState(1000);
            dungeon.ApplyOutcome(OutcomeGrade.Fail, spec);
            Assert.AreEqual(1000, dungeon.Danger);

            var market = DomainTestFactory.Market(population: 100);
            Assert.AreEqual(0, market.Grow(OutcomeGrade.Fail, 100000, spec));
            Assert.AreEqual(100, market.Population);
        }

        [Test]
        public void DangerReductionOnFail_ReducesDangerOnFail()
        {
            var p = new SimulationParameters { DangerReductionOnFail = 0.05 };
            var dungeon = new DungeonState(1000);

            dungeon.ApplyOutcome(OutcomeGrade.Fail, p);

            Assert.AreEqual(950, dungeon.Danger);
            Assert.AreEqual(p.ReductionSuccess, p.DangerReductionOf(OutcomeGrade.Success));
        }

        [Test]
        public void PopulationRateOnFail_GrowsPopulationOnFail()
        {
            var p = new SimulationParameters { PopulationRateOnFail = 0.02 };
            var market = DomainTestFactory.Market(population: 100);

            int delta = market.Grow(OutcomeGrade.Fail, 100000, p); // nMax = 5000 → floor(0.02 · 100 · 0.98) = 1

            Assert.AreEqual(1, delta);
            Assert.AreEqual(101, market.Population);
        }

        #endregion

        #region Validate

        [Test]
        public void Validate_RejectsBadKnobValues()
        {
            Assert.DoesNotThrow(() => new SimulationParameters().Validate());

            Assert.Throws<ArgumentException>(() => new SimulationParameters { SalesSplitOfferExponent = -1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { SalesSplitOfferExponent = double.NaN }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { CompetitorShelfDecayRate = -0.1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { CompetitorShelfDecayRate = 1.5 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { CompetitorShelfDecayRate = double.NaN }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { DangerReductionOnFail = -0.1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { DangerReductionOnFail = 1.1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { PopulationRateOnFail = -0.1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { PopulationRateOnFail = double.NaN }.Validate());
        }

        [Test]
        public void Validate_RejectsBadShelfArrays()
        {
            Assert.Throws<ArgumentException>(() => new SimulationParameters { CompetitorInitialShelf = new int[3] }.Validate(), "길이");
            Assert.Throws<ArgumentNullException>(() => new SimulationParameters { CompetitorInitialShelf = null }.Validate());

            var negative = new int[ItemIds.Count];
            negative[(int)ItemId.Rations] = -1;
            Assert.Throws<ArgumentException>(() => new SimulationParameters { CompetitorInitialShelf = negative }.Validate(), "음수");

            var material = new int[ItemIds.Count];
            material[(int)ItemId.IronOre] = 5;
            Assert.Throws<ArgumentException>(() => new SimulationParameters { CompetitorInitialShelf = material }.Validate(), "재료 칸");
        }

        [Test]
        public void Validate_RejectsBadWeightArrays()
        {
            Assert.Throws<ArgumentException>(() => new SimulationParameters { SupplyRatioBaseWeight = new double[3] }.Validate(), "길이");
            Assert.Throws<ArgumentNullException>(() => new SimulationParameters { SupplyRatioBaseWeight = null }.Validate());

            var negative = Ones();
            negative[(int)ItemId.Leather] = -0.5;
            Assert.Throws<ArgumentException>(() => new SimulationParameters { SupplyRatioBaseWeight = negative }.Validate(), "음수");

            var nan = Ones();
            nan[(int)ItemId.Herb] = double.NaN;
            Assert.Throws<ArgumentException>(() => new SimulationParameters { SupplyRatioBaseWeight = nan }.Validate(), "NaN");

            Assert.Throws<ArgumentException>(() => new SimulationParameters { SupplyRatioBaseWeight = new double[ItemIds.Count] }.Validate(), "전부 0");
        }

        #endregion
    }
}
