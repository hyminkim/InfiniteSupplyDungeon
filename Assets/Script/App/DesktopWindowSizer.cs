using UnityEngine;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// PC 빌드 전용. 시작할 때 창을 세로 9:16으로 맞춘다. 높이는 모니터 작업 영역(작업표시줄 제외)의 일부.
    /// 모니터 해상도와 이전에 저장된 창 크기(PlayerPrefs)에 상관없이 모든 PC에서 같은 비율이 나오게 한다.
    /// 에디터와 모바일에서는 컴파일되지 않는다.
    /// </summary>
    public static class DesktopWindowSizer
    {
#if UNITY_STANDALONE && !UNITY_EDITOR
        /// <summary>작업 영역 높이 중 창이 차지할 비율. 제목줄과 가장자리 여유를 남긴다.</summary>
        const float HeightShare = 0.85f;
        const float Aspect = 9f / 16f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            // 작업 영역을 못 읽는 환경(0 반환)이면 Screen.currentResolution으로 대신한다.
            int workHeight = (int)Screen.mainWindowDisplayInfo.workArea.height;
            if (workHeight <= 0) workHeight = Screen.currentResolution.height;
            if (workHeight <= 0) return;

            int height = Mathf.RoundToInt(workHeight * HeightShare);
            int width = Mathf.RoundToInt(height * Aspect);
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
        }
#endif
    }
}
