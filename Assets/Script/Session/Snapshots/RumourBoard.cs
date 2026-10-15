using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>소문 게시판의 하루치: 그날 아침에 공개된 소문들(소문이 없던 날은 빈 목록).</summary>
    public sealed class RumourDay
    {
        /// <summary>소문이 공개된 날(그 아침의 날짜).</summary>
        public int Day { get; }
        public IReadOnlyList<RumourView> Rumours { get; }
        /// <summary>그 전날 밤 습격이 있었는지. 게시판에는 있다/없다만 올린다(수치는 아침 팝업에서만).</summary>
        public bool RaidOccurred { get; }

        public RumourDay(int day, IReadOnlyList<RumourView> rumours, bool raidOccurred = false)
        {
            RaidOccurred = raidOccurred;
            Day = day;
            Rumours = rumours;
        }
    }

    /// <summary>
    /// 소문 게시판(§6.1-2): 지금까지 공개된 소문의 기록. 오래된 날 → 최근 날 순서이고, 가장 최근 날의 소문만 IsNew다.
    /// 1일차에는 환영 소문(RUM-000) 하루치로 시작하고, 밤이 끝날 때마다 하루치가 늘어난다(조용한 날은 소문 0개짜리 하루치).
    /// 밤 동안에는 아직 공개되지 않은 날이 들어 있지 않다. 소문은 번호와 글만 가지며 사건과의 연결은 어디에도 없다.
    /// </summary>
    public sealed class RumourBoard
    {
        public IReadOnlyList<RumourDay> Days { get; }

        public RumourBoard(IReadOnlyList<RumourDay> days)
        {
            Days = days;
        }
    }
}
