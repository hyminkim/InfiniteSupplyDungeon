using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>소문 한 줄. 문구 텍스트는 여기 없다 — 뷰가 <see cref="PhraseId"/>로 문구 표를 찾는다.</summary>
    public sealed class RumourView
    {
        /// <summary>길드 정보원(공급 힌트) / 모험가 주점(수요 힌트).</summary>
        public RumourSource Source { get; }
        public int PhraseId { get; }
        /// <summary>오늘 아침 새로 뜬 소문이면 true, 어제 것이면 false(게시판의 "과거 기록" 구역, §6.1-2).</summary>
        public bool IsNew { get; }

        public RumourView(RumourSource source, int phraseId, bool isNew)
        {
            Source = source;
            PhraseId = phraseId;
            IsNew = isNew;
        }
    }

    /// <summary>
    /// 어젯밤 습격의 결과. 소문과 달리 ★정확한 수치를 보여주는 유일한 밤 정보다(§6.1). 창고만 털린다.
    /// 습격이 없었으면 <see cref="Occurred"/>가 false이고 나머지는 비어 있다.
    /// </summary>
    public sealed class RaidReport
    {
        public bool Occurred { get; }
        /// <summary>털린 품목별 수량(0인 품목은 뺀다).</summary>
        public IReadOnlyList<ItemAmount> Losses { get; }
        public int TotalLost { get; }
        /// <summary>이 습격으로 창고가 새로 손상됐는지(이미 손상돼 있었다면 false).</summary>
        public bool WarehouseNewlyDamaged { get; }

        public RaidReport(bool occurred, IReadOnlyList<ItemAmount> losses, int totalLost, bool warehouseNewlyDamaged)
        {
            Occurred = occurred;
            Losses = losses;
            TotalLost = totalLost;
            WarehouseNewlyDamaged = warehouseNewlyDamaged;
        }
    }

    /// <summary>
    /// 아침 화면(§6.1). 전투 정보는 ★<see cref="Grade"/> 한 단어뿐이다 — 위험도·전투력·확률은 어디에도 없다.
    /// 2일차 아침부터 있고, 다음 밤이 끝날 때까지 같은 값이 유지된다(소문 게시판은 언제든 다시 열 수 있다).
    /// </summary>
    public sealed class MorningReport
    {
        public int Day { get; }
        public OutcomeGrade Grade { get; }
        public RaidReport Raid { get; }
        /// <summary>오늘 아침의 새 소문(IsNew = true).</summary>
        public IReadOnlyList<RumourView> Rumours { get; }
        /// <summary>어제 아침의 소문(IsNew = false). 없으면 빈 목록.</summary>
        public IReadOnlyList<RumourView> PreviousRumours { get; }
        /// <summary>방금 끝난 날(어제) 플레이어 매대의 판매 대금. 어제 영업 결과의 합계다.</summary>
        public long YesterdayRevenue { get; }

        public MorningReport(int day, OutcomeGrade grade, RaidReport raid,
            IReadOnlyList<RumourView> rumours, IReadOnlyList<RumourView> previousRumours, long yesterdayRevenue)
        {
            YesterdayRevenue = yesterdayRevenue;
            Day = day;
            Grade = grade;
            Raid = raid;
            Rumours = rumours;
            PreviousRumours = previousRumours;
        }
    }
}
