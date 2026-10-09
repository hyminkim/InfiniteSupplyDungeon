using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// ShopOps 화면의 세로 분할(캔버스 단위). 아래에서부터 하단 내비(<see cref="navHeight"/>) → 패널 → 일러스트 순으로 쌓는다.
    /// 패널 높이 = max(<see cref="panelMinHeight"/>, 전체 − 내비 − <see cref="illustrationMaxHeight"/>), 일러스트 = 남는 위쪽 전부.
    /// 상단 바(<see cref="topBarHeight"/>)는 일러스트 위쪽에 겹친다.
    /// 일러스트는 캔버스 전체 폭(콘텐츠 열 밖)이고, 상단 바·패널·내비는 1080 콘텐츠 열 안에 있다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class ShopOpsLayout : MonoBehaviour
    {
        [SerializeField] RectTransform illustration;
        [SerializeField] RectTransform topBar;
        [SerializeField] RectTransform panel;
        [SerializeField] RectTransform nav;

        [SerializeField] float navHeight = 190f;
        [SerializeField] float panelMinHeight = 940f;
        [SerializeField] float illustrationMaxHeight = 1000f;
        [SerializeField] float topBarHeight = 150f;

        float lastHeight = -1f;

        void OnEnable() => Apply();

        void LateUpdate()
        {
            if (!Mathf.Approximately(((RectTransform)transform).rect.height, lastHeight)) Apply();
        }

        void OnRectTransformDimensionsChange() => Apply();

        public void Apply()
        {
            if (illustration == null || panel == null || nav == null) return;

            float total = ((RectTransform)transform).rect.height;
            lastHeight = total;

            float panelHeight = Mathf.Max(panelMinHeight, total - navHeight - illustrationMaxHeight);
            float illustrationHeight = Mathf.Max(0f, total - navHeight - panelHeight);

            SetBottom(nav, 0f, navHeight);
            SetBottom(panel, navHeight, panelHeight);

            illustration.anchorMin = new Vector2(0f, 1f);
            illustration.anchorMax = new Vector2(1f, 1f);
            illustration.pivot = new Vector2(0.5f, 1f);
            illustration.anchoredPosition = Vector2.zero;
            illustration.sizeDelta = new Vector2(0f, illustrationHeight);

            if (topBar != null)
            {
                topBar.anchorMin = new Vector2(0f, 1f);
                topBar.anchorMax = new Vector2(1f, 1f);
                topBar.pivot = new Vector2(0.5f, 1f);
                topBar.anchoredPosition = Vector2.zero;
                topBar.sizeDelta = new Vector2(0f, topBarHeight);
            }
        }

        static void SetBottom(RectTransform rt, float y, float height)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, height);
        }
    }
}
