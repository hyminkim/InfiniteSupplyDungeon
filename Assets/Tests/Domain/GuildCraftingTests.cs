using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 경제 개편 길드 가공: need = max(0, target − stock), batches = min(⌊raw/input⌋, ⌈need/output⌉), 산출 = ⌊batches × output × E_inflow⌋,
    // 남은 원재료는 길드 원재료 재고에 그대로 남는다.
    [TestFixture]
    public class GuildCraftingTests
    {
        static readonly RecipeBook Recipes = RecipeBook.Default;

        // 원재료 재고: 철광석 2 / 가죽 3 / 약초 6 / 고기 7
        static int[] Raw() => Arr.Ints((ItemId.IronOre, 2), (ItemId.Leather, 3), (ItemId.Herb, 6), (ItemId.Foodstuff, 7));

        static int[] NoStock() => new int[ItemIds.Count];

        static int[] Target(int each) => Arr.Ints(
            (ItemId.IronSword, each), (ItemId.LeatherArmor, each), (ItemId.Potion, each), (ItemId.Rations, each));

        [Test]
        public void WithAHugeTarget_AllRawIsCrafted_AtTheRecipeRatios()
        {
            var r = GuildCrafting.Craft(Recipes, Raw(), NoStock(), Target(1000), null);

            Assert.AreEqual(1, r.Products[(int)ItemId.IronSword], "철광석 2 → 1회 → 철검 1");
            Assert.AreEqual(1, r.Products[(int)ItemId.LeatherArmor], "가죽 3 → 1회 → 갑옷 1");
            Assert.AreEqual(12, r.Products[(int)ItemId.Potion], "약초 6 → 포션 12");
            Assert.AreEqual(21, r.Products[(int)ItemId.Rations], "고기 7 → 식량 21");
            foreach (var raw in ItemIds.Materials) Assert.AreEqual(0, r.RawLeftover[(int)raw]);
        }

        [Test]
        public void CraftsOnlyUpToTheTarget_AndKeepsTheRestOfTheRaw()
        {
            // 포션 목표 4, 재고 1 → 필요 3 → ⌈3/2⌉ = 2회(약초 2개), 나머지 약초 4개는 보관.
            var stock = Arr.Ints((ItemId.Potion, 1));
            var target = Arr.Ints((ItemId.Potion, 4));

            var r = GuildCrafting.Craft(Recipes, Arr.Ints((ItemId.Herb, 6)), stock, target, null);

            Assert.AreEqual(4, r.Products[(int)ItemId.Potion], "2회 × 산출 2 (올림 때문에 목표보다 1 많다)");
            Assert.AreEqual(4, r.RawLeftover[(int)ItemId.Herb], "쓰고 남은 원재료는 보관한다");
        }

        [Test]
        public void NothingIsCrafted_WhenStockAlreadyMeetsTheTarget_AndAllRawIsKept()
        {
            var r = GuildCrafting.Craft(Recipes, Arr.Ints((ItemId.IronOre, 5)), Arr.Ints((ItemId.IronSword, 3)), Arr.Ints((ItemId.IronSword, 3)), null);

            Assert.AreEqual(0, r.Products[(int)ItemId.IronSword]);
            Assert.AreEqual(5, r.RawLeftover[(int)ItemId.IronOre]);
        }

        [Test]
        public void LeftoverRawThatCannotFillABatch_IsKept()
        {
            var raw = Arr.Ints((ItemId.IronOre, 5), (ItemId.Leather, 7));

            var r = GuildCrafting.Craft(Recipes, raw, NoStock(), Target(1000), null);

            Assert.AreEqual(2, r.Products[(int)ItemId.IronSword], "⌊5/2⌋ = 2회");
            Assert.AreEqual(1, r.RawLeftover[(int)ItemId.IronOre]);
            Assert.AreEqual(2, r.Products[(int)ItemId.LeatherArmor], "⌊7/3⌋ = 2회");
            Assert.AreEqual(1, r.RawLeftover[(int)ItemId.Leather]);
        }

        [Test]
        public void ManaStoneIsNeverCrafted()
        {
            var raw = Arr.Ints((ItemId.ManaStone, 4));

            var r = GuildCrafting.Craft(Recipes, raw, NoStock(), Target(1000), null);

            foreach (var product in ItemIds.Products) Assert.AreEqual(0, r.Products[(int)product]);
            Assert.AreEqual(0, r.RawLeftover[(int)ItemId.ManaStone], "레시피가 없는 원재료는 이 모델의 일이 아니다(마석은 재고로 남지 않는다)");
        }

        [Test]
        public void InflowEffect_MultipliesTheOutputThenFloors()
        {
            var fx = new StubEffects();
            fx.InflowBy[(int)ItemId.Potion] = 0.5;
            fx.InflowBy[(int)ItemId.Rations] = 0.7;
            fx.InflowBy[(int)ItemId.IronSword] = 0.0;

            var r = GuildCrafting.Craft(Recipes, Raw(), NoStock(), Target(1000), fx);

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

            var r = GuildCrafting.Craft(Recipes, Arr.Ints((ItemId.Herb, 10)), NoStock(), Target(1000), fx);

            Assert.AreEqual(14, r.Products[(int)ItemId.Potion], "20 × 0.7 = 14");
        }

        [Test]
        public void InflowEffect_Boost_CreatesExtraProducts()
        {
            var fx = new StubEffects();
            fx.InflowBy[(int)ItemId.Rations] = 1.5;

            var r = GuildCrafting.Craft(Recipes, Arr.Ints((ItemId.Foodstuff, 3)), NoStock(), Target(1000), fx);

            Assert.AreEqual(13, r.Products[(int)ItemId.Rations], "9 × 1.5 = 13.5 → 13");
        }

        [Test]
        public void InputIsNotMutated()
        {
            var raw = Raw();

            GuildCrafting.Craft(Recipes, raw, NoStock(), Target(1000), null);

            Assert.AreEqual(7, raw[(int)ItemId.Foodstuff]);
        }
    }
}
