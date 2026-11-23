using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 경제 개편 원재료 시세(수요곡선): 레시피 원재료 P_i = RoundPrice(BaseBuyPrice_i × I_merchant × exp(−k × (M_i / R_i − 1))),
    // R_i = max(1, N_j) × In / Out. 마석 P = RoundPrice(MagicPeg × exp(−k × (M / (0.5 × N) − 1))), 지수 없음.
    [TestFixture]
    public class RawPriceModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;
        static readonly RecipeBook Recipes = RecipeBook.Default;

        static int[] Need(int sword, int armor, int potion, int rations) => Arr.Ints(
            (ItemId.IronSword, sword), (ItemId.LeatherArmor, armor), (ItemId.Potion, potion), (ItemId.Rations, rations));

        [Test]
        public void MerchantIndex_IsPerCapitaMoneyOverTheMerchantShareOfT0_WithoutClamping()
        {
            // (20,000 / 20) / (0.25 × 2,100) = 1,000 / 525
            Assert.AreEqual(1000.0 / 525.0, RawPriceModel.MerchantIndex(20000, 20, 2100, 0.75), 1e-12);
            Assert.AreEqual(42.0, RawPriceModel.MerchantIndex(441000, 20, 2100, 0.75), 1e-9, "상한 없음");
        }

        [Test]
        public void RecipeRaws_UseTheRecipeRatioForTheNeed()
        {
            // N = 20 → 필요 원료: 철 40 / 가죽 60 / 약초 10 / 고기 6.67. 시장 물량이 필요량과 같으면 배율 1.
            var market = Arr.Ints((ItemId.IronOre, 40), (ItemId.Leather, 60), (ItemId.Herb, 10), (ItemId.Foodstuff, 7), (ItemId.ManaStone, 10));

            var prices = RawPriceModel.Compute(P, Recipes, market, Need(20, 20, 20, 20), 1.0, 20);

            Assert.AreEqual(150, prices[(int)ItemId.IronOre]);
            Assert.AreEqual(100, prices[(int)ItemId.Leather]);
            Assert.AreEqual(100, prices[(int)ItemId.Herb]);
            // 7 / 6.667 = 1.05 → exp(−0.7 × 0.05) = 0.9656 → 96.56
            Assert.AreEqual(97, prices[(int)ItemId.Foodstuff]);
            Assert.AreEqual(200, prices[(int)ItemId.ManaStone], "시장 10 = 0.5 × 20 → 배율 1");
        }

        [Test]
        public void ScarceRaw_IsExpensive_AndPlentifulRaw_IsCheap_ScaledByTheMerchantIndex()
        {
            var market = Arr.Ints((ItemId.IronOre, 0), (ItemId.Leather, 120), (ItemId.Herb, 10), (ItemId.Foodstuff, 7));

            var prices = RawPriceModel.Compute(P, Recipes, market, Need(20, 20, 20, 20), 2.0, 20);

            Assert.AreEqual(604, prices[(int)ItemId.IronOre], "150 × 2 × 2.0138 = 604.1");
            Assert.AreEqual(99, prices[(int)ItemId.Leather], "100 × 2 × 0.4966 = 99.3 (S = 2R)");
            Assert.AreEqual(200, prices[(int)ItemId.Herb], "S = R → 100 × 2");
        }

        [Test]
        public void NeedBelowOne_IsTreatedAsOne()
        {
            var market = Arr.Ints((ItemId.IronOre, 2), (ItemId.Herb, 1), (ItemId.Leather, 3), (ItemId.Foodstuff, 1));

            var prices = RawPriceModel.Compute(P, Recipes, market, Need(0, 0, 0, 0), 1.0, 20);

            Assert.AreEqual(150, prices[(int)ItemId.IronOre], "N=0 → max(1) × 2 = 2, 시장 2 → 배율 1");
            Assert.AreEqual(100, prices[(int)ItemId.Leather], "max(1) × 3 = 3, 시장 3");
            Assert.AreEqual(100, prices[(int)ItemId.Herb], "max(1) × 1/2 = 0.5 → 분모는 1로 올려 시장 1 → 배율 1");
        }

        [Test]
        public void ManaStone_HasNoPurchasingPowerIndex()
        {
            var market = Arr.Ints((ItemId.ManaStone, 0));
            var cheap = RawPriceModel.Compute(P, Recipes, market, Need(20, 20, 20, 20), 0.1, 20);
            var rich = RawPriceModel.Compute(P, Recipes, market, Need(20, 20, 20, 20), 9.0, 20);

            Assert.AreEqual(cheap[(int)ItemId.ManaStone], rich[(int)ItemId.ManaStone]);
            Assert.AreEqual(403, cheap[(int)ItemId.ManaStone], "200 × 2.0138");
        }

        [Test]
        public void PricesNeverDropBelowOne()
        {
            var market = Arr.Ints((ItemId.IronOre, 1000), (ItemId.Leather, 1000), (ItemId.Herb, 1000), (ItemId.Foodstuff, 1000), (ItemId.ManaStone, 1000));

            var prices = RawPriceModel.Compute(P, Recipes, market, Need(20, 20, 20, 20), 0.0, 20);

            foreach (var raw in ItemIds.Materials) Assert.AreEqual(1, prices[(int)raw]);
        }

        [Test]
        public void RawCR_IsBuyersOverAvailable_AndHoldsYesterdayWhenNothingWasOffered()
        {
            Assert.AreEqual(0.6, RawPriceModel.RawCR(2, 7, 15, 0.5), 1e-12);
            Assert.AreEqual(0.5, RawPriceModel.RawCR(0, 0, 0, 0.5), "분모 0이면 전날 값 유지");
            Assert.AreEqual(1.0, RawPriceModel.RawCR(20, 20, 15, 0.5), "상한 1.0");
        }
    }
}
