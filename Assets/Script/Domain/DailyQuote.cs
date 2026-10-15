using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 품목 1개의 오늘치 공시 정보. 명세 v1.1 §3.1(시세 탭) — 가격은 일방 통보되고 상점은 수용만 한다.
    /// 표시는 **가격 + 전일 대비 등락(▲/▼/―)**만 한다. 등락의 원인 수치는 끝까지 공개하지 않는다.
    /// </summary>
    public readonly struct ItemQuote
    {
        /// <summary>원재료면 당일 매입가(CurrentRawPrice, §5.2), 완제품이면 당일 판매가(CurrentProductPrice, §5.4). 해당 없는 칸은 0.</summary>
        public readonly int Price;

        /// <summary>전일 대비 등락 = 오늘 값 - 어제 값. 양수 ▲ / 음수 ▼ / 0 ―. 1일 차(어제 없음)는 0이다.</summary>
        public readonly int Delta;

        /// <summary>오늘 시장에 풀린 원재료 매물(Qty_market = AvailableRawSupply, §5.1). 원재료만 의미가 있다(완제품은 0). 2b에서 채운다.</summary>
        public readonly int MarketStock;

        public ItemQuote(int price, int delta, int marketStock)
        {
            if (price < 0) throw new ArgumentOutOfRangeException(nameof(price));
            if (marketStock < 0) throw new ArgumentOutOfRangeException(nameof(marketStock));

            Price = price;
            Delta = delta;
            MarketStock = marketStock;
        }

        /// <summary>
        /// 전일 값에서 등락을 계산해 만든다. previousPrice가 null이면 비교할 어제가 없는 1일 차이므로 Delta는 0이다
        /// (§2.3: 1일 차 시세는 BasePrice 고정 — '변동'이 아니다).
        /// </summary>
        public static ItemQuote WithPrevious(int price, int? previousPrice, int marketStock)
            => new ItemQuote(price, previousPrice.HasValue ? price - previousPrice.Value : 0, marketStock);
    }

    /// <summary>
    /// 하루치 공시 시세표. ②④(아침)에 확정되어 영업 내내 고정된다(§2.2, §2.4).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    ///
    /// 값은 <see cref="RawPriceModel"/>(원재료)과 <see cref="ProductPriceModel"/>(완제품)이 만들고, 오케스트레이터(2b)가
    /// 전일 시세(PrevProductPrice 등)와 비교해 이 표로 묶는다. 타입은 그대로라 UI 코드는 영향받지 않는다.
    /// </summary>
    public readonly struct DailyQuote
    {
        /// <summary>Day 카운터. 리드타임 1턴 감각을 주려면 화면에 떠 있어야 한다.</summary>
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
