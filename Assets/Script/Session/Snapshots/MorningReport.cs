using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 소문 한 줄(길드 게시판에 붙은 쪽지). 플레이어가 보는 것은 번호와 글뿐이다 — 어떤 사건이 일어났는지, 어느 소문이 어느 사건을 가리키는지
    /// (사건 ID·연결 ID·소문 종류)는 담지 않는다. 자리표시자({마을 이름}, {가게 이름})는 이미 채워진 글이다.
    /// </summary>
    public sealed class RumourView
    {
        /// <summary>소문 번호(예: "RUM-007"). 같은 소문을 구분하는 용도일 뿐 사건과 이어지지 않는다.</summary>
        public string Id { get; }
        /// <summary>게시판에 오르는 글. 자리표시자는 이미 플레이어 이름으로 치환돼 있다.</summary>
        public string Text { get; }
        /// <summary>가장 최근 날에 공개된 소문이면 true, 지난 날 것이면 false(게시판의 "과거 기록" 구역, §6.1-2).</summary>
        public bool IsNew { get; }

        public RumourView(string id, string text, bool isNew)
        {
            Id = id;
            Text = text;
            IsNew = isNew;
        }
    }

    /// <summary>
    /// 어젯밤 습격의 결과. 소문과 달리 ★정확한 수치를 보여주는 유일한 밤 정보다(§6.1). 창고와 매대가 털린다(작업장은 안전).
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
        /// <summary>습격 직후 자동으로 낸 수리비(G). 습격이 없었거나 못 냈으면 0.</summary>
        public long RepairPaid { get; }
        /// <summary>수리비를 못 내 패배했는가(창고는 손상된 채 남는다).</summary>
        public bool Defeated { get; }

        public RaidReport(bool occurred, IReadOnlyList<ItemAmount> losses, int totalLost, bool warehouseNewlyDamaged,
            long repairPaid = 0, bool defeated = false)
        {
            RepairPaid = repairPaid;
            Defeated = defeated;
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
        /// <summary>선물 알림(레버리지 만기 결과, 오늘 만기인 리버스, 선택 대기). 없으면 비어 있는 알림.</summary>
        public FuturesMorningNotice Futures { get; }
        /// <summary>어젯밤 던전을 공략했는가(새 던전이 열렸다).</summary>
        public bool DungeonCleared { get; }
        /// <summary>지금 던전의 번호(밤이 끝난 뒤, 1부터).</summary>
        public int DungeonNumber { get; }
        /// <summary>지금 던전의 기한까지 남은 날(0이면 오늘이 마지막 날).</summary>
        public int DaysLeft { get; }
        /// <summary>어젯밤으로 게임이 끝났다면 그 사유. 아니면 None. None이 아니면 이어서 할 수 있는 것이 없다.</summary>
        public DefeatReason Defeat { get; }
        /// <summary>어젯밤 원정에서 파손된 철검·가죽 갑옷 수.</summary>
        public int WeaponsBroken { get; }
        public int ArmorsBroken { get; }

        public MorningReport(int day, OutcomeGrade grade, RaidReport raid,
            IReadOnlyList<RumourView> rumours, IReadOnlyList<RumourView> previousRumours, long yesterdayRevenue,
            FuturesMorningNotice futures = null, bool dungeonCleared = false, int dungeonNumber = 1, int daysLeft = 0,
            DefeatReason defeat = DefeatReason.None, int weaponsBroken = 0, int armorsBroken = 0)
        {
            WeaponsBroken = weaponsBroken;
            ArmorsBroken = armorsBroken;
            DungeonCleared = dungeonCleared;
            DungeonNumber = dungeonNumber;
            DaysLeft = daysLeft;
            Defeat = defeat;
            YesterdayRevenue = yesterdayRevenue;
            Futures = futures ?? new FuturesMorningNotice(new FuturesSettlementView[0], new FuturesReverseDue[0], new FuturesChoiceView[0]);
            Day = day;
            Grade = grade;
            Raid = raid;
            Rumours = rumours;
            PreviousRumours = previousRumours;
        }
    }
}
