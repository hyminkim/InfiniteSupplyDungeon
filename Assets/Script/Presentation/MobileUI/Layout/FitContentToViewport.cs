using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 스크롤 안의 카드 목록이 뷰포트보다 높으면 Content 전체를 균등 축소해 스크롤 없이 한 화면에 맞춘다(확대는 하지 않는다).
    /// Content는 위쪽 가운데 피벗(0.5, 1)이라 축소해도 위쪽 중앙에 붙어 있다.
    /// 축소한 만큼 Content 폭을 늘려(1/s배) 줄어든 뒤에도 좌우 끝까지 꽉 차게 한다 — 카드 양옆에 여백이 남지 않는다.
    /// ContentSizeFitter가 계산하는 Content 높이는 축소 전 단위이므로 비율은 content.rect.height 기준으로 구한다.
    /// 뷰포트나 Content 높이가 바뀐 프레임에만 다시 계산한다.
    /// </summary>
    [RequireComponent(typeof(ScrollRect))]
    public class FitContentToViewport : MonoBehaviour
    {
        const float Tolerance = 0.5f;

        [Tooltip("뷰포트 폭이 이보다 좁으면(폰) 축소하지 않고 스크롤에 맡긴다. 0이면 항상 맞춘다.")]
        [SerializeField] float minViewportWidth;

        public float MinViewportWidth { get => minViewportWidth; set => minViewportWidth = value; }

        ScrollRect scroll;
        float lastViewportHeight = -1f;
        float lastViewportWidth = -1f;
        float lastContentHeight = -1f;

        void Awake()
        {
            scroll = GetComponent<ScrollRect>();
        }

        void LateUpdate()
        {
            if (scroll == null) scroll = GetComponent<ScrollRect>();
            var viewport = scroll.viewport;
            var content = scroll.content;
            if (viewport == null || content == null) return;

            float vh = viewport.rect.height;
            float vw = viewport.rect.width;
            float ch = content.rect.height;
            if (Mathf.Approximately(vh, lastViewportHeight) && Mathf.Approximately(vw, lastViewportWidth)
                && Mathf.Approximately(ch, lastContentHeight)) return;
            lastViewportHeight = vh;
            lastViewportWidth = vw;
            lastContentHeight = ch;

            float s = 1f;
            if (vw >= minViewportWidth && ch > 0f && ch > vh + Tolerance) s = Mathf.Min(1f, vh / ch);
            content.localScale = new Vector3(s, s, 1f);
            // Content는 좌우 스트레치(anchor x 0~1)라 sizeDelta.x만큼 폭이 늘어난다. 축소 후 폭 = (vw + 늘린 폭) × s = vw.
            var size = content.sizeDelta;
            size.x = vw / s - vw;
            content.sizeDelta = size;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }
    }
}
