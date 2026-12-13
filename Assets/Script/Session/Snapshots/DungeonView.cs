namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 던전 노르마 표시(던전 노르마 문서 §6): 체력 막대와 D-day뿐이다. ★ 체력 수치·위험도는 담지 않는다 —
    /// 플레이어는 "얼마나 남았는지"의 비율과 기한만 본다(위험도는 <see cref="DebugSnapshot"/>에만 있다).
    /// 불변 스냅샷이고 밤 동안은 밤이 오기 전 모습이다.
    /// </summary>
    public sealed class DungeonView
    {
        /// <summary>남은 체력 비율(0..1, 현재 체력 / 최대 체력). 0이면 공략 완료 직후다.</summary>
        public float HpRatio { get; }
        /// <summary>기한까지 남은 날. 0이면 오늘이 기한 마지막 날(D-Day)이다.</summary>
        public int DaysLeft { get; }
        /// <summary>던전 번호(1부터).</summary>
        public int DungeonNumber { get; }

        /// <summary>던전 기한(일). SimulationParameters.DungeonDeadlineDays.</summary>
        public int DeadlineDays { get; }
        /// <summary>이 던전의 며칠째인가(1부터).</summary>
        public int DayInDungeon { get; }

        public DungeonView(float hpRatio, int daysLeft, int dungeonNumber, int deadlineDays = 0, int dayInDungeon = 0)
        {
            DeadlineDays = deadlineDays;
            DayInDungeon = dayInDungeon;
            HpRatio = hpRatio < 0f ? 0f : hpRatio > 1f ? 1f : hpRatio;
            DaysLeft = daysLeft;
            DungeonNumber = dungeonNumber;
        }
    }
}
