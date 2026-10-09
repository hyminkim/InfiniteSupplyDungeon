using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 수량 카드: 아이콘·제목·정보 줄 + 오른쪽의 [0][-][값][+][MAX] 와 슬라이더가 이 게임의 얼굴이다.
    /// 매입·가공·진열 탭이 같은 카드를 쓴다. 카드는 세션을 모른다 — 요청을 이벤트로 올리고, 세션이 붙잡은 값을 <see cref="SetValue"/>로 되받아 그린다.
    ///
    /// ★ 슬라이더의 "범위"는 자연스러운 최댓값(예: 시장 물량)이고, 세션이 "값"을 지금 허용되는 만큼(골드·공간)으로 붙잡는다.
    /// 그래서 허용치를 넘겨 끌면 손잡이가 허용 지점에 걸려 멈춘다 — 범위로 허용치를 쓰지 않는다.
    /// </summary>
    public sealed class QuantityCard : MonoBehaviour
    {
        [Header("왼쪽")]
        [SerializeField] SkinImage tile;
        [SerializeField] TMP_Text title;
        [Tooltip("정보 줄 모드(거래): 라벨 / 값 두 줄")]
        [SerializeField] GameObject infoGroup;
        [SerializeField] TMP_Text info1Label;
        [SerializeField] TMP_Text info1Value;
        [SerializeField] SkinImage deltaArrow;
        [SerializeField] TMP_Text deltaText;
        [SerializeField] TMP_Text info2Label;
        [SerializeField] TMP_Text info2Value;
        [Tooltip("설명 모드(가공·진열): 두 줄 말줄임")]
        [SerializeField] TMP_Text description;

        [Header("가운데(선택)")]
        [SerializeField] GameObject middleGroup;
        [SerializeField] SkinImage middleIcon;
        [SerializeField] TMP_Text middleLine1;
        [SerializeField] TMP_Text middleLine2;

        [Header("오른쪽")]
        [SerializeField] TMP_Text caption;
        [SerializeField] Button zeroButton;
        [SerializeField] RepeatButton minusButton;
        [SerializeField] TMP_Text valueText;
        [SerializeField] RepeatButton plusButton;
        [SerializeField] Button maxButton;
        [SerializeField] Slider slider;
        [SerializeField] TMP_Text footerCaption;
        [SerializeField] TMP_Text footerValue;

        /// <summary>플레이어가 원하는 새 값(슬라이더·±·0). 세션이 붙잡기 전의 요청이다.</summary>
        public event Action<int> ValueRequested;
        /// <summary>[MAX]를 눌렀다. 세션이 허용되는 최대로 채운다.</summary>
        public event Action MaxRequested;

        int step = 1;
        int sliderMax;
        int currentValue;
        bool interactable = true;
        bool wired;
        // 범위를 바꾸면 Slider가 값을 붙잡으며 onValueChanged를 올린다 — 그건 플레이어의 요청이 아니므로 무시한다.
        bool suppress;

        public int Value => currentValue;
        public int Step => step;
        public int SliderMax => sliderMax;
        public Slider Slider => slider;
        public RepeatButton MinusButton => minusButton;
        public RepeatButton PlusButton => plusButton;
        public Button ZeroButton => zeroButton;
        public Button MaxButton => maxButton;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (slider != null) slider.onValueChanged.AddListener(OnSliderChanged);
            if (zeroButton != null) zeroButton.onClick.AddListener(() => ValueRequested?.Invoke(0));
            if (maxButton != null) maxButton.onClick.AddListener(() => MaxRequested?.Invoke());
            if (minusButton != null) minusButton.onRepeat.AddListener(() => ValueRequested?.Invoke(Mathf.Max(0, currentValue - step)));
            if (plusButton != null) plusButton.onRepeat.AddListener(() => ValueRequested?.Invoke(currentValue + step));
        }

        // ── 왼쪽·가운데 ─────────────────────────────────────────

        public void Configure(string tileKey, string titleText)
        {
            Wire();
            if (tile != null) tile.SetKey(tileKey);
            if (title != null) title.text = titleText;
        }

        /// <summary>거래 카드의 정보 두 줄 모드. 설명은 숨긴다.</summary>
        public void SetInfoLines(string label1, string value1, string label2, string value2)
        {
            if (infoGroup != null) infoGroup.SetActive(true);
            if (description != null) description.gameObject.SetActive(false);
            if (info1Label != null) info1Label.text = label1;
            if (info1Value != null) info1Value.text = value1;
            if (info2Label != null) info2Label.text = label2;
            if (info2Value != null) info2Value.text = value2;
        }

        /// <summary>전일 대비 등락(양수 빨간 ▲, 음수 파란 ▼). 0이면 "-"만 보이고 화살표는 숨긴다.</summary>
        public void SetDelta(int delta)
        {
            bool none = delta == 0;
            if (deltaArrow != null)
            {
                deltaArrow.gameObject.SetActive(!none);
                if (!none) deltaArrow.SetKey(delta > 0 ? SkinKeys.ArrowUp : SkinKeys.ArrowDown);
            }
            if (deltaText != null)
            {
                deltaText.text = none ? "-" : Math.Abs((long)delta) + "G";
                deltaText.color = none ? UiColors.Muted : (delta > 0 ? UiColors.Rise : UiColors.FallOnLight);
            }
        }

        /// <summary>가공·진열 카드의 설명 모드. 정보 줄은 숨긴다.</summary>
        public void SetDescription(string text)
        {
            if (infoGroup != null) infoGroup.SetActive(false);
            if (description != null)
            {
                description.gameObject.SetActive(true);
                description.text = text;
            }
        }

        public void SetMiddle(string iconKey, string line1, string line2)
        {
            if (middleGroup != null) middleGroup.SetActive(true);
            if (middleIcon != null) middleIcon.SetKey(iconKey);
            if (middleLine1 != null) middleLine1.text = line1;
            if (middleLine2 != null) middleLine2.text = line2;
        }

        public void HideMiddle()
        {
            if (middleGroup != null) middleGroup.SetActive(false);
        }

        // ── 오른쪽 ──────────────────────────────────────────────

        public void SetCaption(string text)
        {
            if (caption != null) caption.text = text;
        }

        public void SetFooter(string captionText, string valueString)
        {
            if (footerCaption != null) footerCaption.text = captionText;
            if (footerValue != null) footerValue.text = valueString;
        }

        /// <summary>
        /// 슬라이더 범위(= 자연스러운 최댓값)와 한 번에 움직이는 단위. 최댓값이 0이면 슬라이더와 버튼을 끈다.
        /// </summary>
        public void SetRange(int max, int stepSize)
        {
            Wire();
            sliderMax = Mathf.Max(0, max);
            step = Mathf.Max(1, stepSize);
            if (slider != null)
            {
                suppress = true;
                slider.wholeNumbers = true;
                slider.minValue = 0;
                slider.maxValue = Mathf.Max(sliderMax, 1);
                suppress = false;
            }
            ApplyInteractable();
        }

        /// <summary>세션이 붙잡은 값을 그린다(알림 없이). 슬라이더 손잡이와 값 글자가 함께 따라온다.</summary>
        public void SetValue(int value)
        {
            Wire();
            currentValue = value;
            if (slider != null) slider.SetValueWithoutNotify(value);
            if (valueText != null) valueText.text = value.ToString();
        }

        public void SetInteractable(bool on)
        {
            interactable = on;
            ApplyInteractable();
        }

        void ApplyInteractable()
        {
            bool active = interactable && sliderMax > 0;
            if (slider != null) slider.interactable = active;
            if (zeroButton != null) zeroButton.interactable = active;
            if (minusButton != null) minusButton.GetComponent<Button>().interactable = active;
            if (plusButton != null) plusButton.GetComponent<Button>().interactable = active;
            if (maxButton != null) maxButton.interactable = active;
        }

        void OnSliderChanged(float raw)
        {
            if (suppress) return;
            int value = Mathf.RoundToInt(raw);
            if (step > 1)
            {
                value = Mathf.RoundToInt(value / (float)step) * step;
                if (value > sliderMax) value -= step;
                value = Mathf.Max(0, value);
            }
            ValueRequested?.Invoke(value);
        }
    }
}
