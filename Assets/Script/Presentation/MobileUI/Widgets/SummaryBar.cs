using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 탭 아래에 붙는 요약 줄(총 비용·사용량 게이지·CTA). 왼쪽 블록은 캡션 + (선택) 아이콘 + 큰 값,
    /// 가운데 블록은 아이콘 + 캡션 + "a / b" + 게이지(모두 선택), 오른쪽은 CTA 버튼이다.
    /// 세션을 모른다 — 탭이 값을 넣어 준다.
    /// </summary>
    public sealed class SummaryBar : MonoBehaviour
    {
        [Header("왼쪽")]
        [Tooltip("캡션+값을 감싸는 영역(튜토리얼 하이라이트용; 없으면 캡션의 부모)")]
        [SerializeField] RectTransform leftArea;
        [SerializeField] TMP_Text leftCaption;
        [SerializeField] GameObject leftIcon;
        [SerializeField] TMP_Text leftValue;

        [Header("가운데")]
        [SerializeField] GameObject middleGroup;
        [SerializeField] SkinImage middleIcon;
        [SerializeField] TMP_Text middleCaption;
        [SerializeField] TMP_Text middleValue;
        [SerializeField] GameObject gaugeGroup;
        [SerializeField] Image gaugeFill;
        [SerializeField] SkinImage gaugeFillSkin;

        [Header("가운데 오른쪽(선택)")]
        [Tooltip("가운데 블록 오른쪽 끝에 붙는 보조 두 줄(예: 매대 '예상 이익', 공방 '내일부터 판매')")]
        [SerializeField] GameObject extraGroup;
        [SerializeField] TMP_Text extraCaption;
        [SerializeField] TMP_Text extraValue;

        [Header("오른쪽")]
        [SerializeField] Button ctaButton;
        [SerializeField] TMP_Text ctaLabel;
        [SerializeField] CanvasGroup ctaGroup;

        bool captionRowCached;
        float captionRowMin, captionRowMax;

        public Button CtaButton => ctaButton;
        public RectTransform CtaRect => ctaButton != null ? (RectTransform)ctaButton.transform : null;
        public RectTransform LeftRect => leftArea != null ? leftArea : (leftCaption != null ? (RectTransform)leftCaption.transform.parent : null);
        public RectTransform MiddleRect => middleGroup != null ? (RectTransform)middleGroup.transform : null;
        public bool CtaInteractable => ctaButton != null && ctaButton.interactable;

        public void SetLeft(string caption, string value, bool showIcon)
        {
            if (leftCaption != null) { leftCaption.gameObject.SetActive(true); leftCaption.text = caption; }
            if (leftValue != null) { leftValue.gameObject.SetActive(true); leftValue.text = value; }
            if (leftIcon != null) leftIcon.SetActive(showIcon);
        }

        /// <summary>왼쪽 블록(캡션·아이콘·값)을 숨긴다. 다음 <see cref="SetLeft"/>가 다시 보인다.</summary>
        public void HideLeft()
        {
            if (leftCaption != null) leftCaption.gameObject.SetActive(false);
            if (leftValue != null) leftValue.gameObject.SetActive(false);
            if (leftIcon != null) leftIcon.SetActive(false);
        }

        /// <summary>가운데 블록. <paramref name="fill"/>이 음수면 게이지를, 값 글자가 비면 값을 숨긴다.</summary>
        public void SetMiddle(string iconKey, string caption, string value, float fill, bool red)
        {
            if (middleGroup != null) middleGroup.SetActive(true);
            if (middleIcon != null) middleIcon.SetKey(iconKey);
            if (middleCaption != null) middleCaption.text = caption;
            if (middleValue != null)
            {
                middleValue.gameObject.SetActive(!string.IsNullOrEmpty(value));
                middleValue.text = value;
            }
            if (gaugeGroup != null) gaugeGroup.SetActive(fill >= 0f);
            if (fill >= 0f && gaugeFill != null)
            {
                gaugeFill.fillAmount = Mathf.Clamp01(fill);
                if (gaugeFillSkin != null) gaugeFillSkin.SetKey(red ? SkinKeys.GaugeFillRed : SkinKeys.GaugeFillYellow);
            }
        }

        /// <summary>가운데 블록 오른쪽 끝의 보조 두 줄(캡션 24 / 값 28 굵게; 값이 비면 캡션 한 줄만). 다음 <see cref="HideExtra"/>까지 보인다.</summary>
        public void SetExtra(string caption, string value, Color valueColor)
        {
            if (extraGroup != null) extraGroup.SetActive(true);
            if (extraCaption != null)
            {
                // 값 없이 캡션만 쓰면 아래 줄(값 줄)로 내려 앉는다: 윗줄은 가운데 블록의 캡션이 차지해 글자가 겹치기 때문이다.
                var captionRect = extraCaption.rectTransform;
                if (!captionRowCached)
                {
                    captionRowCached = true;
                    captionRowMin = captionRect.offsetMin.y;
                    captionRowMax = captionRect.offsetMax.y;
                }
                if (string.IsNullOrEmpty(value) && extraValue != null)
                {
                    var valueRect = extraValue.rectTransform;
                    captionRect.offsetMin = new Vector2(captionRect.offsetMin.x, valueRect.offsetMin.y);
                    captionRect.offsetMax = new Vector2(captionRect.offsetMax.x, valueRect.offsetMax.y);
                }
                else
                {
                    captionRect.offsetMin = new Vector2(captionRect.offsetMin.x, captionRowMin);
                    captionRect.offsetMax = new Vector2(captionRect.offsetMax.x, captionRowMax);
                }
                extraCaption.text = caption;
                extraCaption.color = string.IsNullOrEmpty(value) ? valueColor : UiType.LabelColor.dark; // 캡션만 쓸 때는 그 글자가 강조색을 받는다
            }
            if (extraValue != null)
            {
                extraValue.gameObject.SetActive(!string.IsNullOrEmpty(value));
                extraValue.text = value;
                extraValue.color = valueColor;
            }
        }

        public void HideExtra()
        {
            if (extraGroup != null) extraGroup.SetActive(false);
        }

        public void HideMiddle()
        {
            if (middleGroup != null) middleGroup.SetActive(false);
        }

        public void SetCta(string label)
        {
            if (ctaButton != null) ctaButton.gameObject.SetActive(true);
            if (ctaLabel != null) ctaLabel.text = label;
        }

        /// <summary>CTA 버튼을 통째로 숨긴다(다음 <see cref="SetCta"/>가 다시 보인다).</summary>
        public void HideCta()
        {
            if (ctaButton != null) ctaButton.gameObject.SetActive(false);
        }

        /// <summary>CTA를 켜고 끈다. 꺼지면 어둡게 보인다.</summary>
        public void SetCtaInteractable(bool on)
        {
            if (ctaButton != null) ctaButton.interactable = on;
            if (ctaGroup != null) ctaGroup.alpha = on ? 1f : 0.5f;
        }
    }
}
