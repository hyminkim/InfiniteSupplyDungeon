using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 스크롤 목록이 넘친다는 것을 보여 준다(UI점검 §2): 아래쪽 페이드 + 오른쪽 가는 스크롤 막대.
    /// 내용이 뷰포트보다 높고 끝까지 내려가지 않았을 때만 페이드가 보이고, 막대는 내용이 넘칠 때만 보인다.
    /// 페이드·막대는 ScrollRect 루트 아래에 자식으로 붙은 터치를 받지 않는 그래픽이다(<see cref="Setup"/>이 빌더에서 만든다).
    /// </summary>
    public sealed class ScrollIndicator : MonoBehaviour
    {
        [SerializeField] ScrollRect scroll;
        [SerializeField] Image fade;
        [SerializeField] RectTransform barTrack;
        [SerializeField] RectTransform barThumb;

        static Sprite gradient;

        /// <summary>위 0 → 아래 1로 짙어지는 흰색 세로 그라데이션(색은 Image.color로 입힌다).</summary>
        public static Sprite GradientSprite
        {
            get
            {
                if (gradient != null) return gradient;
                const int h = 64;
                var tex = new Texture2D(2, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < h; y++)
                {
                    float a = 1f - y / (h - 1f); // y=0이 맨 아래 줄(가장 짙다)
                    for (int x = 0; x < 2; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                tex.Apply();
                gradient = Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 100f);
                gradient.hideFlags = HideFlags.HideAndDontSave;
                return gradient;
            }
        }

        void Awake()
        {
            if (fade != null && fade.sprite == null) fade.sprite = GradientSprite;
        }

        void OnEnable() => LateUpdate();

        void LateUpdate()
        {
            if (scroll == null || scroll.viewport == null || scroll.content == null) return;
            float view = scroll.viewport.rect.height;
            float content = scroll.content.rect.height * scroll.content.localScale.y; // 거래 탭 태블릿 맞춤 축소를 반영
            bool overflow = content > view + 1f;
            float travel = Mathf.Max(0f, content - view);
            float fromBottom = travel > 0f ? scroll.content.anchoredPosition.y : 0f; // 위 기준 피벗: 내려간 만큼 y가 커진다
            bool moreBelow = overflow && fromBottom < travel - 2f;

            if (fade != null && fade.gameObject.activeSelf != moreBelow) fade.gameObject.SetActive(moreBelow);

            if (barTrack != null)
            {
                if (barTrack.gameObject.activeSelf != overflow) barTrack.gameObject.SetActive(overflow);
                if (overflow && barThumb != null)
                {
                    float trackH = barTrack.rect.height;
                    float thumbH = Mathf.Max(40f, trackH * view / content);
                    float t = travel > 0f ? Mathf.Clamp01(fromBottom / travel) : 0f;
                    barThumb.sizeDelta = new Vector2(barThumb.sizeDelta.x, thumbH);
                    barThumb.anchoredPosition = new Vector2(0f, -(trackH - thumbH) * t);
                }
            }
        }
    }
}
