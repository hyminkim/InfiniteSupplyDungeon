using System.Collections.Generic;
using System.Linq;
using InfiniteSupplyDungeon.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InfiniteSupplyDungeon.EditorTools
{
    /// <summary>
    /// 열려 있는 씬의 루트 캔버스 밑에 <see cref="UiSafeFrame"/> 액자를 끼우고, 기존 UI 루트를
    /// 전부 그 아래로 옮긴다. 한 번만 누르면 되는 일회성 정리 작업이라 메뉴로 둔다(여러 번 눌러도
    /// 같은 결과가 되도록 만들었다).
    ///
    /// 부모를 갈아 끼울 때 worldPositionStays를 끄는 게 핵심이다 — 액자에 배율이 걸려 있을 수
    /// 있는데 월드 위치를 유지하면 그 배율을 상쇄하려고 자식의 anchoredPosition이 바뀌어 버린다.
    /// </summary>
    static class UiSafeFrameSetup
    {
        const string FrameName = "SafeFrame";

        [MenuItem("Tools/UI/16:9 SafeFrame 구성")]
        static void Setup()
        {
            var roots = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => c.transform.parent == null)
                .ToList();

            if (roots.Count == 0)
            {
                Debug.LogError("[UiSafeFrameSetup] 열려 있는 씬에 루트 캔버스가 없다.");
                return;
            }
            if (roots.Count > 1)
            {
                Debug.LogError($"[UiSafeFrameSetup] 루트 캔버스가 {roots.Count}개다 — 어디에 끼울지 정할 수 없어 중단한다.");
                return;
            }

            var canvas = roots[0];
            var canvasRect = (RectTransform)canvas.transform;
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("16:9 SafeFrame 구성");

            var frame = canvasRect.Find(FrameName) as RectTransform;
            if (frame == null)
            {
                var go = new GameObject(FrameName, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Create SafeFrame");
                frame = (RectTransform)go.transform;
                Undo.SetTransformParent(frame, canvasRect, false, "Parent SafeFrame");
                frame.SetSiblingIndex(0);
            }

            if (frame.GetComponent<UiSafeFrame>() == null)
                Undo.AddComponent<UiSafeFrame>(frame.gameObject);

            // 먼저 목록을 뜬 뒤 옮긴다 — 순회 도중 부모를 바꾸면 인덱스가 밀린다.
            var movers = new List<Transform>();
            foreach (Transform child in canvasRect)
                if (child != frame)
                    movers.Add(child);

            foreach (var child in movers)
                Undo.SetTransformParent(child, frame, false, "Move under SafeFrame");

            EditorUtility.SetDirty(frame.gameObject);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            Undo.CollapseUndoOperations(undoGroup);

            Debug.Log($"[UiSafeFrameSetup] '{canvas.name}' 밑에 {FrameName} 구성 완료 — UI 루트 {movers.Count}개를 옮겼다. "
                + "씬을 저장해야 반영된다(Ctrl+S).", frame);
        }
    }
}
