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
            }
        }

        [Test]
        public void EditedInputCount_ReachesTheBook()
        {
            table.Get(ItemId.Herb).inputCount = 4;

            Assert.AreEqual(4, RecipeTableConverter.ToRecipeBook(table).InputCountOf(ItemId.Herb));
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
