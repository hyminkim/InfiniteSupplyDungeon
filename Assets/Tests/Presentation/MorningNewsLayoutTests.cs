using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.MobileUI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 빌더가 만든 아침 소식 프리팹이 코드와 맞는지 본다(시세 표 행 수·배선).
    public class MorningNewsLayoutTests
    {
        [Test]
        public void MorningNewsPrefab_HasOneWiredRowPerItem_AndAllButtons()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/MorningNewsPopup.prefab");
            Assert.IsNotNull(prefab, "MorningNewsPopup 프리팹이 없다. ISD/Build Game Scene을 실행하세요.");
            var popup = prefab.GetComponent<MorningNewsPopup>();
            Assert.IsNotNull(popup);

            var so = new SerializedObject(popup);
            foreach (var field in new[] { "modal", "frame", "dayText", "scroll", "warningGroup", "deadlineLine", "clearedLine", "nightGroup", "nightLine",
                "raidLine", "damagedLine", "rumourGroup", "rumourText", "legend", "confirmButton", "detailButton", "repairButton" })
                Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, field + " 이 비었다.");

            var rows = so.FindProperty("rows");
            Assert.AreEqual(ItemIds.Materials.Length + ItemIds.Products.Length, rows.arraySize);
            foreach (var field in new[] { "icon", "itemName", "eventMark", "today", "change", "previous" })
                for (int i = 0; i < rows.arraySize; i++)
                    Assert.IsNotNull(rows.GetArrayElementAtIndex(i).FindPropertyRelative(field).objectReferenceValue, $"rows[{i}].{field} 이 비었다.");
        }
    }
}
