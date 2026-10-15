using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.4 완제품 시세. 2일 차 기준: 원재료 시세는 RawPriceModelTests의 CR 0.5 결과
    // (철광석 175 / 가죽 117 / 약초 117 / 고기 117), D = 250, N = 20, MarketCash = 10,000.
    [TestFixture]
    public class ProductPriceModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;
        static readonly RecipeBook Recipes = RecipeBook.Default;

        static int[] RawPrices() => Arr.Ints(
            (ItemId.IronOre, 175), (ItemId.Leather, 117), (ItemId.Herb, 117), (ItemId.Foodstuff, 117), (ItemId.ManaStone, 183));

        [Test]
        public void Day1Prices_AreBasePrices()
        {
            var prices = ProductPriceModel.Day1Prices(P);

            Assert.AreEqual(450, prices[(int)ItemId.IronSword]);
            Assert.AreEqual(450, prices[(int)ItemId.LeatherArmor]);
            Assert.AreEqual(75, prices[(int)ItemId.Potion]);
            Assert.AreEqual(50, prices[(int)ItemId.Rations]);
        }

        [Test]
        public void GuildFloor_IsRawPriceTimesRecipeRatio()
        {
            var pmin = ProductPriceModel.GuildFloors(Recipes, RawPrices());

            Assert.AreEqual(350.0, pmin[(int)ItemId.IronSword], 1e-9, "175 × 2");
            Assert.AreEqual(351.0, pmin[(int)ItemId.LeatherArmor], 1e-9, "117 × 3");
            Assert.AreEqual(58.5, pmin[(int)ItemId.Potion], 1e-9, "117 × 1/2");
            Assert.AreEqual(39.0, pmin[(int)ItemId.Rations], 1e-9, "117 × 1/3");
        }

        [Test]
        public void AdventurerCeiling_IsTheSmallerOfDangerCapAndPerCapitaCash()
        {
            var pmax = ProductPriceModel.AdventurerCeilings(P, 250, 10000, 20);

            // 위험도 상한: Base × (1 + 150/200) × 2 = Base × 3.5, 1인당 현금 = 500
            Assert.AreEqual(500.0, pmax[(int)ItemId.IronSword], 1e-9, "1575 vs 500 → 500");
            Assert.AreEqual(500.0, pmax[(int)ItemId.LeatherArmor], 1e-9);
            Assert.AreEqual(262.5, pmax[(int)ItemId.Potion], 1e-9, "262.5 vs 500 → 262.5");
            Assert.AreEqual(175.0, pmax[(int)ItemId.Rations], 1e-9);
        }

        [Test]
        public void HalfConsumption_PricesSitMidway()
        {
            var prices = ProductPriceModel.Compute(P, Recipes, RawPrices(), Arr.Doubles(0.5), 250, 10000, 20);

            Assert.AreEqual(425, prices[(int)ItemId.IronSword], "350 + 0.5 × 150");
            Assert.AreEqual(426, prices[(int)ItemId.LeatherArmor], "351 + 0.5 × 149 = 425.5 → 0.5 올림");
            Assert.AreEqual(161, prices[(int)ItemId.Potion], "58.5 + 0.5 × 204 = 160.5 → 161");
            Assert.AreEqual(107, prices[(int)ItemId.Rations], "39 + 0.5 × 136");
        }

        [Test]
        public void ZeroConsumption_IsCostLiquidation_FullConsumption_IsTheBuyerCeiling()
        {
            var zero = ProductPriceModel.Compute(P, Recipes, RawPrices(), Arr.Doubles(0.0), 250, 10000, 20);
            var full = ProductPriceModel.Compute(P, Recipes, RawPrices(), Arr.Doubles(1.0), 250, 10000, 20);

            Assert.AreEqual(350, zero[(int)ItemId.IronSword]);
            Assert.AreEqual(500, full[(int)ItemId.IronSword]);
            Assert.AreEqual(39, zero[(int)ItemId.Rations]);
            Assert.AreEqual(175, full[(int)ItemId.Rations]);
        }

        [Test]
        public void BrokeAdventurers_InvertTheZopa_AndTheSameFormulaHandlesIt()
        {
            // MarketCash 2,000 / N 20 = 100 → 철검 P_max = 100 < P_min = 350. P_low = 100, P_high = 350.
            var prices = ProductPriceModel.Compute(P, Recipes, RawPrices(), Arr.Doubles(0.5), 250, 2000, 20);

            Assert.AreEqual(225, prices[(int)ItemId.IronSword], "100 + 0.5 × 250");
        }

        [Test]
        public void DangerIsClampedToOne_AndPopulationToOne()
        {
            var lowD = ProductPriceModel.AdventurerCeilings(P, -50, 100000, 20);
            Assert.AreEqual(454.5, lowD[(int)ItemId.IronSword], 1e-9, "450 × (1 + (1−100)/200) × 2 — 1인당 5000이라 위험도 상한이 이긴다");

            var tinyN = ProductPriceModel.AdventurerCeilings(P, 250, 300, 0.4);
            Assert.AreEqual(300.0, tinyN[(int)ItemId.IronSword], 1e-9, "N = max(1, ⌊0.4⌋) = 1");
        }

        [Test]
        public void ProductCR_IsSoldOverSupply_AndKeepsYesterdayWhenNothingWasOffered()
        {
            Assert.AreEqual(0.5, ProductPriceModel.ProductCR(5, 10, 0.3), 1e-12);
            Assert.AreEqual(0.3, ProductPriceModel.ProductCR(0, 0, 0.3), "공급 0 → 전날 값(판단)");
            Assert.AreEqual(1.0, ProductPriceModel.ProductCR(12, 10, 0.3), "상한 1.0");
        }

        [Test]
        public void PricesNeverDropBelowOne()
        {
            var raw = Arr.Ints((ItemId.IronOre, 1), (ItemId.Leather, 1), (ItemId.Herb, 1), (ItemId.Foodstuff, 1), (ItemId.ManaStone, 1));

            var prices = ProductPriceModel.Compute(P, Recipes, raw, Arr.Doubles(0.0), 250, 10000, 20);

            Assert.GreaterOrEqual(prices[(int)ItemId.Rations], 1);
            Assert.AreEqual(1, prices[(int)ItemId.Rations], "1/3 → 반올림 0 → max(1)");
        }
    }
}
