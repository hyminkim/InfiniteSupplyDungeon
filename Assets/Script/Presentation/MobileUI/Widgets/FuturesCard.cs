using System;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 선물 거래 카드 한 장(선매입 또는 선매도 한 품목): 아이콘·이름 / 배율 슬라이더(0.1 단위, ±·직접 입력) / 수량 슬라이더(0~QMax) /
    /// 만기 버튼 / 증거금 / 계약 금액 / [계약]. 설명 문구는 없다(기획서 §4.4-3).
    /// 카드는 세션을 모른다 — 요청을 이벤트로 올리고, 세션이 붙잡은 초안을 <see cref="Configure"/>로 되받아 그린다(알림 없이).
    /// </summary>
    public sealed class FuturesCard : MonoBehaviour
    {
        static readonly Color TermSelected = new Color(1f, 1f, 1f, 1f);
        static readonly Color TermNormal = new Color(0.62f, 0.58f, 0.52f, 1f);

        [Header("머리")]
        [SerializeField] SkinImage tile;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text priceText;

        [Header("배율")]
        [SerializeField] Slider leverageSlider;
        [SerializeField] RepeatButton leverageMinus;
        [SerializeField] RepeatButton leveragePlus;
        [SerializeField] TMP_InputField leverageInput;

        [Header("수량")]
        [SerializeField] Slider quantitySlider;
        [SerializeField] RepeatButton quantityMinus;
        [SerializeField] RepeatButton quantityPlus;
        [SerializeField] TMP_InputField quantityInput;
        [SerializeField] Button quantityMax;

        [Header("만기")]
        [SerializeField] Button[] termButtons;
        [SerializeField] TMP_Text[] termLabels;
        [SerializeField] Image[] termImages;

        [Header("아래")]
        [SerializeField] TMP_Text marginValue;
        [SerializeField] TMP_Text amountValue;
        [SerializeField] Button contractButton;

        /// <summary>새 배율 × 10 요청(슬라이더·±·입력). 세션이 범위로 붙잡는다.</summary>
        public event Action<int> LeverageRequested;
        public event Action<int> TermRequested;
        public event Action<int> QuantityRequested;
        public event Action ContractRequested;

        FuturesRow row;
        int minLeverage10, maxLeverage10, minTerm, maxTerm;
        bool wired;
        // 범위를 바꾸면 Slider가 값을 붙잡으며 onValueChanged를 올린다 — 플레이어의 요청이 아니므로 무시한다.
        bool suppress;

        public FuturesRow Row => row;
        public Slider LeverageSlider => leverageSlider;
        public Slider QuantitySlider => quantitySlider;
        public Button ContractButton => contractButton;
        public Button[] TermButtons => termButtons;
        public TMP_InputField LeverageInput => leverageInput;
        public RepeatButton LeverageMinus => leverageMinus;
        public RepeatButton LeveragePlus => leveragePlus;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (leverageSlider != null) leverageSlider.onValueChanged.AddListener(v => { if (!suppress) LeverageRequested?.Invoke(Mathf.RoundToInt(v)); });
            if (leverageMinus != null) leverageMinus.onRepeat.AddListener(() => LeverageRequested?.Invoke(row.Leverage10 - 1));
            if (leveragePlus != null) leveragePlus.onRepeat.AddListener(() => LeverageRequested?.Invoke(row.Leverage10 + 1));
            if (leverageInput != null) leverageInput.onEndEdit.AddListener(OnLeverageTyped);

            if (quantitySlider != null) quantitySlider.onValueChanged.AddListener(v => { if (!suppress) QuantityRequested?.Invoke(Mathf.RoundToInt(v)); });
            if (quantityMinus != null) quantityMinus.onRepeat.AddListener(() => QuantityRequested?.Invoke(Mathf.Max(0, row.Quantity - 1)));
            if (quantityPlus != null) quantityPlus.onRepeat.AddListener(() => QuantityRequested?.Invoke(row.Quantity + 1));
            if (quantityInput != null) quantityInput.onEndEdit.AddListener(OnQuantityTyped);
            if (quantityMax != null) quantityMax.onClick.AddListener(() => QuantityRequested?.Invoke(row.QMax));

            if (termButtons != null)
                for (int i = 0; i < termButtons.Length; i++)
                {
                    int index = i;
                    termButtons[i].onClick.AddListener(() => TermRequested?.Invoke(minTerm + index));
                }
            if (contractButton != null) contractButton.onClick.AddListener(() => ContractRequested?.Invoke());
        }

        void OnLeverageTyped(string raw)
        {
            if (FuturesText.TryParseLeverage(raw, out int parsed))
                LeverageRequested?.Invoke(FuturesText.ClampLeverage(parsed, minLeverage10, maxLeverage10));
            if (leverageInput != null) leverageInput.SetTextWithoutNotify(FuturesText.LeverageNumber(row.Leverage10)); // 요청이 같은 값이어도 글자를 맞춘다
        }

        void OnQuantityTyped(string raw)
        {
            if (int.TryParse(raw, out int parsed)) QuantityRequested?.Invoke(Mathf.Clamp(parsed, 0, row.QMax));
            if (quantityInput != null) quantityInput.SetTextWithoutNotify(row.Quantity.ToString());
        }

        /// <summary>세션 스냅샷의 한 줄로 카드를 그린다(알림 없이 — 피드백 루프를 만들지 않는다).</summary>
        public void Configure(string itemName, FuturesBoard board, FuturesRow data, string tileKey)
        {
            Wire();
            row = data;
            minLeverage10 = board.MinLeverage10;
            maxLeverage10 = board.MaxLeverage10;
            minTerm = board.MinTerm;
            maxTerm = board.MaxTerm;

            if (tile != null) tile.SetKey(tileKey);
            if (title != null) title.text = FuturesText.Name(itemName, data.Type);
            if (priceText != null) priceText.text = "계약가 " + UiText.GoldSpaced(data.ContractPrice);

            suppress = true;
            // 배율: 최솟값 == 최댓값이면 고를 것이 없으므로 모두 끈다.
            bool levRange = maxLeverage10 > minLeverage10;
            if (leverageSlider != null)
            {
                leverageSlider.wholeNumbers = true;
                leverageSlider.minValue = minLeverage10;
                leverageSlider.maxValue = Mathf.Max(minLeverage10, maxLeverage10);
                leverageSlider.SetValueWithoutNotify(data.Leverage10);
                leverageSlider.interactable = levRange;
            }
            suppress = false;
            if (leverageMinus != null) leverageMinus.GetComponent<Button>().interactable = levRange && data.Leverage10 > minLeverage10;
            if (leveragePlus != null) leveragePlus.GetComponent<Button>().interactable = levRange && data.Leverage10 < maxLeverage10;
            if (leverageInput != null)
            {
                leverageInput.interactable = levRange;
                if (!leverageInput.isFocused) leverageInput.SetTextWithoutNotify(FuturesText.LeverageNumber(data.Leverage10));
            }

            // 수량: 0 ~ QMax
            bool qtyRange = data.QMax > 0;
            suppress = true;
            if (quantitySlider != null)
            {
                quantitySlider.wholeNumbers = true;
                quantitySlider.minValue = 0;
                quantitySlider.maxValue = Mathf.Max(0, data.QMax);
                quantitySlider.SetValueWithoutNotify(data.Quantity);
                quantitySlider.interactable = qtyRange;
            }
            suppress = false;
            if (quantityMinus != null) quantityMinus.GetComponent<Button>().interactable = qtyRange && data.Quantity > 0;
            if (quantityPlus != null) quantityPlus.GetComponent<Button>().interactable = qtyRange && data.Quantity < data.QMax;
            if (quantityMax != null) quantityMax.interactable = qtyRange && data.Quantity < data.QMax;
            if (quantityInput != null)
            {
                quantityInput.interactable = qtyRange;
                if (!quantityInput.isFocused) quantityInput.SetTextWithoutNotify(data.Quantity.ToString());
            }

            // 만기
            if (termButtons != null)
                for (int i = 0; i < termButtons.Length; i++)
                {
                    int term = minTerm + i;
                    bool exists = term <= maxTerm;
                    termButtons[i].gameObject.SetActive(exists);
                    if (!exists) continue;
                    bool selected = term == data.Term;
                    if (termLabels != null && i < termLabels.Length && termLabels[i] != null) termLabels[i].text = term + "일";
                    if (termImages != null && i < termImages.Length && termImages[i] != null) termImages[i].color = selected ? TermSelected : TermNormal;
                    if (termLabels != null && i < termLabels.Length && termLabels[i] != null)
                        termLabels[i].color = selected ? UiColors.Bright : UiType.LabelColor.dark;
                }

            if (marginValue != null) marginValue.text = UiText.GoldSpaced(data.Margin);
            if (amountValue != null) amountValue.text = UiText.GoldSpaced(data.ContractAmount);
            if (contractButton != null) contractButton.interactable = data.CanConfirm;
        }
    }
}
