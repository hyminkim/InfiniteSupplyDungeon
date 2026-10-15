using System;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using NUnit.Framework;
using UnityEditor;

namespace InfiniteSupplyDungeon.Tests.App
{
    // 실제 에셋(씬이 참조하는 것)이 지금 코드와 맞는지 본다 — SO 필드를 바꾸고 에셋을 다시 안 만들었을 때 여기서 걸린다.
    public class AssetTests
    {
        const string Folder = "Assets/Script/Data/";

        static T Load<T>(string name) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Folder + name + ".asset");
            Assert.IsNotNull(asset, $"{Folder}{name}.asset을 못 읽었다.");
            return asset;
        }

        [Test]
        public void BalanceTableAsset_ConvertsAndValidates()
        {
            var parameters = BalanceTableConverter.ToParameters(Load<BalanceTable>("BalanceTable"));

            Assert.DoesNotThrow(() => parameters.Validate());
        }

        [Test]
        public void BalanceTableAsset_EqualsTheDomainDefaults()
        {
            // 에셋이 코드 기본값과 어긋나면(필드를 추가하고 에셋을 안 바꿨을 때 등) 여기서 걸린다.
            var expected = SimulationParameters.Default;
            var actual = BalanceTableConverter.ToParameters(Load<BalanceTable>("BalanceTable"));

            foreach (var property in typeof(SimulationParameters).GetProperties())
            {
                if (property.GetIndexParameters().Length > 0 || property.SetMethod == null) continue;
                var e = property.GetValue(expected);
                var a = property.GetValue(actual);
                if (e is Array ea) CollectionAssert.AreEqual(ea, (Array)a, property.Name);
                else Assert.AreEqual(e, a, property.Name);
            }
        }

        [Test]
        public void RecipeTableAsset_Converts_ToFourRecipes()
        {
            var book = RecipeTableConverter.ToRecipeBook(Load<RecipeTable>("RecipeTable"));

            Assert.AreEqual(4, book.Recipes.Count);
            foreach (var material in ItemIds.Materials)
                Assert.AreEqual(material != ItemId.ManaStone, book.HasRecipeFor(material), material.ToString());
            Assert.AreEqual(2, book.OutputCountOf(ItemId.Herb), "에셋의 약초 산출량(포션 2)");
            Assert.AreEqual(3, book.OutputCountOf(ItemId.Foodstuff), "에셋의 식재료 산출량(식량 3)");
        }

        [Test]
        public void ItemTableAsset_HasEveryItem_WithAName()
        {
            var table = Load<ItemTable>("ItemTable");

            foreach (ItemId id in Enum.GetValues(typeof(ItemId)))
            {
                Assert.IsFalse(string.IsNullOrEmpty(table.Get(id).displayName), id.ToString());
                Assert.AreNotEqual(id.ToString(), table.DisplayNameOf(id), $"{id}의 표시 이름이 enum 이름 그대로다.");
            }
            Assert.AreEqual(ItemIds.Count, table.Items.Count);
            Assert.AreEqual("마석", table.DisplayNameOf(ItemId.ManaStone));
        }

        [Test]
        public void ItemTable_DisplayNameOf_FallsBackToEnumName()
        {
            var empty = UnityEngine.ScriptableObject.CreateInstance<ItemTable>();
            try
            {
                typeof(ItemTable).GetField("items", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(empty, new System.Collections.Generic.List<ItemDefinition>());

                Assert.AreEqual("Potion", empty.DisplayNameOf(ItemId.Potion));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(empty);
            }
        }
    }
}
