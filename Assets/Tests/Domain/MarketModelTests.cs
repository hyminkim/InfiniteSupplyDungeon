using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class MarketModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;
        static readonly MarketModel Model = new MarketModel(P);

        // 균형 상태의 기본 입력: 어제 수요 = 오늘 공급, 진열 재고 = 필요량, 결핍 없음.
        static MarketInputs Inputs(ItemTally demand = default, ItemTally supply = default, ItemTally shelved = default,
            ResearchState research = null, double cpTotal = 1920, long danger = 1600, ItemTally playerSupply = default)
            => new MarketInputs
            {
                MaterialDemandYesterday = demand,
                TotalSupplyToday = supply,
                PlayerSupplyToday = playerSupply,
                ShelvedProducts = shelved,
                Population = 100,
                EquippedWeapons = 60,
                EquippedArmors = 40,
                CpTotal = cpTotal,
                Danger = danger,
                Research = research ?? new ResearchState(),
            };

        static DailyQuote Day1() => Model.Initial(1, ItemTally.Empty, new ResearchState());

        #region 1일차

        [Test]
        public void Initial_UsesBasePricesAndValues_WithZeroDelta()
        {
            var quote = Model.Initial(1, DomainTestFactory.Tally((ItemId.IronOre, 30)), new ResearchState());

            Assert.AreEqual(10, quote[ItemId.IronOre].Price);
            Assert.AreEqual(12, quote[ItemId.Leather].Price);
            Assert.AreEqual(8, quote[ItemId.Herb].Price);
            Assert.AreEqual(5, quote[ItemId.Foodstuff].Price);
            Assert.AreEqual(60, quote[ItemId.IronSword].Price);
            Assert.AreEqual(90, quote[ItemId.LeatherArmor].Price);
            Assert.AreEqual(15, quote[ItemId.Potion].Price);
            Assert.AreEqual(8, quote[ItemId.Rations].Price);
            foreach (var id in ItemIds.Materials) Assert.AreEqual(0, quote[id].Delta);
            Assert.AreEqual(30, quote[ItemId.IronOre].MarketStock, "플레이어 몫 공급이 MarketStock");
            Assert.AreEqual(0, quote[ItemId.IronSword].MarketStock);
        }

        [Test]
        public void Initial_ProductValueIncludesResearch()
        {
            var research = new ResearchState();
            research.Advance(ItemId.IronSword);
            research.Advance(ItemId.IronSword); // ×1.5

            Assert.AreEqual(90, Model.Initial(1, ItemTally.Empty, research)[ItemId.IronSword].Price);
        }

        #endregion

        #region 재료: 희소 / 과잉

        [Test]
        public void MaterialTarget_Scarcity_RaisesAndGlutLowers()
        {
            Assert.AreEqual(20.0, Model.MaterialTarget(10, 4, 1), 1e-9, "수요 4배 → √4 = 2배");
            Assert.AreEqual(10.0, Model.MaterialTarget(10, 1, 1), 1e-9, "균형");
            Assert.AreEqual(5.0, Model.MaterialTarget(10, 1, 4), 1e-9, "공급 4배 → 절반");
        }

        [Test]
        public void MaterialTarget_IsClampedToFloorAndCeiling_AndSurvivesZeroSupply()
        {
            Assert.AreEqual(20.0, Model.MaterialTarget(10, 1000, 1), 1e-9);
            Assert.AreEqual(5.0, Model.MaterialTarget(10, 0, 1000), 1e-9);
            Assert.AreEqual(20.0, Model.MaterialTarget(10, 50, 0), 1e-9, "공급 0은 max(1, ·)로 받는다");
        }

        [Test]
        public void Next_ScarceMaterial_PriceRisesTowardCeiling_WithPositiveDelta()
        {
            var inputs = Inputs(demand: DomainTestFactory.Tally((ItemId.IronOre, 100)), supply: DomainTestFactory.Tally((ItemId.IronOre, 10)));

            var quote = Model.Next(2, Day1(), inputs);

            Assert.AreEqual(15, quote[ItemId.IronOre].Price, "10 + 0.5 · (20 − 10)");
            Assert.AreEqual(5, quote[ItemId.IronOre].Delta);
        }

        [Test]
        public void Next_GluttedMaterial_PriceFalls_WithNegativeDelta()
        {
            var inputs = Inputs(supply: DomainTestFactory.Tally((ItemId.IronOre, 100)));

            var quote = Model.Next(2, Day1(), inputs);

            Assert.AreEqual(7, quote[ItemId.IronOre].Price, "10 + round(0.5 · (5 − 10)) = 10 − 3 (.5는 목표 쪽으로)");
            Assert.AreEqual(-3, quote[ItemId.IronOre].Delta);
        }

        [Test]
        public void Next_MaterialMarketStock_IsThePlayersShare()
        {
            var inputs = Inputs(playerSupply: DomainTestFactory.Tally((ItemId.Herb, 17)));

            Assert.AreEqual(17, Model.Next(2, Day1(), inputs)[ItemId.Herb].MarketStock);
        }

        #endregion

        #region 완충 · 클램프

        [Test]
        public void SmoothedPrice_MovesHalfWayByDefault_AndFullyOrNotAtAllAtTheExtremes()
        {
            Assert.AreEqual(15, Model.SmoothedPrice(10, 20.0, 10));

            var instant = new MarketModel(new SimulationParameters { PriceSmoothing = 1.0 });
            var frozen = new MarketModel(new SimulationParameters { PriceSmoothing = 0.0 });
            Assert.AreEqual(20, instant.SmoothedPrice(10, 20.0, 10));
            Assert.AreEqual(10, frozen.SmoothedPrice(10, 20.0, 10));
        }

        [Test]
        public void SmoothedPrice_IsClampedToBaseTimesFloorAndCeiling()
        {
            Assert.AreEqual(20, Model.SmoothedPrice(20, 1000.0, 10), "상한 = 10 · 2");
            Assert.AreEqual(5, Model.SmoothedPrice(5, -1000.0, 10), "하한 = 10 · 0.5");
            Assert.AreEqual(20, Model.SmoothedPrice(100, 100.0, 10), "이전 값이 범위 밖이어도 범위로 끌려온다");
        }

        [Test]
        public void SmoothedPrice_NeverBelowOne()
        {
            var cheap = new MarketModel(new SimulationParameters { PriceFloor = 0.01 });

            Assert.AreEqual(1, cheap.SmoothedPrice(1, 0.0, 1));
        }

        [Test]
        public void Next_RepeatedScarcity_ConvergesToCeilingAndStaysThere()
        {
            var inputs = Inputs(demand: DomainTestFactory.Tally((ItemId.IronOre, 1000)), supply: DomainTestFactory.Tally((ItemId.IronOre, 1)));
            var quote = Day1();

            for (int day = 2; day < 30; day++)
                quote = Model.Next(day, quote, inputs);

            Assert.AreEqual(20, quote[ItemId.IronOre].Price);
            Assert.AreEqual(0, quote[ItemId.IronOre].Delta);
        }

        [Test]
        public void Next_RepeatedGlut_ConvergesToFloor()
        {
            var inputs = Inputs(supply: DomainTestFactory.Tally((ItemId.IronOre, 1000)));
            var quote = Day1();

            for (int day = 2; day < 30; day++)
                quote = Model.Next(day, quote, inputs);

            Assert.AreEqual(5, quote[ItemId.IronOre].Price, "하한(10 · 0.5)까지 내려가 멈춘다");
        }

        #endregion

        #region 완제품

        [Test]
        public void ProductNeed_PerCategory()
        {
            var inputs = Inputs();

            Assert.AreEqual(60.0, Model.ProductNeed(ItemId.IronSword, inputs, 0.5), 1e-9, "(100 − 60) · 1.5");
            Assert.AreEqual(90.0, Model.ProductNeed(ItemId.LeatherArmor, inputs, 0.5), 1e-9, "(100 − 40) · 1.5");
            Assert.AreEqual(100.0, Model.ProductNeed(ItemId.Rations, inputs, 0.5), 1e-9, "식량은 결핍과 무관하게 N");
            Assert.AreEqual(150.0, Model.ProductNeed(ItemId.Potion, inputs, 0.5), 1e-9, "N · 1.5");
        }

        [Test]
        public void ProductTarget_NeedOverShelved_DrivesThePrice()
        {
            Assert.AreEqual(120.0, Model.ProductTarget(60, 400, 1), 1e-9, "수요 폭발 → 상한 ×2");
            Assert.AreEqual(60.0, Model.ProductTarget(60, 10, 10), 1e-9);
            Assert.AreEqual(30.0, Model.ProductTarget(60, 10, 1000), 1e-9, "재고 과잉 → 하한 ×0.5");
        }

        [Test]
        public void Next_UnstockedRations_PriceRises_StockedRations_PriceFalls()
        {
            var scarce = Model.Next(2, Day1(), Inputs(shelved: ItemTally.Empty));
            var glut = Model.Next(2, Day1(), Inputs(shelved: DomainTestFactory.Tally((ItemId.Rations, 1000))));

            Assert.AreEqual(12, scarce[ItemId.Rations].Price, "8 + 0.5 · (16 − 8)");
            Assert.AreEqual(6, glut[ItemId.Rations].Price, "8 + 0.5 · (4 − 8)");
            Assert.AreEqual(4, scarce[ItemId.Rations].Delta);
            Assert.AreEqual(-2, glut[ItemId.Rations].Delta);
        }

        [Test]
        public void Next_WeaponNeedGrowsWithDeficit()
        {
            var shelved = DomainTestFactory.Tally((ItemId.IronSword, 45));
            // 결핍 없음: need 40 / shelved 45 → √0.89 = 0.943 → target 56.6 → 60 + round(0.5 · −3.4) = 58
            var calm = Model.Next(2, Day1(), Inputs(shelved: shelved, cpTotal: 1920));
            // 결핍 0.5(CP_total 960 / CP_opt 1920): need 60 / 45 → √1.33 = 1.155 → target 69.3 → 60 + round(4.6) = 65
            var threatened = Model.Next(2, Day1(), Inputs(shelved: shelved, cpTotal: 960));

            Assert.Less(calm[ItemId.IronSword].Price, 60);
            Assert.Greater(threatened[ItemId.IronSword].Price, 60);
        }

        [Test]
        public void Next_ResearchRaisesTheProductPriceCeiling()
        {
            var research = new ResearchState();
            for (int i = 0; i < 4; i++) research.Advance(ItemId.Rations); // value 8 · 2 = 16 → 상한 32
            var inputs = Inputs(research: research, shelved: ItemTally.Empty);
            var quote = Day1(); // Initial은 연구 없는 8원

            for (int day = 2; day < 30; day++)
                quote = Model.Next(day, quote, inputs);

            Assert.AreEqual(32, quote[ItemId.Rations].Price);
        }

        [Test]
        public void Next_ProductMarketStockIsZero()
        {
            var quote = Model.Next(2, Day1(), Inputs());

            foreach (var id in ItemIds.Products) Assert.AreEqual(0, quote[id].MarketStock);
        }

        #endregion
    }
}
