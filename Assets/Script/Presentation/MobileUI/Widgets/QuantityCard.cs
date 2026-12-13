using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 수량 카드: 아이콘·제목·정보 줄 + 오른쪽의 [0][-][값][+][MAX] 와 슬라이더가 이 게임의 얼굴이다.
    /// 매입·가공·진열·창고 정리가 같은 카드를 쓴다. 값 칸은 숫자를 눌러 직접 칠 수도 있다(입력을 마치면 한 번 요청한다).
    /// 카드는 세션을 모른다 — 요청을 이벤트로 올리고, 세션이 붙잡은 값을 <see cref="SetValue"/>로 되받아 그린다.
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
        [Tooltip("정보 줄 아래의 보조 한 줄(24): 거래 '→ 철검 4,936 G', 공방 '철광석 2개 → 철검 1개', 매대 '평단가 320 G'")]
        [SerializeField] TMP_Text note;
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
        [Tooltip("값 칸: 숫자를 눌러 직접 입력한다. 입력을 마치면(onEndEdit) 값을 요청한다")]
        [SerializeField] TMP_InputField valueInput;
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
        /// <summary>슬라이더·[0][-][값][+][MAX]를 담은 오른쪽 조작 영역(튜토리얼 하이라이트용).</summary>
        public RectTransform ControlsRect => slider != null ? slider.transform.parent as RectTransform : null;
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
            if (valueInput != null) valueInput.onEndEdit.AddListener(OnValueTyped);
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

        /// <summary>정보 줄 아래 보조 한 줄. 빈 글자면 숨긴다.</summary>
        public void SetNote(string text)
        {
            if (note == null) return;
            note.gameObject.SetActive(!string.IsNullOrEmpty(text));
            note.text = text ?? "";
        }

        /// <summary>전일 대비 등락(양수 빨간 ▲, 음수 파란 ▼). 0이면 "-"만 보이고 화살표는 숨긴다.</summary>
        public void SetDelta(int delta)
        {
            bool none = delta == 0;
            if (deltaText != null) deltaText.gameObject.SetActive(true);
            if (deltaArrow != null) deltaArrow.gameObject.SetActive(false); // 화살표는 글자(▲/▼)로 쓴다(스프라이트 색이 고정이라)
            if (deltaText != null)
            {
                deltaText.text = none ? "-" : (delta > 0 ? "▲" : "▼") + UiText.GoldSpaced(Math.Abs((long)delta));
                // 카드는 밝은 바탕이라 밝은 원색(PriceUp/Down) 대신 같은 계열의 읽히는 톤을 쓴다.
                deltaText.color = none ? UiType.LabelColor.light : (delta > 0 ? UiColors.Rise : UiColors.FallOnLight);
            }
        }

        /// <summary>등락 표시(화살표·글자)를 숨긴다. 시세가 아닌 정보 줄(가공)용. 다음 <see cref="SetDelta"/>가 다시 보인다.</summary>
        public void HideDelta()
        {
            if (deltaArrow != null) deltaArrow.gameObject.SetActive(false);
            if (deltaText != null) deltaText.gameObject.SetActive(false);
        }

        /// <summary>설명 모드. 정보 줄은 숨긴다.</summary>
        public void SetDescription(string text)
        {
            if (infoGroup != null) infoGroup.SetActive(false);
            if (description != null)
            {
                description.gameObject.SetActive(true);
                description.text = text;
            }
        }

        /// <summary>
        /// 가운데 칸: 아이콘 + 두 줄. <paramref name="iconKey"/>가 null/빈 문자열이면 아이콘을 숨기고 두 줄을 아이콘이 있던 자리부터 시작한다
        /// (줄의 원래 위치·폭·정렬은 처음 한 번 저장해 두었다가 아이콘이 다시 보이면 되돌린다).
        /// </summary>
        public void SetMiddle(string iconKey, string line1, string line2)
        {
            if (middleGroup != null) middleGroup.SetActive(true);
            bool showIcon = !string.IsNullOrEmpty(iconKey);
            if (middleIcon != null)
            {
                middleIcon.gameObject.SetActive(showIcon);
                if (showIcon) middleIcon.SetKey(iconKey);
            }
            PlaceMiddleLines(showIcon);
            if (middleLine1 != null) middleLine1.text = line1;
            if (middleLine2 != null) middleLine2.text = line2;
        }

        struct LineLayout
        {
            public Vector2 position;
            public Vector2 size;
            public TextAlignmentOptions alignment;
        }

        LineLayout line1Original, line2Original;
        bool middleCached;

        void PlaceMiddleLines(bool iconShown)
        {
            if (middleIcon == null || middleLine1 == null || middleLine2 == null) return;
            if (!middleCached)
            {
                middleCached = true;
                line1Original = Capture(middleLine1);
                line2Original = Capture(middleLine2);
            }
            if (iconShown)
            {
                Apply(middleLine1, line1Original);
                Apply(middleLine2, line2Original);
                return;
            }
            // 두 줄 모두 아이콘의 왼쪽 끝에서 시작하고 오른쪽 끝은 그대로 둔다(폭이 그만큼 늘어난다). 왼쪽 정렬로 맞춘다.
            float iconX = middleIcon.GetComponent<RectTransform>().anchoredPosition.x;
            Apply(middleLine1, Moved(line1Original, iconX));
            Apply(middleLine2, Moved(line2Original, iconX));
        }

        static LineLayout Capture(TMP_Text line)
        {
            var rect = line.rectTransform;
            return new LineLayout { position = rect.anchoredPosition, size = rect.sizeDelta, alignment = line.alignment };
        }

        static LineLayout Moved(LineLayout original, float leftX)
        {
            float grow = original.position.x - leftX;
            return new LineLayout
            {
                position = new Vector2(leftX, original.position.y),
                size = new Vector2(original.size.x + grow, original.size.y),
                alignment = TextAlignmentOptions.MidlineLeft,
            };
        }

        static void Apply(TMP_Text line, LineLayout layout)
        {
            var rect = line.rectTransform;
            rect.anchoredPosition = layout.position;
            rect.sizeDelta = layout.size;
            line.alignment = layout.alignment;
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
            if (footerCaption != null) { footerCaption.gameObject.SetActive(true); footerCaption.text = captionText; }
            if (footerValue != null) { footerValue.gameObject.SetActive(true); footerValue.text = valueString; }
        }

        /// <summary>하단 정보 줄이 필요 없는 카드용. 다음 <see cref="SetFooter"/>가 다시 보인다.</summary>
        public void HideFooter()
        {
            if (footerCaption != null) footerCaption.gameObject.SetActive(false);
            if (footerValue != null) footerValue.gameObject.SetActive(false);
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
                slider.maxValue = sliderMax; // 남은 게 없으면 0~0 (버튼·슬라이더는 ApplyInteractable이 끈다)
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
            // 입력 중에는 플레이어가 치는 글자를 덮어쓰지 않는다 — 끝나면(onEndEdit) 다시 그린다.
            if (valueInput != null && !valueInput.isFocused) valueInput.SetTextWithoutNotify(value.ToString());
        }

        // 입력을 마쳤다: 비었거나 숫자가 아니면 지금 값으로 되돌리고, 아니면 요청한다(세션이 붙잡은 값이 SetValue로 돌아온다).
        void OnValueTyped(string raw)
        {
            if (int.TryParse(raw, out int parsed)) ValueRequested?.Invoke(Mathf.Max(0, parsed));
            if (valueInput != null) valueInput.SetTextWithoutNotify(currentValue.ToString()); // 요청이 붙잡혀 같은 값이어도 글자를 맞춘다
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
            if (valueInput != null) valueInput.interactable = active;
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
