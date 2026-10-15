using System;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using NUnit.Framework;
using UnityEngine;

namespace InfiniteSupplyDungeon.Tests.App
{
    public class RecipeTableConverterTests
    {
        RecipeTable table;

        [SetUp]
        public void SetUp() => table = ScriptableObject.CreateInstance<RecipeTable>();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(table);

        [Test]
        public void DefaultTable_MatchesRecipeBookDefault()
        {
            var expected = RecipeBook.Default.Recipes;
            var actual = RecipeTableConverter.ToRecipeBook(table).Recipes;

            Assert.AreEqual(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.AreEqual(expected[i].Material, actual[i].Material, $"[{i}].Material");
                Assert.AreEqual(expected[i].InputCount, actual[i].InputCount, $"[{i}].InputCount");
                Assert.AreEqual(expected[i].Product, actual[i].Product, $"[{i}].Product");
                Assert.AreEqual(expected[i].OutputCount, actual[i].OutputCount, $"[{i}].OutputCount");
            }
        }

        [Test]
        public void EditedInputCount_ReachesTheBook()
        {
            table.Get(ItemId.Herb).inputCount = 4;

            Assert.AreEqual(4, RecipeTableConverter.ToRecipeBook(table).InputCountOf(ItemId.Herb));
        }

        [Test]
        public void DefaultOutputCounts_FollowSpecV11()
        {
            var book = RecipeTableConverter.ToRecipeBook(table);

            Assert.AreEqual(1, book.OutputCountOf(ItemId.IronOre), "철광석 2 → 철검 1");
            Assert.AreEqual(1, book.OutputCountOf(ItemId.Leather), "가죽 3 → 갑옷 1");
            Assert.AreEqual(2, book.OutputCountOf(ItemId.Herb), "약초 1 → 포션 2");
            Assert.AreEqual(3, book.OutputCountOf(ItemId.Foodstuff), "식재료 1 → 식량 3");
            Assert.IsFalse(book.HasRecipeFor(ItemId.ManaStone), "마석은 레시피가 없다");
        }

        [Test]
        public void EditedOutputCount_ReachesTheBook()
        {
            table.Get(ItemId.Herb).outputCount = 5;

            Assert.AreEqual(5, RecipeTableConverter.ToRecipeBook(table).OutputCountOf(ItemId.Herb));
        }

        [Test]
        public void InvalidOutputCount_Throws()
        {
            table.Get(ItemId.Herb).outputCount = 0;

            Assert.Throws<ArgumentOutOfRangeException>(() => RecipeTableConverter.ToRecipeBook(table));
        }

        [Test]
        public void InvalidRecipe_Throws()
        {
            table.Get(ItemId.Herb).inputCount = 0;

            Assert.Throws<ArgumentOutOfRangeException>(() => RecipeTableConverter.ToRecipeBook(table));
        }

        [Test]
        public void NullTable_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => RecipeTableConverter.ToRecipeBook(null));
        }
    }
}
