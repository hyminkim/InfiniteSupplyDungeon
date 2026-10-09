using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 시세표 기록(§6.2): 인덱스 0 = 오늘, 1 = 어제, 2 = 그제 — 최대 3일. 1일차에는 오늘 한 장뿐이다.
    /// 밤 동안에는 밤이 오기 전 기록 그대로다(다음 날 시세는 아침에 공개된다).
    /// </summary>
    public sealed class QuoteHistory
    {
        public IReadOnlyList<QuoteBoard> Days { get; }

        public QuoteHistory(IReadOnlyList<QuoteBoard> days)
        {
            Days = days;
        }
    }
}
