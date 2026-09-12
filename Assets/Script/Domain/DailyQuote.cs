using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 품목 1개의 오늘치 공시 정보. 기획서 §4.1 — 가격은 일방 통보되고 상점은 수용만 한다.
    /// 표시는 §5.2에 따라 **가격 + 전일 대비 등락**만 한다. 등락의 원인 수치는 끝까지 공개하지 않는다(§4.3).
    /// </summary>
    public readonly struct ItemQuote
    {
        /// <summary>재료면 매입가, 완제품이면 판매가.</summary>
        public readonly int Price;

        /// <summary>전일 대비 등락. 양수 ▲ / 음수 ▼ / 0 —.</summary>
        public readonly int Delta;

        /// <summary>오늘 시장에 남은 매물. 재료만 의미가 있다(완제품은 0).</summary>
        public readonly int MarketStock;

        public ItemQuote(int price, int delta, int marketStock)
        {
            if (price < 0) throw new ArgumentOutOfRangeException(nameof(price));
            if (marketStock < 0) throw new ArgumentOutOfRangeException(nameof(marketStock));

            Price = price;
            Delta = delta;
            MarketStock = marketStock;
        }
    }

    /// <summary>
    /// 하루치 공시 시세표. ②오전에 결정되어 ③영업 내내 고정된다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    ///
    /// 지금은 임시 드라이버가 하드코딩으로 만들어 주입하지만, 나중에 `MarketModel`이
    /// 전날 전투 결과 · 재고 · 수요를 받아 이 값을 생산하게 된다(기획서 §5.2).
    /// **타입이 먼저 정해져 있으면 그때 UI 코드를 한 줄도 고치지 않아도 된다.**
    /// </summary>
    public readonly struct DailyQuote
    {
        /// <summary>Day 카운터. 리드타임 1턴 감각을 주려면 화면에 떠 있어야 한다(기획서 §4.2).</summary>
        public readonly int Day;

        readonly ItemQuote[] quotes; // ItemId를 인덱스로 쓴다

        public DailyQuote(int day, ItemQuote[] quotes)
        {
            if (day < 0) throw new ArgumentOutOfRangeException(nameof(day));
            if (quotes == null) throw new ArgumentNullException(nameof(quotes));
            if (quotes.Length != ItemIds.Count)
                throw new ArgumentException($"시세표는 {ItemIds.Count}칸이어야 하는데 {quotes.Length}칸이다.", nameof(quotes));

            Day = day;
            this.quotes = quotes;
        }

        public ItemQuote this[ItemId id] => quotes[(int)id];
    }
}
