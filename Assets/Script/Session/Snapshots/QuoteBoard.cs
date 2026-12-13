using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>시세표의 한 줄. 가격 + 전일 대비 등락만 있다 — 등락의 원인은 끝까지 공개하지 않는다(§6.2).</summary>
    public readonly struct QuoteRow
    {
        public ItemId Item { get; }
        public bool IsMaterial { get; }
        /// <summary>재료면 매입가, 완제품이면 판매가.</summary>
        public int Price { get; }
        /// <summary>전일 대비. 양수 ▲ / 음수 ▼ / 0 —.</summary>
        public int Delta { get; }
        /// <summary>재료: 오늘 플레이어가 길드에서 더 살 수 있는 수량. 완제품: 0.</summary>
        public int AvailableToBuy { get; }
        /// <summary>오늘 시세에 이미 반영된 사건 효과가 이 품목을 대상으로 삼았는가(표식만 — 기간·배율·사건 ID는 담지 않는다).</summary>
        public bool EventAffected { get; }

        public QuoteRow(ItemId item, bool isMaterial, int price, int delta, int availableToBuy, bool eventAffected = false)
        {
            EventAffected = eventAffected;
            Item = item;
            IsMaterial = isMaterial;
            Price = price;
            Delta = delta;
            AvailableToBuy = availableToBuy;
        }
    }

    /// <summary>오늘의 시세표(§6.2). 행은 재료 → 완제품 순서(<see cref="ItemIds.Materials"/>, <see cref="ItemIds.Products"/>).</summary>
    public sealed class QuoteBoard
    {
        public int Day { get; }
        public IReadOnlyList<QuoteRow> Rows { get; }

        public QuoteBoard(int day, IReadOnlyList<QuoteRow> rows)
        {
            Day = day;
            Rows = rows;
        }

        /// <summary>품목으로 행을 찾는다. 8개 품목 모두 행이 있다.</summary>
        public QuoteRow RowOf(ItemId item)
        {
            for (int i = 0; i < Rows.Count; i++)
                if (Rows[i].Item == item) return Rows[i];
            throw new ArgumentException($"{item}은(는) 시세표에 없다.", nameof(item));
        }
    }
}
