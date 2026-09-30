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
        public void RecipeTableAsset_Converts_ToFourRecipes()
        {
            var book = RecipeTableConverter.ToRecipeBook(Load<RecipeTable>("RecipeTable"));

            foreach (var material in ItemIds.Materials) Assert.IsTrue(book.HasRecipeFor(material), material.ToString());
        }

        [Test]
        public void EventTableAsset_Converts_WithoutThrowing()
        {
            var table = Load<EventTable>("EventTable");

            var phrases = EventTableConverter.ToNewsPhrases(table);
            var events = EventTableConverter.ToEventDefinitions(table);

            Assert.Greater(phrases.Length, 0);
            Assert.Greater(events.Length, 0);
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
