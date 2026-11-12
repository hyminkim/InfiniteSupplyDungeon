using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// ShopOps 화면의 세로 분할(캔버스 단위). 아래에서부터 하단 내비(<see cref="navHeight"/>) → 패널 → 일러스트 순으로 쌓는다.
    /// 패널은 내비 위쪽 공간의 <see cref="panelShare"/>(기본 1:1)와 카드가 다 들어가는 높이(<see cref="panelFitHeight"/>, 일러스트 최소 높이까지만) 중 큰 값이며 <see cref="panelMinHeight"/>보다 작아지지 않는다.
    /// 패널이 낮으면 카드는 스크롤된다. 일러스트 = 남는 위쪽 전부.
    /// 상단 바(<see cref="topBarHeight"/>)는 일러스트 위쪽에 겹친다.
    /// 폭이 넓은 화면에서 일러스트가 납작해지지 않도록 <see cref="illustrationMaxAspect"/>가 일러스트 최소 높이를 폭에 맞춰 올린다.
    /// 반대로 세로로 아주 긴 화면에서는 <see cref="illustrationMaxHeightRatio"/>가 일러스트 최대 높이를 폭에 맞춰 막고 남는 높이를 패널에 준다.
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
        [SerializeField] float panelMinHeight = 760f;
        [Tooltip("내비 위쪽 공간 중 패널이 차지하는 비율. 0.5면 일러스트 : 패널 = 1 : 1.")]
        [Range(0.3f, 0.7f)] [SerializeField] float panelShare = 0.5f;
        [Tooltip("카드 4장 + 요약 줄이 스크롤 없이 들어가는 패널 높이. 화면이 낮으면 일러스트 최소 높이를 지키는 선까지만 늘린다.")]
        [SerializeField] float panelFitHeight = 1200f;
        [SerializeField] float illustrationMinHeight = 380f;
        [Tooltip("일러스트 영역(상단 바 아래 보이는 부분)의 최대 가로:세로 비율. 폭이 넓은 화면(아이패드)에서 일러스트가 납작한 띠가 되지 않도록 최소 높이를 폭에 맞춰 올린다. 2.85 = 16:9 폰(1080 x 380)은 그대로. 0이면 제한 없음.")]
        [SerializeField] float illustrationMaxAspect = 2.85f;
        [Tooltip("일러스트 영역(상단 바 아래 보이는 부분)의 최대 세로:가로 비율. 세로로 아주 긴 화면(Z 폴드 커버 등)에서 일러스트가 아트보다 길어져 캐릭터 아래 끝이 드러나지 않도록 높이를 막고, 남는 높이는 패널에 준다. 0.65 = Galaxy S(20:9)까지는 그대로. 0이면 제한 없음.")]
        [SerializeField] float illustrationMaxHeightRatio = 0.65f;
        [SerializeField] float topBarHeight = 150f;

        float extraPanelHeight;
        float lastHeight = -1f;
        float lastWidth = -1f;

        void OnEnable() => Apply();

        void LateUpdate()
        {
            var rect = ((RectTransform)transform).rect;
            if (!Mathf.Approximately(rect.height, lastHeight) || !Mathf.Approximately(rect.width, lastWidth)) Apply();
        }

        void OnRectTransformDimensionsChange() => Apply();

        /// <summary>맞춤 높이에 더하는 높이(거래 탭의 현물|선물 바 등). 값이 바뀌면 바로 다시 나눈다.</summary>
        public void SetExtraPanelHeight(float extra)
        {
            if (Mathf.Approximately(extra, extraPanelHeight)) return;
            extraPanelHeight = extra;
            Apply();
        }

        public void Apply()
        {
            if (illustration == null || panel == null || nav == null) return;

            float total = ((RectTransform)transform).rect.height;
            float width = ((RectTransform)transform).rect.width;
            lastHeight = total;
            lastWidth = width;

            float minIllustration = illustrationMaxAspect > 0f ? Mathf.Max(illustrationMinHeight, topBarHeight + width / illustrationMaxAspect) : illustrationMinHeight;
            float available = total - navHeight;
            float fit = Mathf.Min(panelFitHeight + extraPanelHeight, available - minIllustration);
            float panelHeight = Mathf.Max(panelMinHeight, available * panelShare, fit);
            panelHeight = Mathf.Max(panelMinHeight, Mathf.Min(panelHeight, available - minIllustration));
            // 일러스트가 너무 길어지면 그만큼 패널을 키운다.
            if (illustrationMaxHeightRatio > 0f)
            {
                float maxIllustration = Mathf.Max(minIllustration, topBarHeight + width * illustrationMaxHeightRatio);
                panelHeight = Mathf.Max(panelHeight, available - maxIllustration);
            }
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
