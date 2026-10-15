using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 시장 가격 공시: 재료(매입가) 4줄 + 완제품(판매가) 4줄의 표. 오늘 가격·전일 대비 등락·어제/그제 가격을 보여 준다.
    /// 기록(<c>QuoteHistory</c>)의 인덱스 0 = 오늘, 1 = 어제, 2 = 그제 — 없는 날은 "-".
    /// </summary>
    public sealed class QuotePanel : InfoPanel
    {
        [Serializable]
        public class Row
        {
            public SkinImage icon;
            public TMP_Text itemName;
            public TMP_Text price;
            public SkinImage arrow;
            public TMP_Text delta;
            public TMP_Text previous1;
            public TMP_Text previous2;
        }

        [Tooltip("두 구역 머리줄(재료, 완제품)의 D{n-1} 라벨")]
        [SerializeField] TMP_Text[] previous1Headers;
        [Tooltip("두 구역 머리줄(재료, 완제품)의 D{n-2} 라벨")]
        [SerializeField] TMP_Text[] previous2Headers;
        [Tooltip("재료 4 → 완제품 4")]
        [SerializeField] Row[] rows;

        public override void Refresh(GameSession session, ItemTable items)
        {
            if (session == null) return;
            var history = session.QuoteHistory;
            var days = history.Days;
            if (days.Count == 0) return;

            int today = days[0].Day;
            foreach (var header in previous1Headers) if (header != null) header.text = today - 1 >= 1 ? "D" + (today - 1) : "-";
            foreach (var header in previous2Headers) if (header != null) header.text = today - 2 >= 1 ? "D" + (today - 2) : "-";

            for (int i = 0; i < rows.Length; i++)
            {
                // 시세 스냅샷에는 마석 행도 있지만 패널은 행이 8개(거래 재료 4 + 완제품 4)다 — 마석 행은 단계 5에서 붙인다.
                bool material = i < ShopCatalog.TradeMaterials.Count;
                var id = material ? ShopCatalog.TradeMaterials[i] : ItemIds.Products[i - ShopCatalog.TradeMaterials.Count];
                var row = rows[i];
                var current = days[0].RowOf(id);

                if (row.icon != null) row.icon.SetKey(SkinKeys.Icon(id));
                if (row.itemName != null) row.itemName.text = items != null ? items.DisplayNameOf(id) : id.ToString();
                if (row.price != null) row.price.text = UiText.Gold(current.Price);

                if (row.arrow != null)
                {
                    row.arrow.gameObject.SetActive(current.Delta != 0);
                    if (current.Delta != 0) row.arrow.SetKey(current.Delta > 0 ? SkinKeys.ArrowUp : SkinKeys.ArrowDown);
                }
                if (row.delta != null)
                {
                    row.delta.text = current.Delta == 0 ? "-" : UiText.Signed(current.Delta) + "G";
                    row.delta.color = current.Delta == 0 ? UiColors.Muted : (current.Delta > 0 ? UiColors.Rise : UiColors.Fall);
                }

                if (row.previous1 != null) row.previous1.text = PriceAt(days, 1, id);
                if (row.previous2 != null) row.previous2.text = PriceAt(days, 2, id);
            }
        }

        static string PriceAt(System.Collections.Generic.IReadOnlyList<QuoteBoard> days, int index, ItemId id)
        {
            return index < days.Count ? days[index].RowOf(id).Price + "G" : "-";
        }
    }
}
