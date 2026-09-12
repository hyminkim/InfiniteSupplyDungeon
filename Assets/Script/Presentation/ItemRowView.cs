using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// 품목 1행. 기획서 §8 04번 화면의 `품목명 | 공시가 ▲▼ | 남은 매물 | 슬라이더 | 0 Max | 비용` 한 줄.
    ///
    /// Presentation 계층 — 이 스크립트는 **어떤 도메인 상태도 들고 있지 않다.**
    /// <see cref="ItemId"/>만 표식으로 갖고, 숫자는 <see cref="TradePanel"/>이 밀어 넣어 준다.
    /// 값이 바뀌면 <see cref="QuantityChanged"/>로 올려 보내기만 한다.
    ///
    /// 씬 배치: `Assets/Prefabs/ItemPanel.prefab` 에 이 컴포넌트를 붙이고 아래 필드를 인스펙터에서 연결한다.
    /// 프리팹은 <see cref="TradePanel"/>이 런타임에 품목 수만큼 Instantiate 한다.
    /// </summary>
    public class ItemRowView : MonoBehaviour
    {
        [Header("표시")]
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text priceText;
        [SerializeField] TMP_Text deltaText;      // ▲▼— (기획서 §5.2)
        [SerializeField] TMP_Text availableText;  // 매입: 남은 매물 / 진열: 보유 재고
        [SerializeField] TMP_Text quantityText;
        [SerializeField] TMP_Text costText;
        [SerializeField] Image iconImage;

        [Header("조작")]
        [SerializeField] Slider quantitySlider;
        [SerializeField] Button zeroButton;
        [SerializeField] Button maxButton;

        [Header("등락 색")]
        [SerializeField] Color riseColor = new Color(0.85f, 0.25f, 0.25f);
        [SerializeField] Color fallColor = new Color(0.25f, 0.45f, 0.85f);
        [SerializeField] Color flatColor = new Color(0.55f, 0.55f, 0.55f);

        /// <summary>슬라이더 값이 바뀌었다. (품목, 새 수량)</summary>
        public event Action<ItemId, int> QuantityChanged;

        public ItemId Id { get; private set; }

        int max;
        bool suppressCallback; // 코드로 value를 넣을 때 onValueChanged가 되돌아오는 것을 막는다

        void Awake()
        {
            if (quantitySlider != null)
            {
                // 이 게임의 유일한 조작 단위는 "몇 개"다. 소수점이 들어가면 안 된다.
                quantitySlider.wholeNumbers = true;
                quantitySlider.minValue = 0;
                quantitySlider.onValueChanged.AddListener(OnSliderChanged);
            }

            if (zeroButton != null) zeroButton.onClick.AddListener(() => Commit(0));
            if (maxButton != null) maxButton.onClick.AddListener(() => Commit(max));
        }

        void OnDestroy()
        {
            if (quantitySlider != null) quantitySlider.onValueChanged.RemoveListener(OnSliderChanged);
            if (zeroButton != null) zeroButton.onClick.RemoveAllListeners();
            if (maxButton != null) maxButton.onClick.RemoveAllListeners();
        }

        /// <summary>품목이 정해질 때 1회. 이름 · 아이콘처럼 매 프레임 안 바뀌는 것만 여기서 세팅한다.</summary>
        public void Bind(ItemId id, ItemDefinition definition)
        {
            Id = id;

            // ItemTable.asset의 displayName이 아직 비어 있어도 화면이 빈칸이 되지 않게 한다.
            string label = definition != null && !string.IsNullOrWhiteSpace(definition.displayName)
                ? definition.displayName
                : id.ToString();

            if (nameText != null) nameText.text = label;

            if (iconImage != null)
            {
                var sprite = definition != null ? definition.icon : null;
                iconImage.sprite = sprite;
                iconImage.enabled = sprite != null;
            }
        }

        /// <summary>매 갱신마다. 상한(<paramref name="maxQuantity"/>)은 항상 도메인이 계산해 준 값이어야 한다.</summary>
        public void Refresh(ItemQuote quote, int available, int maxQuantity, int quantity, bool showCost)
        {
            max = Mathf.Max(0, maxQuantity);
            quantity = Mathf.Clamp(quantity, 0, max);

            if (priceText != null) priceText.text = $"{quote.Price:N0} G";

            if (deltaText != null)
            {
                deltaText.text = FormatDelta(quote.Delta);
                deltaText.color = quote.Delta > 0 ? riseColor : quote.Delta < 0 ? fallColor : flatColor;
            }

            if (availableText != null) availableText.text = available.ToString("N0");
            if (quantityText != null) quantityText.text = quantity.ToString("N0");

            if (costText != null)
            {
                costText.gameObject.SetActive(showCost);
                if (showCost) costText.text = $"{(long)quantity * quote.Price:N0} G";
            }

            if (quantitySlider != null)
            {
                suppressCallback = true;
                // maxValue가 0이면 슬라이더가 잡히지 않는다. 상한이 0인 품목은 아예 조작 불가로 둔다.
                quantitySlider.maxValue = max;
                quantitySlider.value = quantity;
                quantitySlider.interactable = max > 0;
                suppressCallback = false;
            }

            if (zeroButton != null) zeroButton.interactable = quantity > 0;
            if (maxButton != null) maxButton.interactable = max > 0 && quantity < max;
        }

        void OnSliderChanged(float value)
        {
            if (suppressCallback) return;
            QuantityChanged?.Invoke(Id, Mathf.Clamp(Mathf.RoundToInt(value), 0, max));
        }

        void Commit(int quantity)
        {
            QuantityChanged?.Invoke(Id, Mathf.Clamp(quantity, 0, max));
        }

        static string FormatDelta(int delta)
            => delta > 0 ? $"▲{delta:N0}" : delta < 0 ? $"▼{-delta:N0}" : "—0";
    }
}
