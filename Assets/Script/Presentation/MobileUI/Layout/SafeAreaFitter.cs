using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// RectTransform의 앵커를 <see cref="Screen.safeArea"/>(정규화)로 맞춘다. safeArea나 해상도가 바뀌면 다시 적용한다.
    /// <see cref="Disabled"/>가 켜져 있으면(스냅샷 도구용) 전체 화면을 쓴다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        /// <summary>스냅샷 도구가 켠다. true면 safeArea를 무시하고 전체 화면.</summary>
        public static bool Disabled;

        Rect lastArea;
        Vector2Int lastScreen;
        bool lastDisabled;
        bool applied;

        void OnEnable() => Apply();

        void LateUpdate()
        {
            if (!applied || lastDisabled != Disabled || lastArea != Screen.safeArea ||
                lastScreen.x != Screen.width || lastScreen.y != Screen.height)
                Apply();
        }

        /// <summary>앵커를 지금 safeArea(또는 전체 화면)로 맞춘다.</summary>
        public void Apply()
        {
            var rt = (RectTransform)transform;
            Rect area = Screen.safeArea;
            Vector2 min, max;
            if (Disabled || Screen.width <= 0 || Screen.height <= 0)
            {
                min = Vector2.zero;
                max = Vector2.one;
            }
            else
            {
                min = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
                max = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            }

            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            lastArea = area;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            lastDisabled = Disabled;
            applied = true;
        }
    }
}
