using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 오늘의 시세: 재료(매입가) 5줄(마석은 마지막) + 완제품(판매가) 4줄의 표. 마석은 거래 탭에서는 숨기지만 길드 환전가가 경제의 일부라 여기엔 보인다. 오늘 가격·전일 대비 등락·어제/그제 가격을 보여 준다.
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
        /// <summary>시세 공시에 올리는 재료 — 거래 탭(<see cref="ShopCatalog.TradeMaterials"/>)과 달리 마석까지 전부.</summary>
        public static System.Collections.Generic.IReadOnlyList<ItemId> QuotedMaterials => ItemIds.Materials;

        /// <summary>표의 총 행 수 = 시세 공시 재료 + 완제품.</summary>
        public static int RowCount => ItemIds.Materials.Length + ItemIds.Products.Length;

        [Tooltip("시세 표 틀(튜토리얼 하이라이트용)")]
        [SerializeField] RectTransform tableRect;
        public RectTransform TableRect => tableRect;

        [Tooltip("재료 5(마석 마지막) → 완제품 4")]
        [SerializeField] Row[] rows;

        public override void Refresh(GameSession session, ItemTable items)
        {
            if (session == null) return;
            var history = session.QuoteHistory;
            var days = history.Days;
            if (days.Count == 0) return;

            int today = days[0].Day;
            foreach (var header in previous1Headers) if (header != null) header.text = today - 1 >= 1 ? "1일 전" : "-";
            foreach (var header in previous2Headers) if (header != null) header.text = today - 2 >= 1 ? "2일 전" : "-";

            for (int i = 0; i < rows.Length; i++)
            {
                bool material = i < QuotedMaterials.Count;
                var id = material ? QuotedMaterials[i] : ItemIds.Products[i - QuotedMaterials.Count];
                var row = rows[i];
                var current = days[0].RowOf(id);

                if (row.icon != null) row.icon.SetKey(SkinKeys.Icon(id));
                if (row.itemName != null) row.itemName.text = items != null ? items.DisplayNameOf(id) : id.ToString();
                if (row.price != null) row.price.text = UiText.GoldSpaced(current.Price);

                // 화살표는 글자(▲/▼)로 쓴다: 아이콘 스프라이트는 색이 고정이라 내림이 초록으로 보였다(UI점검 §2.2).
                if (row.arrow != null) row.arrow.gameObject.SetActive(false);
                if (row.delta != null)
                {
                    // 등락은 부호 없이 화살표(▲▼ 아이콘) + 크기만. 오름 빨강 / 내림 파랑(UI점검 §2.2).
                    row.delta.text = current.Delta == 0 ? "-" : (current.Delta > 0 ? "▲" : "▼") + UiText.GoldSpaced(System.Math.Abs((long)current.Delta));
                    row.delta.color = current.Delta == 0 ? UiType.LabelColor.dark : (current.Delta > 0 ? UiColors.PriceUp : UiColors.PriceDown);
                }

                if (row.previous1 != null) row.previous1.text = PriceAt(days, 1, id);
                if (row.previous2 != null) row.previous2.text = PriceAt(days, 2, id);
            }
        }

        static string PriceAt(System.Collections.Generic.IReadOnlyList<QuoteBoard> days, int index, ItemId id)
        {
            return index < days.Count ? UiText.GoldSpaced(days[index].RowOf(id).Price) : "-";
        }
    }
}
