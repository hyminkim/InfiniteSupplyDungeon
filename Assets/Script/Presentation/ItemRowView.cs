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
    /// 상한은 두 개다 — 트랙 길이는 물리 상한(남은 매물 / 보유 재고), 핸들이 멈추는 지점은 자원 상한(소지금 · 창고 · 매대).
    /// 둘을 섞으면 다른 품목을 올릴 때마다 트랙 길이가 변해서 눈금의 의미가 사라진다.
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
        [SerializeField] TMP_Text availableText;  // 매입: 남은 매물 / 진열: 창고 + 이미 매대에 올라간 몫(목표 수량의 사정권)
        [SerializeField] TMP_Text quantityText;
        [SerializeField] TMP_Text costText;
        [SerializeField] Image iconImage;

        [Header("조작")]
        [SerializeField] Slider quantitySlider;
        [SerializeField] Button zeroButton;
        [SerializeField] Button maxButton;
        [Tooltip("자원 한도(소지금·창고·매대)로 도달할 수 없는 구간. QuantitySlider > Handle Slide Area의 자식 Image.")]
        [SerializeField] RectTransform blockedZone;

        [Header("등락 색")]
        [SerializeField] Color riseColor = new Color(0.85f, 0.25f, 0.25f);
        [SerializeField] Color fallColor = new Color(0.25f, 0.45f, 0.85f);
        [SerializeField] Color flatColor = new Color(0.55f, 0.55f, 0.55f);

        /// <summary>슬라이더 값이 바뀌었다. (품목, 새 수량)</summary>
        public event Action<ItemId, int> QuantityChanged;

        public ItemId Id { get; private set; }

        int supplyMax;   // 물리 상한 — 트랙 길이(slider.maxValue). 매입: 남은 매물 / 진열: 창고+매대(목표 수량의 사정권)
        int allowedMin;  // 자원 하한 — 진열 모드에서 창고 초과를 막는 바닥. 매입은 항상 0.
        int allowedMax;  // 자원 상한 — 핸들이 넘지 못하는 지점. 항상 allowedMax <= supplyMax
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

            if (zeroButton != null) zeroButton.onClick.AddListener(() => Commit(allowedMin));
            if (maxButton != null) maxButton.onClick.AddListener(() => Commit(allowedMax));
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

        /// <summary>
        /// 매 갱신마다. 상한 두 개는 **반드시 도메인/시세에서 온 값**이어야 한다 — UI가 다시 계산하면 규칙이 두 곳에 생긴다.
        /// </summary>
        /// <param name="supplyMax">
        /// 물리 상한. 매입은 오늘 남은 매물, 진열은 창고 + 이미 매대에 올라간 몫(목표 수량의 사정권).
        /// 슬라이더 트랙 길이가 된다. 하루 동안 고정이므로 다른 품목을 올려도 눈금의 의미가 바뀌지 않는다
        /// (기획서 §8 "수량 슬라이더(0~남은 매물)").
        /// </param>
        /// <param name="allowedMin">
        /// 자원 하한. 매입은 항상 0 — 얼마든지 안 사도 된다. 진열은 `ShopState.MinDisplayable` —
        /// 목표를 내리면 창고가 차므로, 창고를 넘기지 않는 선까지만 내릴 수 있다.
        /// </param>
        /// <param name="allowedMax">
        /// 자원 상한. `ShopState.MaxBuyable` / `MaxDisplayable` — 소지금·창고·매대를 다른 품목과 나눠 쓴 뒤 남은 몫.
        /// 핸들은 여기서 멈추고, 넘는 구간은 <see cref="blockedZone"/>으로 깔아 둔다.
        /// 두 Max 메서드가 물리 항과 min을 취하므로 항상 allowedMax ≤ supplyMax다.
        /// </param>
        public void Refresh(ItemQuote quote, int supplyMax, int allowedMin, int allowedMax, int quantity, bool showCost)
        {
            this.supplyMax = Mathf.Max(0, supplyMax);
            this.allowedMax = Mathf.Clamp(allowedMax, 0, this.supplyMax);
            this.allowedMin = Mathf.Clamp(allowedMin, 0, this.allowedMax);
            quantity = Mathf.Clamp(quantity, this.allowedMin, this.allowedMax);

            if (priceText != null) priceText.text = $"{quote.Price:N0} G";

            if (deltaText != null)
            {
                deltaText.text = FormatDelta(quote.Delta);
                deltaText.color = quote.Delta > 0 ? riseColor : quote.Delta < 0 ? fallColor : flatColor;
            }

            if (availableText != null) availableText.text = this.supplyMax.ToString("N0");
            if (quantityText != null) quantityText.text = quantity.ToString("N0");

            if (costText != null)
            {
                costText.gameObject.SetActive(showCost);
                if (showCost) costText.text = $"{(long)quantity * quote.Price:N0} G";
            }

            if (quantitySlider != null)
            {
                suppressCallback = true;
                // maxValue를 줄이면 Unity가 value를 자동 클램프하며 콜백을 쏜다. 순서(max → value)와 억제 구간을 유지한다.
                quantitySlider.maxValue = this.supplyMax;
                quantitySlider.value = quantity;
                // allowedMax가 0이어도 잡을 수는 있게 둔다 — 잡아서 "안 올라간다"를 느끼는 것이 이 상한 분리의 요지다.
                quantitySlider.interactable = this.supplyMax > 0;
                suppressCallback = false;
            }

            if (zeroButton != null) zeroButton.interactable = quantity > allowedMin;
            if (maxButton != null) maxButton.interactable = this.allowedMax > 0 && quantity < this.allowedMax;

            RefreshBlockedZone();
        }

        /// <summary>
        /// 자원 한도로 도달할 수 없는 구간을 트랙 오른쪽에 깔아 준다. 핸들이 왜 멈췄는지가 드래그 전에 보여야 한다.
        /// 왼쪽 오버레이는 만들지 않았다(프리팹 변경 없음) — allowedMin > 0이면 도달 불가 구간이
        /// 트랙 왼쪽에도 생기지만, 지금은 오른쪽 blockedZone만 그린다. 진열 하한이 걸리는 프로토타입
        /// 케이스는 드물고(창고가 거의 꽉 찬 상태에서 목표를 크게 내릴 때), 핸들 자체가 멈추므로
        /// 기능은 정상 동작한다 — 시각 피드백만 왼쪽에는 없다.
        /// </summary>
        void RefreshBlockedZone()
        {
            if (blockedZone == null) return;

            bool hasBlocked = supplyMax > 0 && allowedMax < supplyMax;
            blockedZone.gameObject.SetActive(hasBlocked);
            if (!hasBlocked) return;

            var min = blockedZone.anchorMin;
            min.x = (float)allowedMax / supplyMax;
            blockedZone.anchorMin = min;   // anchorMax.x는 프리팹에서 1로 고정
        }

        void OnSliderChanged(float value)
        {
            if (suppressCallback) return;

            int requested = Mathf.RoundToInt(value);
            int clamped = Mathf.Clamp(requested, allowedMin, allowedMax);

            if (clamped != requested && quantitySlider != null)
            {
                // 드래그 중 매 프레임 여기로 들어온다. 핸들을 한도에 붙여 두면 "벽에 닿았다"로 읽힌다.
                suppressCallback = true;
                quantitySlider.value = clamped;
                suppressCallback = false;
            }

            QuantityChanged?.Invoke(Id, clamped);
        }

        void Commit(int quantity)
        {
            QuantityChanged?.Invoke(Id, Mathf.Clamp(quantity, allowedMin, allowedMax));
        }

        static string FormatDelta(int delta)
            => delta > 0 ? $"▲{delta:N0}" : delta < 0 ? $"▼{-delta:N0}" : "—0";
    }
}
