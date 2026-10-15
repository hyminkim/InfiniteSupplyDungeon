using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.2 원재료 시세 (ZOPA-CR). 2일 차 기준: 전일 완제품 시세 = BasePrice, N = 20, D = 250.
    //   Cost_total = 20 × (75 + 50 + 0.08·450 + 0.05·450 + 25) = 20 × 208.5 = 4,170
    [TestFixture]
    public class RawPriceModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;
        static readonly RecipeBook Recipes = RecipeBook.Default;
        static readonly int[] PrevProducts = ProductPriceModel.Day1Prices(P);

        [Test]
        public void Day1Prices_AreBasePrices()
        {
            var prices = RawPriceModel.Day1Prices(P);

            Assert.AreEqual(150, prices[(int)ItemId.IronOre]);
            Assert.AreEqual(100, prices[(int)ItemId.Leather]);
            Assert.AreEqual(100, prices[(int)ItemId.Herb]);
            Assert.AreEqual(100, prices[(int)ItemId.Foodstuff]);
            Assert.AreEqual(200, prices[(int)ItemId.ManaStone]);
        }

        [Test]
        public void CostTotal_MatchesTheSpecFormula()
        {
            Assert.AreEqual(4170.0, RawPriceModel.CostTotal(P, 20, PrevProducts), 1e-9);
            Assert.AreEqual(4170.0, RawPriceModel.CostTotal(P, 20.9, PrevProducts), 1e-9, "N은 ⌊N⌋");
            Assert.AreEqual(208.5, RawPriceModel.CostTotal(P, 0.3, PrevProducts), 1e-9, "N은 최소 1");
        }

        [Test]
        public void GuildCeiling_IsPrevProductPriceTimesRecipeRatio()
        {
            var pmax = RawPriceModel.GuildCeilings(P, Recipes, PrevProducts);

            Assert.AreEqual(225.0, pmax[(int)ItemId.IronOre], 1e-9, "0.5 × 450");
            Assert.AreEqual(150.0, pmax[(int)ItemId.Leather], 1e-9, "450 / 3");
            Assert.AreEqual(150.0, pmax[(int)ItemId.Herb], 1e-9, "2 × 75");
            Assert.AreEqual(150.0, pmax[(int)ItemId.Foodstuff], 1e-9, "3 × 50");
            Assert.AreEqual(200.0, pmax[(int)ItemId.ManaStone], 1e-9, "MagicPeg × E_peg");
        }

        [Test]
        public void AdventurerFloor_IsBasePriceTimesCostOverSupply()
        {
            var pmin = RawPriceModel.AdventurerFloors(P, 5000, 20, PrevProducts);

            Assert.AreEqual(125.1, pmin[(int)ItemId.IronOre], 1e-9, "150 × 4170/5000");
            Assert.AreEqual(83.4, pmin[(int)ItemId.Leather], 1e-9);
            Assert.AreEqual(83.4, pmin[(int)ItemId.Herb], 1e-9);
            Assert.AreEqual(83.4, pmin[(int)ItemId.Foodstuff], 1e-9);
            Assert.AreEqual(166.8, pmin[(int)ItemId.ManaStone], 1e-9, "마석도 같은 식");
        }

        [Test]
        public void Zopa_AtHalfConsumption_SitsInTheMiddle()
        {
            var cr = Arr.Doubles(0.5);

            var prices = RawPriceModel.Compute(P, Recipes, 5000, 20, PrevProducts, cr);

            Assert.AreEqual(175, prices[(int)ItemId.IronOre], "125.1 + 0.5 × 99.9 = 175.05");
            Assert.AreEqual(117, prices[(int)ItemId.Leather], "83.4 + 0.5 × 66.6 = 116.7");
            Assert.AreEqual(117, prices[(int)ItemId.Herb]);
            Assert.AreEqual(117, prices[(int)ItemId.Foodstuff]);
            Assert.AreEqual(183, prices[(int)ItemId.ManaStone], "166.8 + 0.5 × 33.2 = 183.4");
        }

        [Test]
        public void Zopa_Extremes_PickLowAndHigh()
        {
            var low = RawPriceModel.Compute(P, Recipes, 5000, 20, PrevProducts, Arr.Doubles(0.0));
            var high = RawPriceModel.Compute(P, Recipes, 5000, 20, PrevProducts, Arr.Doubles(1.0));

            Assert.AreEqual(125, low[(int)ItemId.IronOre], "CR 0 = 덤핑 → P_low = 125.1");
            Assert.AreEqual(83, low[(int)ItemId.Leather]);
            Assert.AreEqual(167, low[(int)ItemId.ManaStone]);
            Assert.AreEqual(225, high[(int)ItemId.IronOre], "CR 1 = 품귀 → P_high = P_max");
            Assert.AreEqual(150, high[(int)ItemId.Leather]);
            Assert.AreEqual(200, high[(int)ItemId.ManaStone]);
        }

        [Test]
        public void Inversion_AfterAFailure_PMinExceedsPMax_AndTheSameFormulaHandlesIt()
        {
            // 실패한 밤: Supply = 20 × 250 × 0.4 = 2,000 → Cost/Supply = 2.085 → 철광석 P_min = 312.75 > P_max 225
            double supply = MiningModel.SupplyValue(250, OutcomeGrade.Fail, 0.0, P);
            Assert.AreEqual(2000.0, supply, 1e-9);

            var atZero = RawPriceModel.Compute(P, Recipes, supply, 20, PrevProducts, Arr.Doubles(0.0));
            var atHalf = RawPriceModel.Compute(P, Recipes, supply, 20, PrevProducts, Arr.Doubles(0.5));
            var atOne = RawPriceModel.Compute(P, Recipes, supply, 20, PrevProducts, Arr.Doubles(1.0));

            Assert.AreEqual(225, atZero[(int)ItemId.IronOre], "P_low = P_max");
            Assert.AreEqual(269, atHalf[(int)ItemId.IronOre], "225 + 0.5 × 87.75 = 268.875");
            Assert.AreEqual(313, atOne[(int)ItemId.IronOre], "P_high = P_min = 312.75");
            Assert.AreEqual(417, atOne[(int)ItemId.ManaStone], "마석 P_min = 200 × 2.085");
        }

        [Test]
        public void GreatSuccess_LowersTheFloor()
        {
            double supply = MiningModel.SupplyValue(250, OutcomeGrade.GreatSuccess, 1.0, P); // 7,500
            var pmin = RawPriceModel.AdventurerFloors(P, supply, 20, PrevProducts);

            Assert.AreEqual(83.4, pmin[(int)ItemId.IronOre], 1e-9, "150 × 4170/7500");
        }

        [Test]
        public void PegEffect_RaisesTheMagicCeiling()
        {
            var prices = RawPriceModel.Compute(P, Recipes, 5000, 20, PrevProducts, Arr.Doubles(1.0), ePeg: 1.5);

            Assert.AreEqual(300, prices[(int)ItemId.ManaStone], "P_max = 200 × 1.5, CR 1이면 P_high");
        }

        [Test]
        public void RawCR_IsBuyersOverAvailable_AndHoldsYesterdayWhenNothingWasOffered()
        {
            Assert.AreEqual(0.6, RawPriceModel.RawCR(2, 7, 15, 0.5), 1e-12);
            Assert.AreEqual(0.5, RawPriceModel.RawCR(0, 0, 0, 0.5), "분모 0이면 전날 값 유지");
            Assert.AreEqual(1.0, RawPriceModel.RawCR(20, 20, 15, 0.5), "상한 1.0");
        }

        [Test]
        public void Rounding_IsHalfUp_AndPriceNeverDropsBelowOne()
        {
            Assert.AreEqual(11, RawPriceModel.Zopa(10, 11, 0.5), "10.5 → 11");
            Assert.AreEqual(10, RawPriceModel.Zopa(10, 11, 0.49));
            Assert.AreEqual(1, RawPriceModel.Zopa(0.2, 0.3, 0.5), "max(1, ·)");
            Assert.AreEqual(1, RawPriceModel.Zopa(-5, -2, 0.5));
        }

        [Test]
        public void LowerPrevProductPrice_PullsTheCeilingDown()
        {
            var prev = (int[])PrevProducts.Clone();
            prev[(int)ItemId.IronSword] = 300;

            var pmax = RawPriceModel.GuildCeilings(P, Recipes, prev);

            Assert.AreEqual(150.0, pmax[(int)ItemId.IronOre], 1e-9, "0.5 × 300 — 시차 체인: 전일 시세를 읽는다");
        }
    }
}
