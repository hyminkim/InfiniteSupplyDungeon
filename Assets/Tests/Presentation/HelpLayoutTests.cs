using System.Linq;
using InfiniteSupplyDungeon.Presentation.MobileUI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 빌더가 만든 실제 Game 씬에 도움말 팝업과 [?] 버튼 4곳이 들어 있고 참조가 이어져 있는지 본다.
    public class HelpLayoutTests
    {
        const string ScenePath = "Assets/Scenes/Game.unity";

        static void AssertRef(Object owner, string field)
        {
            var property = new SerializedObject(owner).FindProperty(field);
            Assert.IsNotNull(property, $"{owner.GetType().Name}.{field} 필드가 없다.");
            Assert.IsNotNull(property.objectReferenceValue, $"{owner.GetType().Name}.{field} 이 비었다. ISD/Build Game Scene을 실행하세요.");
        }

        [Test]
        public void GameScene_HasWiredHelpPopup_BetweenConfirmPopupAndTutorialOverlay()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var popups = roots.SelectMany(r => r.GetComponentsInChildren<HelpPopup>(true)).ToArray();
                Assert.AreEqual(1, popups.Length, "씬에 HelpPopup이 정확히 하나 있어야 한다.");
                var popup = popups[0];
                foreach (var field in new[] { "modal", "frame", "titleText", "bodyText", "bodyScroll", "confirmButton" })
                    AssertRef(popup, field);

                var confirm = roots.SelectMany(r => r.GetComponentsInChildren<ConfirmPopup>(true)).First();
                var overlay = roots.SelectMany(r => r.GetComponentsInChildren<TutorialOverlay>(true)).First();
                Assert.AreSame(confirm.transform.parent, popup.transform.parent);
                Assert.AreSame(overlay.transform.parent, popup.transform.parent);
                Assert.Greater(popup.transform.GetSiblingIndex(), confirm.transform.GetSiblingIndex(), "HelpPopup은 ConfirmPopup 뒤(위)여야 한다.");
                Assert.Less(popup.transform.GetSiblingIndex(), overlay.transform.GetSiblingIndex(), "HelpPopup은 TutorialOverlay 앞(아래)이어야 한다.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void GameScene_HasHelpButtons_OnShopOpsConfirmSettlementAndNight()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                T Find<T>() where T : Component => roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();

                var shopOps = Find<ShopOpsScreen>();
                var confirm = Find<ConfirmPopup>();
                var settlement = Find<SettlementPopup>();
                var night = Find<NightScreen>();
                Assert.IsNotNull(shopOps);
                Assert.IsNotNull(confirm);
                Assert.IsNotNull(settlement);
                Assert.IsNotNull(night);

                AssertRef(shopOps, "helpButton");
                AssertRef(confirm, "helpButton");
                AssertRef(night, "helpButton");
                Assert.IsNotNull(settlement.GetComponentInChildren<HelpButton>(true), "SettlementPopup에 [?]가 없다.");

                var panelHelp = (HelpButton)new SerializedObject(shopOps).FindProperty("helpButton").objectReferenceValue;
                // 빌더는 [?]를 콘텐츠 열(Column) 아래에 둔다(일러스트 위에 그려지도록). 예전 "Panel" 기대는 낡은 것이었고 앞선 단언이 먼저 실패해 가려져 있었다.
                Assert.AreEqual("Column", panelHelp.transform.parent.name, "ShopOps [?]는 Column 아래에 있어야 한다.");
                var settleHelp = settlement.GetComponentInChildren<HelpButton>(true);
                var so = new SerializedObject(settleHelp);
                Assert.IsTrue(so.FindProperty("useFixed").boolValue);
                Assert.AreEqual((int)HelpTopic.Settlement, so.FindProperty("fixedTopic").enumValueIndex);
                var nightSo = new SerializedObject((HelpButton)new SerializedObject(night).FindProperty("helpButton").objectReferenceValue);
                Assert.AreEqual((int)HelpTopic.Night, nightSo.FindProperty("fixedTopic").enumValueIndex);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
