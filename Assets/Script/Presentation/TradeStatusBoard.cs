using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// ③영업 화면 오른쪽의 작은 읽기 전용 보드. 지금 어느 거래 패널이 떠 있는지에 따라
    /// 창고 재고(매입) · 매대 현황(진열) · 창고 + 매대 합계(가공)를 품목별로 보여준다.
    ///
    /// Presentation 계층 — 입력 이벤트가 없는 읽기 전용 보드다(<see cref="PriceBoard"/>와 같은 성격).
    /// 값은 확정 전 주문까지 반영한 뒤 상태다 — <see cref="ShopState.ProjectedStockOf"/>와
    /// <see cref="ShopState.ProjectedOnHandOf"/>를 그대로 읽는다.
    /// </summary>
    public class TradeStatusBoard : MonoBehaviour
    {
        [Header("데이터")]
        [SerializeField] ItemTable itemTable;

        [Header("행 생성")]
        [SerializeField] StatusRowView rowPrefab;
        [SerializeField] Transform rowParent;

        [Header("헤더")]
        [SerializeField] TMP_Text titleText;

        ShopState shop;
        PlayerOrder order;
        TradeMode mode;
        bool initialized;

        readonly List<StatusRowView> rows = new();
        // 세 모드 모두 품목별 행을 쓰므로(Buy/Craft는 6행, Display는 3행) 비어 있는 경우가 없다.
        readonly List<ItemId> rowItems = new();

        /// <summary>드라이버가 게임 시작 시 1회 호출한다. 모드가 아직 없으므로 행은 만들지 않는다 — SetMode가 만든다.</summary>
        public void Initialize(ShopState shopState, PlayerOrder playerOrder)
        {
            shop = shopState ?? throw new ArgumentNullException(nameof(shopState));
            order = playerOrder ?? throw new ArgumentNullException(nameof(playerOrder));
            initialized = true;
        }

        /// <summary>드롭다운으로 패널이 바뀔 때 드라이버가 호출한다.</summary>
        public void SetMode(TradeMode newMode)
        {
            if (newMode == mode && rows.Count > 0) return;
            mode = newMode;

            foreach (var row in rows)
            {
                if (row != null) Destroy(row.gameObject);
            }
            rows.Clear();
            rowItems.Clear();

            if (rowPrefab == null || rowParent == null)
            {
                Debug.LogError($"[{name}] rowPrefab / rowParent가 연결되지 않았다.", this);
                return;
            }

            switch (mode)
            {
                case TradeMode.Buy:
                    if (titleText != null) titleText.text = "창고 재고";
                    foreach (var id in ItemIds.Materials) BuildRow(id, ItemLabels.Of(itemTable, id));
                    foreach (var id in ItemIds.Products) BuildRow(id, ItemLabels.Of(itemTable, id));
                    break;

                case TradeMode.Display:
                    if (titleText != null) titleText.text = "매대 현황";
                    foreach (var id in ItemIds.Products) BuildRow(id, ItemLabels.Of(itemTable, id));
                    break;

                case TradeMode.Craft:
                    if (titleText != null) titleText.text = "창고 + 매대";
                    foreach (var id in ItemIds.Materials) BuildRow(id, ItemLabels.Of(itemTable, id));
                    foreach (var id in ItemIds.Products) BuildRow(id, ItemLabels.Of(itemTable, id));
                    break;
            }

            Refresh();
        }

        void BuildRow(ItemId id, string label)
        {
            // worldPositionStays: false — 2인자 오버로드는 월드 스케일을 보존하느라 부모가 확대돼
            // 있으면 행의 로컬 스케일을 그만큼 깎는다(보드가 2.4배라 글자가 0.42배로 그려졌다).
            var row = Instantiate(rowPrefab, rowParent, false);
            row.name = $"StatusRow_{id}";
            row.Bind(label);
            rows.Add(row);
            rowItems.Add(id);
        }

        /// <summary>주문이나 시세가 바뀔 때마다 드라이버가 호출한다.</summary>
        public void Refresh()
        {
            if (!initialized || rows.Count == 0) return;

            switch (mode)
            {
                case TradeMode.Buy:
                    for (int i = 0; i < rows.Count; i++)
                        rows[i].SetValue(shop.ProjectedStockOf(rowItems[i], order).ToString("N0"));
                    break;

                case TradeMode.Display:
                    // 진열 목표가 곧 확정 후 매대 수량이다.
                    for (int i = 0; i < rows.Count; i++)
                        rows[i].SetValue(order.DisplayOf(rowItems[i]).ToString("N0"));
                    break;

                case TradeMode.Craft:
                    for (int i = 0; i < rows.Count; i++)
                        rows[i].SetValue(shop.ProjectedOnHandOf(rowItems[i], order).ToString("N0"));
                    break;
            }
        }
    }
}
