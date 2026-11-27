using InfiniteSupplyDungeon.App;
using UnityEditor;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// ISD/Dev 메뉴: 도달하기 어려운 UI 상태(창고 손상 수리 버튼, 선물 거래 탭)를 플레이 모드에서 강제로 켠다.
    /// 이 변경은 세이브 기록에 남지 않는다 — 토글이 켜진 채 커밋된 세이브는 리플레이가 어긋날 수 있다(철인 세이브는 행동만 재생).
    /// UI 확인 전용이다.
    /// </summary>
    [InitializeOnLoad]
    static class DevStateToggles
    {
        const string WarehouseKey = "isd.dev.warehouseDamaged";
        const string FuturesKey = "isd.dev.futuresUnlocked";
        const string WarehousePath = "ISD/Dev/UI 상태: 창고 손상 (수리 버튼)";
        const string FuturesPath = "ISD/Dev/UI 상태: 선물 거래 해금";
        const int MaxPolls = 600;

        static int polls;

        static DevStateToggles()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static bool WarehouseOn { get => EditorPrefs.GetBool(WarehouseKey, false); set => EditorPrefs.SetBool(WarehouseKey, value); }
        static bool FuturesOn { get => EditorPrefs.GetBool(FuturesKey, false); set => EditorPrefs.SetBool(FuturesKey, value); }

        [MenuItem(WarehousePath)]
        static void ToggleWarehouse()
        {
            WarehouseOn = !WarehouseOn;
            var session = CurrentSession();
            if (session != null) session.DevSetWarehouseDamaged(WarehouseOn); // 끄면 되돌려야 하니 값을 그대로 넘긴다.
            Debug.Log($"[Dev] 창고 손상 {(WarehouseOn ? "ON" : "OFF")}");
        }

        [MenuItem(WarehousePath, true)]
        static bool ValidateWarehouse()
        {
            Menu.SetChecked(WarehousePath, WarehouseOn);
            return true;
        }

        [MenuItem(FuturesPath)]
        static void ToggleFutures()
        {
            FuturesOn = !FuturesOn;
            var session = CurrentSession();
            if (session != null) session.DevSetFuturesUnlocked(FuturesOn);
            Debug.Log($"[Dev] 선물 거래 해금 {(FuturesOn ? "ON" : "OFF")}");
        }

        [MenuItem(FuturesPath, true)]
        static bool ValidateFutures()
        {
            Menu.SetChecked(FuturesPath, FuturesOn);
            return true;
        }

        static InfiniteSupplyDungeon.Session.GameSession CurrentSession()
        {
            if (!EditorApplication.isPlaying) return null;
            var bootstrap = Object.FindFirstObjectByType<GameBootstrap>();
            return bootstrap != null ? bootstrap.Session : null;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                polls = 0;
                EditorApplication.update -= PollSession;
                EditorApplication.update += PollSession;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= PollSession;
            }
        }

        // 세션은 GameBootstrap.Start에서 만들어지므로 들어오자마자는 없다. 생길 때까지 프레임마다 확인한다.
        static void PollSession()
        {
            var session = CurrentSession();
            if (session == null)
            {
                if (++polls > MaxPolls) EditorApplication.update -= PollSession; // GameBootstrap 없는 씬이면 조용히 포기.
                return;
            }

            EditorApplication.update -= PollSession;
            if (WarehouseOn) session.DevSetWarehouseDamaged(true);
            if (FuturesOn) session.DevSetFuturesUnlocked(true);
            if (WarehouseOn || FuturesOn)
                Debug.Log($"[Dev] 자동 적용: 창고 손상 {WarehouseOn}, 선물 해금 {FuturesOn}");
        }
    }
}
