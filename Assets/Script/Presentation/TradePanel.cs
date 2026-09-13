using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>매입 패널인지 진열 패널인지. 둘은 같은 ③영업 단계의 결정이고 창고를 같이 잡아먹는다.</summary>
    public enum TradeMode
    {
        /// <summary>01 BUY — 재료를 사서 창고에 넣는다.</summary>
        Buy,
        /// <summary>03 SELL — 완제품을 창고에서 매대로 올린다. 실제 판매는 ④저녁에 일어난다.</summary>
        Display,
    }

    /// <summary>
    /// 품목 행을 늘어놓고 슬라이더 입력을 <see cref="PlayerOrder"/>에 모으는 패널. 기획서 §8 04번 화면.
    ///
    /// Presentation 계층 — 규칙 방향을 지킨다.
    ///   · 입력: UI가 도메인 메서드를 **호출**한다 (MaxBuyable / Preview)
    ///   · 출력: <see cref="OrderChanged"/> 이벤트를 발행하고, 드라이버가 구독해서 다시 그린다
    /// **`ShopState`를 직접 변경하지 않는다.** 확정은 드라이버가 `ShopState.Apply`로 한 번만 한다.
    ///
    /// 매입/진열을 상속 대신 <see cref="TradeMode"/> 분기로 처리한다. 실제로 다른 곳이 4군데뿐이고,
    /// 프로토타입 단계에서 클래스 2개를 만드는 것보다 지우기 쉽다.
    /// </summary>
    public class TradePanel : MonoBehaviour
    {
        [Header("모드")]
        [SerializeField] TradeMode mode = TradeMode.Buy;

        [Header("데이터")]
        [SerializeField] ItemTable itemTable;

        [Header("행 생성")]
        [Tooltip("ItemRowView가 붙은 프리팹. 씬에 행을 미리 깔아두지 말고 여기서 런타임 생성한다.")]
        [SerializeField] ItemRowView rowPrefab;
        [Tooltip("VerticalLayoutGroup + ContentSizeFitter가 붙은 Content 오브젝트")]
        [SerializeField] Transform rowParent;

        [Header("헤더 (이 패널이 직접 갱신한다)")]
        [SerializeField] TMP_Text headerGoldText;
        [SerializeField] TMP_Text headerCapacityText;   // "남은칸 / 총칸" — 매입은 창고, 진열은 매대

        [Header("푸터 합계")]
        [SerializeField] TMP_Text totalQuantityText;
        [SerializeField] TMP_Text totalGoldText;
        [SerializeField] TMP_Text capacityText;   // 매입: 창고 여유 / 진열: 매대 여유

        [Header("경고")]
        [SerializeField] Color warningColor = new Color(0.85f, 0.2f, 0.2f);
        Color normalCapacityColor;
        Color normalHeaderCapacityColor;

        /// <summary>슬라이더가 움직여서 주문이 바뀌었다. 드라이버가 전 패널을 다시 그리게 한다.</summary>
        public event Action OrderChanged;

        readonly List<ItemRowView> rows = new();

        ShopState shop;
        PlayerOrder order;
        DailyQuote quote;
        bool initialized;

        ItemId[] TargetItems => mode == TradeMode.Buy ? ItemIds.Materials : ItemIds.Products;

        /// <summary>드라이버가 게임 시작 시 1회 호출한다. 행을 만들고 품목을 묶는다.</summary>
        public void Initialize(ShopState shopState, PlayerOrder playerOrder)
        {
            shop = shopState ?? throw new ArgumentNullException(nameof(shopState));
            order = playerOrder ?? throw new ArgumentNullException(nameof(playerOrder));

            if (capacityText != null) normalCapacityColor = capacityText.color;
            if (headerCapacityText != null) normalHeaderCapacityColor = headerCapacityText.color;

            BuildRows();
            initialized = true;
        }

        /// <summary>②오전 공시가 갱신. 하루에 1회.</summary>
        public void SetQuote(DailyQuote dailyQuote)
        {
            quote = dailyQuote;
        }

        void BuildRows()
        {
            foreach (var row in rows)
            {
                if (row == null) continue;
                row.QuantityChanged -= OnRowQuantityChanged;
                Destroy(row.gameObject);
            }
            rows.Clear();

            if (rowPrefab == null || rowParent == null)
            {
                Debug.LogError($"[{name}] rowPrefab / rowParent가 연결되지 않았다.", this);
                return;
            }

            foreach (var id in TargetItems)
            {
                var row = Instantiate(rowPrefab, rowParent);
                row.name = $"Row_{id}";
                row.Bind(id, GetDefinition(id));
                row.QuantityChanged += OnRowQuantityChanged;
                rows.Add(row);
            }
        }

        ItemDefinition GetDefinition(ItemId id)
        {
            if (itemTable == null) return null;

            try
            {
                return itemTable.Get(id);
            }
            catch (KeyNotFoundException)
            {
                // 테이블이 덜 채워져 있어도 화면은 떠야 한다. ItemRowView가 enum 이름으로 대체한다.
                Debug.LogWarning($"[{name}] ItemTable에 {id} 정의가 없다.", this);
                return null;
            }
        }

        void OnRowQuantityChanged(ItemId id, int quantity)
        {
            if (mode == TradeMode.Buy) order.SetBuy(id, quantity);
            else order.SetDisplay(id, quantity);

            OrderChanged?.Invoke();
        }

        /// <summary>주문이나 시세가 바뀔 때마다 드라이버가 호출한다.</summary>
        public void Refresh()
        {
            if (!initialized) return;

            foreach (var row in rows)
            {
                var id = row.Id;

                // 상한 두 개 모두 도메인/시세에서 온 값을 쓴다. UI가 다시 계산하면 규칙이 두 곳에 생긴다.
                // 트랙 길이 = 물리 상한. 하루 동안 고정이라 다른 품목을 올려도 눈금이 변하지 않는다(기획서 §8).
                int supplyMax = mode == TradeMode.Buy
                    ? quote[id].MarketStock                                  // 오늘 시장에 남은 매물
                    : shop.StockOf(id) + shop.DisplayedOf(id);               // 창고 + 이미 매대에 올라간 몫 (목표 수량의 사정권)

                // 핸들이 멈추는 지점 = 자원 상한. 소지금·창고·매대를 다른 품목과 나눠 쓴 뒤 남은 몫.
                int allowedMax = mode == TradeMode.Buy
                    ? shop.MaxBuyable(id, order, quote)
                    : shop.MaxDisplayable(id, order);
                int allowedMin = mode == TradeMode.Buy ? 0 : shop.MinDisplayable(id, order);

                int quantity = mode == TradeMode.Buy ? order.BuyOf(id) : order.DisplayOf(id);

                row.Refresh(quote[id], supplyMax, allowedMin, allowedMax, quantity, showCost: true);
            }

            RefreshFooter();
        }

        void RefreshFooter()
        {
            var preview = shop.Preview(order, quote);

            if (mode == TradeMode.Buy)
            {
                SetText(totalQuantityText, $"{preview.TotalBuyQuantity:N0}");
                SetText(totalGoldText, FormatSigned(preview.TotalBuyCost, '-'));
                // 창고 여유는 매입과 진열을 상계한 값이다 — 진열하면 창고가 비므로.
                SetCapacity(preview.StorageFreeAfter, preview.IsStorageOver || !preview.IsAffordable);
                SetHeader(preview.GoldAfter, preview.StorageFreeAfter, preview.StorageCapacity, preview.IsStorageOver);
            }
            else
            {
                SetText(totalQuantityText, $"{preview.TotalDisplayTarget:N0}");
                SetText(totalGoldText, FormatSigned(order.DisplayedValue(quote), '+')); // 전량 판매 시 매출(보장 아님)
                SetCapacity(preview.StallFreeAfter, preview.IsStallOver);
                SetHeader(preview.GoldAfter, preview.StallFreeAfter, preview.StallCapacity, preview.IsStallOver);
            }
        }

        void SetCapacity(int free, bool isOver)
        {
            if (capacityText == null) return;

            capacityText.text = $"{free:N0}";
            // 기획서 §4.2 "창고가 좁다" — 넘기는 순간 눈에 띄어야 긴장이 성립한다.
            capacityText.color = isOver ? warningColor : normalCapacityColor;
        }

        /// <summary>헤더의 소지금 / 여유칸 표시. 매입은 창고, 진열은 매대 기준.</summary>
        void SetHeader(long goldAfter, int free, int capacity, bool isOver)
        {
            SetText(headerGoldText, $"{goldAfter:N0} G");

            if (headerCapacityText == null) return;

            headerCapacityText.text = $"{free:N0} / {capacity:N0}";
            headerCapacityText.color = isOver ? warningColor : normalHeaderCapacityColor;
        }

        static void SetText(TMP_Text target, string value)
        {
            if (target != null) target.text = value;
        }

        /// <summary>비용/매출이 0일 때는 부호 없이 "0 G"로 표시한다 ("-0 G" / "+0 G" 방지).</summary>
        static string FormatSigned(long amount, char sign)
        {
            return amount == 0 ? "0 G" : $"{sign}{amount:N0} G";
        }
    }
}
