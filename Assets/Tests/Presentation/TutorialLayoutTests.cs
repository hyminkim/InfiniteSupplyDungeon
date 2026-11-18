using System.Linq;
using InfiniteSupplyDungeon.Presentation.MobileUI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 빌더가 만든 실제 Game 씬에 튜토리얼 층이 들어 있고 참조가 모두 이어져 있는지 본다.
    public class TutorialLayoutTests
    {
        const string ScenePath = "Assets/Scenes/Game.unity";

        [Test]
        public void GameScene_HasWiredOverlayAndDirector_AsLastSiblingOfSafeArea()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var overlay = roots.SelectMany(r => r.GetComponentsInChildren<TutorialOverlay>(true)).FirstOrDefault();
                var director = roots.SelectMany(r => r.GetComponentsInChildren<TutorialDirector>(true)).FirstOrDefault();
                Assert.IsNotNull(overlay, "씬에 TutorialOverlay가 없다. ISD/Build Game Scene을 실행하세요.");
                Assert.IsNotNull(director, "씬에 TutorialDirector가 없다. ISD/Build Game Scene을 실행하세요.");

                foreach (var field in new[] { "content", "dimRoot", "dimTemplate", "outlineRoot", "outlineTemplate", "dialogue", "nameText", "portrait",
                             "bodyRect", "bodyText", "nextButton", "nextLabel", "skipButton", "skipLabel" })
                    Assert.IsNotNull(new SerializedObject(overlay).FindProperty(field).objectReferenceValue, $"TutorialOverlay.{field} 이 비었다.");

                foreach (var field in new[] { "overlay", "router", "shopOps", "night", "settlement" })
                    Assert.IsNotNull(new SerializedObject(director).FindProperty(field).objectReferenceValue, $"TutorialDirector.{field} 이 비었다.");

                var parent = overlay.transform.parent;
                Assert.AreEqual(parent.childCount - 1, overlay.transform.GetSiblingIndex(), "튜토리얼 층은 안전 영역의 마지막 자식이어야 한다(확인 창·토스트 위).");
                Assert.IsFalse(new SerializedObject(overlay).FindProperty("content").objectReferenceValue is GameObject go && go.activeSelf,
                    "튜토리얼 층의 content는 꺼진 채로 만들어야 한다(아무것도 막지 않게).");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void HighlightAccessors_AreWiredOnTheBuiltPrefabs()
        {
            var shopOps = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/ShopOpsScreen.prefab");
            Assert.IsNotNull(shopOps, "ShopOpsScreen 프리팹이 없다. ISD/Build Game Scene을 실행하세요.");
            Assert.IsNotNull(shopOps.GetComponentInChildren<WarehouseTab>(true).TableRect, "창고 표 틀이 배선되지 않았다.");
            Assert.IsNotNull(shopOps.GetComponentInChildren<QuotePanel>(true).TableRect, "시세 표 틀이 배선되지 않았다.");
            Assert.IsNotNull(shopOps.GetComponentInChildren<TradeTab>(true).Summary.LeftRect);
            Assert.IsNotNull(shopOps.GetComponentInChildren<TradeTab>(true).CardListRect);
            Assert.IsNotNull(shopOps.GetComponentInChildren<TradeTab>(true).FirstCard.ControlsRect);
            Assert.IsNotNull(shopOps.GetComponentInChildren<LabTab>(true).CardListRect);
            foreach (ShopTab tab in System.Enum.GetValues(typeof(ShopTab)))
                Assert.IsNotNull(shopOps.GetComponentInChildren<BottomNav>(true).CellRect(tab), $"내비 칸 {tab}");
        }
    }
}
