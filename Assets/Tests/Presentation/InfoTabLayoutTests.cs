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
        public void InfoSubTabs_AreQuoteBoardDungeonContract_AndEachHasAButtonAndPanel()
        {
            Assert.AreEqual(0, (int)InfoSubTab.Quote);
            Assert.AreEqual(1, (int)InfoSubTab.Board);
            Assert.AreEqual(2, (int)InfoSubTab.Dungeon);
            Assert.AreEqual(3, (int)InfoSubTab.Contract);

            var prefab = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Prefabs/UI/ShopOpsScreen.prefab");
            var info = prefab.GetComponentInChildren<InfoTab>(true);
            Assert.IsNotNull(info);
            Assert.AreEqual(4, info.SubTabButtons.Length);
            Assert.AreEqual(4, info.Panels.Length);
            Assert.IsInstanceOf<DungeonPanel>(info.Panels[(int)InfoSubTab.Dungeon]);
            var labels = new SerializedObject(info).FindProperty("subTabLabels");
            Assert.AreEqual("시세", LabelText(labels, 0));
            Assert.AreEqual("소문", LabelText(labels, 1));
            Assert.AreEqual("던전", LabelText(labels, 2));
        }

        static string LabelText(SerializedProperty labels, int index) =>
            new SerializedObject(labels.GetArrayElementAtIndex(index).objectReferenceValue).FindProperty("m_text").stringValue;

        [Test]
        public void DungeonPanelPrefab_HasFourWiredSupplyRowsAndALogRowPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Prefabs/UI/ShopOpsScreen.prefab");
            var panel = prefab.GetComponentInChildren<DungeonPanel>(true);
            Assert.IsNotNull(panel);
            var so = new SerializedObject(panel);
            var rows = so.FindProperty("supplyRows");
            Assert.AreEqual(4, rows.arraySize);
            string[] fields = { "icon", "itemName", "upgrade", "fill", "fillSkin", "percent" };
            for (int i = 0; i < rows.arraySize; i++)
                foreach (var field in fields)
                    Assert.IsNotNull(rows.GetArrayElementAtIndex(i).FindPropertyRelative(field).objectReferenceValue, $"supplyRows[{i}].{field} 이 비었다.");
            Assert.IsNotNull(so.FindProperty("rowPrefab").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("scroll").objectReferenceValue);
            Assert.IsNotNull(so.FindProperty("content").objectReferenceValue);
        }

        [Test]
        public void DungeonPanel_Texts()
        {
            Assert.AreEqual("무기", DungeonPanel.SupplyName(ItemId.IronSword));
            Assert.AreEqual("방어구", DungeonPanel.SupplyName(ItemId.LeatherArmor));
            Assert.AreEqual("포션", DungeonPanel.SupplyName(ItemId.Potion));
            Assert.AreEqual("식량", DungeonPanel.SupplyName(ItemId.Rations));
            Assert.AreEqual("강화 +2", DungeonPanel.UpgradeText(2));
            Assert.AreEqual("강화 -", DungeonPanel.UpgradeText(-1));
            Assert.AreEqual("던전 1 · 기한 7일", DungeonPanel.LogCaptionText(1, 7));
            // 3일째, 던전 3일째: 첫 줄 = 1일, 오늘 줄(k = 3) = 3일.
            Assert.AreEqual(1, DungeonPanel.AbsoluteDay(3, 3, 1));
            Assert.AreEqual(3, DungeonPanel.AbsoluteDay(3, 3, 3));
            Assert.AreEqual(7, DungeonPanel.AbsoluteDay(3, 3, 7));
            Assert.AreEqual("+14%", ExpeditionLogRowView.DamageText(0.14f));
        }

        [Test]
        public void CardTexts_RecipeAndAverageCost()
        {
            Assert.AreEqual("→ 철검 4,936 G", TradeTab.RecipeNoteText("철검", 4936));
            Assert.AreEqual("철광석 2개 → 철검 1개", WorkshopTab.RecipeLine("철광석", 2, "철검", 1));
            Assert.AreEqual("평단가 320 G", CounterTab.AverageCostNote(320));
            Assert.AreEqual("평단가 -", CounterTab.AverageCostNote(0));
            Assert.AreEqual("+1,234 G", CounterTab.SignedGold(1234));
            Assert.AreEqual("−1,234 G", CounterTab.SignedGold(-1234));
        }

        [Test]
        public void RumourBoard_DrawsNoRaidLineForDayOne()
        {
            Assert.IsFalse(RumourBoardPanel.ShowsRaidLine(1));
            Assert.IsTrue(RumourBoardPanel.ShowsRaidLine(2));
        }
    }
}
