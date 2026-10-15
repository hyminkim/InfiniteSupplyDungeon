using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.MobileUI;
using NUnit.Framework;
using UnityEditor;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 빌더가 만든 실제 프리팹이 코드와 맞는지 본다 — 시세표 행 수가 어긋나면(품목 추가 후 씬 재빌드 누락 등) 여기서 걸린다.
    public class InfoTabLayoutTests
    {
        [Test]
        public void QuotePanelPrefab_HasOneFullyWiredRowPerQuotedItem()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Prefabs/UI/ShopOpsScreen.prefab");
            Assert.IsNotNull(prefab, "ShopOpsScreen 프리팹이 없다. ISD/Build Game Scene을 실행하세요.");
            var panel = prefab.GetComponentInChildren<QuotePanel>(true);
            Assert.IsNotNull(panel);

            var rows = new SerializedObject(panel).FindProperty("rows");
            Assert.AreEqual(ItemIds.Materials.Length + ItemIds.Products.Length, rows.arraySize);
            Assert.AreEqual(ItemIds.Materials.Length + ItemIds.Products.Length, QuotePanel.RowCount);
            Assert.AreEqual(ItemId.ManaStone, QuotePanel.QuotedMaterials[QuotePanel.QuotedMaterials.Count - 1], "마석은 재료 구역의 마지막이다.");

            string[] fields = { "icon", "itemName", "price", "arrow", "delta", "previous1", "previous2" };
            for (int i = 0; i < rows.arraySize; i++)
                foreach (var field in fields)
                    Assert.IsNotNull(rows.GetArrayElementAtIndex(i).FindPropertyRelative(field).objectReferenceValue, $"rows[{i}].{field} 이 비었다.");
        }

        [Test]
        public void RumourBoard_DrawsNoRaidLineForDayOne()
        {
            Assert.IsFalse(RumourBoardPanel.ShowsRaidLine(1));
            Assert.IsTrue(RumourBoardPanel.ShowsRaidLine(2));
        }
    }
}
