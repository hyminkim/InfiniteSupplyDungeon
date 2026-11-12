using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 스크롤 안의 카드 목록이 뷰포트보다 높으면 Content 전체를 균등 축소해 스크롤 없이 한 화면에 맞춘다(확대는 하지 않는다).
    /// Content는 위쪽 가운데 피벗(0.5, 1)이라 축소해도 위쪽 중앙에 붙어 있다.
    /// ContentSizeFitter가 계산하는 Content 높이는 축소 전 단위이므로 비율은 content.rect.height 기준으로 구한다.
    /// 뷰포트나 Content 높이가 바뀐 프레임에만 다시 계산한다.
    /// </summary>
    [RequireComponent(typeof(ScrollRect))]
    public class FitContentToViewport : MonoBehaviour
    {
        const float Tolerance = 0.5f;

        ScrollRect scroll;
        float lastViewportHeight = -1f;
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
            float ch = content.rect.height;
            if (Mathf.Approximately(vh, lastViewportHeight) && Mathf.Approximately(ch, lastContentHeight)) return;
            lastViewportHeight = vh;
            lastContentHeight = ch;

            float s = 1f;
            if (ch > 0f && ch > vh + Tolerance) s = Mathf.Min(1f, vh / ch);
            content.localScale = new Vector3(s, s, 1f);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }
    }
}
