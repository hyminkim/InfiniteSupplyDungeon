using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.7-1 길드 가공: batches = ⌊raw/input⌋, 산출 = ⌊batches × output × E_inflow⌋.
    [TestFixture]
    public class GuildCraftingTests
    {
        static readonly RecipeBook Recipes = RecipeBook.Default;

        // 1일 차 길드가 쿼터 전량을 샀을 때의 원재료: 철광석 2 / 가죽 3 / 약초 6 / 고기 7 (마석은 납품됨)
        static int[] Day1Raw() => Arr.Ints((ItemId.IronOre, 2), (ItemId.Leather, 3), (ItemId.Herb, 6), (ItemId.Foodstuff, 7));

        [Test]
        public void Day1Quota_BecomesProducts_AtTheRecipeRatios()
        {
            var r = GuildCrafting.Craft(Recipes, Day1Raw(), null);

            Assert.AreEqual(1, r.Products[(int)ItemId.IronSword], "철광석 2 → 1회 → 철검 1");
            Assert.AreEqual(1, r.Products[(int)ItemId.LeatherArmor], "가죽 3 → 1회 → 갑옷 1");
            Assert.AreEqual(12, r.Products[(int)ItemId.Potion], "약초 6 → 포션 12");
            Assert.AreEqual(21, r.Products[(int)ItemId.Rations], "고기 7 → 식량 21");
            foreach (var raw in ItemIds.Materials) Assert.AreEqual(0, r.RawLeftover[(int)raw]);
        }

        [Test]
        public void LeftoverRawStaysWhenItCannotFillABatch()
        {
            var raw = Arr.Ints((ItemId.IronOre, 5), (ItemId.Leather, 7));

            var r = GuildCrafting.Craft(Recipes, raw, null);

            Assert.AreEqual(2, r.Products[(int)ItemId.IronSword], "⌊5/2⌋ = 2회");
            Assert.AreEqual(1, r.RawLeftover[(int)ItemId.IronOre]);
            Assert.AreEqual(2, r.Products[(int)ItemId.LeatherArmor], "⌊7/3⌋ = 2회");
            Assert.AreEqual(1, r.RawLeftover[(int)ItemId.Leather]);
        }

        [Test]
        public void ManaStoneIsNeverCrafted()
        {
            var raw = Arr.Ints((ItemId.ManaStone, 4));

            var r = GuildCrafting.Craft(Recipes, raw, null);

            foreach (var product in ItemIds.Products) Assert.AreEqual(0, r.Products[(int)product]);
            Assert.AreEqual(4, r.RawLeftover[(int)ItemId.ManaStone], "레시피가 없는 원재료는 그대로");
        }

        [Test]
        public void InflowEffect_MultipliesTheOutputThenFloors()
        {
            var fx = new StubEffects();
            fx.InflowBy[(int)ItemId.Potion] = 0.5;
            fx.InflowBy[(int)ItemId.Rations] = 0.7;
            fx.InflowBy[(int)ItemId.IronSword] = 0.0;

            var r = GuildCrafting.Craft(Recipes, Day1Raw(), fx);

            Assert.AreEqual(6, r.Products[(int)ItemId.Potion], "12 × 0.5");
            Assert.AreEqual(14, r.Products[(int)ItemId.Rations], "21 × 0.7 = 14.7 → 14");
            Assert.AreEqual(0, r.Products[(int)ItemId.IronSword], "감소 = 인위적 소멸");
            Assert.AreEqual(1, r.Products[(int)ItemId.LeatherArmor], "효과 없는 품목은 그대로");
        }

        [Test]
        public void InflowEffect_ExactProductsAreNotLostToFloatingPointError()
        {
            var fx = new StubEffects();
            fx.InflowBy[(int)ItemId.Potion] = 0.7;

            var r = GuildCrafting.Craft(Recipes, Arr.Ints((ItemId.Herb, 10)), fx);

            Assert.AreEqual(14, r.Products[(int)ItemId.Potion], "20 × 0.7 = 14");
        }

        [Test]
        public void InflowEffect_Boost_CreatesExtraProducts()
        {
            var fx = new StubEffects();
            fx.InflowBy[(int)ItemId.Rations] = 1.5;

            var r = GuildCrafting.Craft(Recipes, Arr.Ints((ItemId.Foodstuff, 3)), fx);

            Assert.AreEqual(13, r.Products[(int)ItemId.Rations], "9 × 1.5 = 13.5 → 13");
        }

        [Test]
        public void InputIsNotMutated()
        {
            var raw = Day1Raw();

            GuildCrafting.Craft(Recipes, raw, null);

            Assert.AreEqual(7, raw[(int)ItemId.Foodstuff]);
        }
    }
}
