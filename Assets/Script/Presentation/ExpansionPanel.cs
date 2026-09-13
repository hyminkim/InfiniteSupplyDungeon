using System;
using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>구역 하나(창고/매대/공방)의 UI 묶음.</summary>
    [Serializable]
    class ExpansionRow
    {
        public TMP_Text capacityText;
        public TMP_Text costText;
        public Button button;
    }

    /// <summary>
    /// 창고·매대·공방 3대 수용량을 확장하는 패널. 기획서 §6 성장 시스템.
    ///
    /// 이 패널은 ShopState를 직접 바꾸지 않는다 — 확장 실행은 ③영업 페이즈(App)가 한다.
    /// TradePanel과 같은 규칙이다. 또 `availableGold`를 인자로 받는 이유: 확정 전 주문이
    /// 이미 쓸 예정인 돈을 빼고 남은 금액이라, 패널이 `shop.Gold`를 직접 보면 "살 수 있다"고
    /// 그려놓고 확정이 막히는 상태가 생긴다.
    /// </summary>
    public class ExpansionPanel : MonoBehaviour
    {
        [Header("창고")]
        [SerializeField] ExpansionRow storageRow;

        [Header("매대")]
        [SerializeField] ExpansionRow stallRow;

        [Header("공방")]
        [SerializeField] ExpansionRow workshopRow;

        /// <summary>버튼을 눌러 확장을 요청했다. 실행은 드라이버(App)의 몫이다.</summary>
        public event Action<ExpansionZone> ExpandRequested;

        ShopState shop;
        ExpansionCostTable costs;
        bool initialized;

        // 참조 누락은 한 줄로 모아서 한 번만 경고한다 — 행마다 따로 짖으면 콘솔이 같은 사고로 9줄 찬다(UIManager와 같은 규칙).
        void Awake()
        {
            var missing = new System.Text.StringBuilder();
            AppendMissing(missing, storageRow, "창고");
            AppendMissing(missing, stallRow, "매대");
            AppendMissing(missing, workshopRow, "공방");

            if (missing.Length > 0)
                Debug.LogWarning($"[{name}] 확장 패널 참조가 비어 있다 —{missing}", this);
        }

        void AppendMissing(System.Text.StringBuilder sb, ExpansionRow row, string label)
        {
            if (row == null) { sb.Append($" {label}행 없음"); return; }
            if (row.capacityText == null) sb.Append($" {label}.capacityText");
            if (row.costText == null) sb.Append($" {label}.costText");
            if (row.button == null) sb.Append($" {label}.button");
        }

        /// <summary>드라이버가 하루 시작 시 1회 호출한다. 버튼 구독은 여기서 한 번만 건다.</summary>
        public void Initialize(ShopState shopState, ExpansionCostTable costTable)
        {
            shop = shopState ?? throw new ArgumentNullException(nameof(shopState));
            costs = costTable; // null 허용 — CostCurve가 안 붙어 있으면 확장 기능만 비활성화된다.

            if (initialized) return; // 중복 Initialize에서 이벤트가 두 번 구독되지 않게 한다.

            if (storageRow?.button != null) storageRow.button.onClick.AddListener(OnStorageClicked);
            if (stallRow?.button != null) stallRow.button.onClick.AddListener(OnStallClicked);
            if (workshopRow?.button != null) workshopRow.button.onClick.AddListener(OnWorkshopClicked);

            initialized = true;
        }

        void OnStorageClicked() => ExpandRequested?.Invoke(ExpansionZone.Storage);
        void OnStallClicked() => ExpandRequested?.Invoke(ExpansionZone.Stall);
        void OnWorkshopClicked() => ExpandRequested?.Invoke(ExpansionZone.Workshop);

        /// <summary>주문이나 시세가 바뀔 때마다 드라이버가 호출한다.</summary>
        /// <param name="availableGold">확정 전 주문이 쓸 돈까지 뺀 뒤 남는 소지금(Preview.GoldAfter).</param>
        public void Refresh(long availableGold)
        {
            if (!initialized) return;

            RefreshRow(storageRow, ExpansionZone.Storage, availableGold);
            RefreshRow(stallRow, ExpansionZone.Stall, availableGold);
            RefreshRow(workshopRow, ExpansionZone.Workshop, availableGold);
        }

        void RefreshRow(ExpansionRow row, ExpansionZone zone, long availableGold)
        {
            if (row == null) return;

            int capacity = shop.CapacityOf(zone);
            if (row.capacityText != null) row.capacityText.text = $"{capacity}칸";

            if (costs == null)
            {
                if (row.costText != null) row.costText.text = "—";
                if (row.button != null) row.button.interactable = false;
                return;
            }

            int step = costs.StepOf(zone);
            int cost = costs.NextCostOf(zone, capacity);

            if (row.costText != null) row.costText.text = $"+{step} / {cost:N0} G";
            if (row.button != null) row.button.interactable = availableGold >= cost;
        }

        void OnDestroy()
        {
            if (!initialized) return;

            if (storageRow?.button != null) storageRow.button.onClick.RemoveListener(OnStorageClicked);
            if (stallRow?.button != null) stallRow.button.onClick.RemoveListener(OnStallClicked);
            if (workshopRow?.button != null) workshopRow.button.onClick.RemoveListener(OnWorkshopClicked);
        }
    }
}
