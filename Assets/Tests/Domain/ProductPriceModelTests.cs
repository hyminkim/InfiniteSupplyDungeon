using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 경제 개편 완제품 시세(수요곡선): P_j = RoundPrice(B_j × I_adv × exp(−k × (S_j / max(1, N_j) − 1))), k = 0.7.
    [TestFixture]
    public class ProductPriceModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        [TestCase(0.0, 2.0138)]
        [TestCase(0.5, 1.4191)]
        [TestCase(1.0, 1.0)]
        [TestCase(2.0, 0.4966)]
        [TestCase(3.0, 0.2466)]
        public void Multiplier_FollowsTheCurve(double supplyOverNeed, double expected)
        {
            Assert.AreEqual(expected, ProductPriceModel.Multiplier(0.7, supplyOverNeed * 10, 10), 1e-3);
        }

        [Test]
        public void Multiplier_TreatsNeedBelowOneAsOne_AndNegativeSupplyAsZero()
        {
            Assert.AreEqual(ProductPriceModel.Multiplier(0.7, 3, 1), ProductPriceModel.Multiplier(0.7, 3, 0), 1e-12, "N=0 → 1");
            Assert.AreEqual(ProductPriceModel.Multiplier(0.7, 0, 5), ProductPriceModel.Multiplier(0.7, -4, 5), 1e-12, "음수 공급 → 0");
            Assert.AreEqual(1.0, ProductPriceModel.Multiplier(0.0, 100, 5), 1e-12, "k=0이면 수급과 무관");
        }

        [Test]
        public void AdventurerIndex_IsPerCapitaCashOverTheShareOfT0_WithoutClamping()
        {
            // (30,000 / 20) / (0.75 × 2,100) = 1,500 / 1,575
            Assert.AreEqual(1500.0 / 1575.0, ProductPriceModel.AdventurerIndex(30000, 20, 2100, 0.75), 1e-12);
            Assert.AreEqual(20.0, ProductPriceModel.AdventurerIndex(630000, 20, 2100, 0.75), 1e-9, "상한 없음");
            Assert.AreEqual(0.0, ProductPriceModel.AdventurerIndex(0, 20, 2100, 0.75), 1e-12);
            Assert.AreEqual(ProductPriceModel.AdventurerIndex(1000, 1, 2100, 0.75), ProductPriceModel.AdventurerIndex(1000, 0.3, 2100, 0.75), 1e-12, "N은 최소 1");
        }

        [Test]
        public void Compute_MultipliesBaseIndexAndCurve_ThenRoundsHalfUp()
        {
            var baseValue = Arr.Ints((ItemId.IronSword, 450), (ItemId.LeatherArmor, 450), (ItemId.Potion, 75), (ItemId.Rations, 50));
            var need = Arr.Ints((ItemId.IronSword, 20), (ItemId.LeatherArmor, 20), (ItemId.Potion, 20), (ItemId.Rations, 40));
            var stock = Arr.Ints((ItemId.IronSword, 20), (ItemId.LeatherArmor, 40), (ItemId.Potion, 0), (ItemId.Rations, 40));

            var prices = ProductPriceModel.Compute(P, baseValue, need, stock, 2.0);

            Assert.AreEqual(900, prices[(int)ItemId.IronSword], "S = N → 배율 1 → 450 × 2");
            Assert.AreEqual(447, prices[(int)ItemId.LeatherArmor], "S = 2N → 배율 0.4966 → 446.9");
            Assert.AreEqual(302, prices[(int)ItemId.Potion], "S = 0 → 배율 2.0138 → 302.07");
            Assert.AreEqual(100, prices[(int)ItemId.Rations]);
        }

        [Test]
        public void PricesNeverDropBelowOne()
        {
            var baseValue = Arr.Ints((ItemId.IronSword, 450), (ItemId.LeatherArmor, 450), (ItemId.Potion, 75), (ItemId.Rations, 50));

            var prices = ProductPriceModel.Compute(P, baseValue, new int[ItemIds.Count], new int[ItemIds.Count], 0.0);

            foreach (var product in ItemIds.Products) Assert.AreEqual(1, prices[(int)product]);
        }

        [Test]
        public void ProductCR_IsSoldOverSupply_AndHoldsYesterdayWhenNothingWasOffered()
        {
            Assert.AreEqual(0.5, ProductPriceModel.ProductCR(5, 10, 0.3), 1e-12);
            Assert.AreEqual(0.3, ProductPriceModel.ProductCR(0, 0, 0.3), "공급 0 → 전날 값(판단)");
            Assert.AreEqual(1.0, ProductPriceModel.ProductCR(12, 10, 0.3), "상한 1.0");
        }
    }
}
