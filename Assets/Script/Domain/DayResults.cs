using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 영업(결산) 한 번의 결과 리포트 — <see cref="EconomySimulation.OpenBusiness"/>가 돌려주고 <see cref="EconomySimulation.LastBusiness"/>에 남는다.
    /// 영수증·결산 팝업이 읽는다. 순서 ⑦(모험가 구매)과 ⑧(가공품 입고·유지비)의 산출물을 한곳에 묶었다(명세 v1.1 §5.6, §5.7).
    /// 길드 쪽 수치(<see cref="MarketClearingResult.SoldGuild"/> 등)는 내부 검증·시뮬레이션용이다 — 플레이어 UI/스냅샷으로 내보내지 않는다(§4.3.2 정보 은닉).
    /// </summary>
    public sealed class BusinessResult
    {
        /// <summary>영업을 한 날의 일차.</summary>
        public readonly int Day;
        /// <summary>⑦ 모험가 구매 정산 결과(수요·실효 수요·소화율·판매량·대금·ProductCR).</summary>
        public readonly MarketClearingResult Market;
        /// <summary>⑧ 플레이어 공방의 가공품 입고 결과(입고 수량과 입고 후 창고 과적).</summary>
        public readonly CraftResult PlayerCrafted;
        /// <summary>⑧ 길드 공방의 오늘 가공 산출(완제품 칸). 플레이어에게 비공개.</summary>
        public readonly ItemTally GuildCrafted;
        /// <summary>⑧ 실제로 낸 창고 유지비(시스템으로 소멸한 통화).</summary>
        public readonly long MaintPaid;
        /// <summary>⑧ 소지금이 모자라 못 낸 유지비(빚은 없다, §5.7-3).</summary>
        public readonly long MaintUnpaid;

        public BusinessResult(int day, MarketClearingResult market, CraftResult playerCrafted, ItemTally guildCrafted,
            long maintPaid, long maintUnpaid)
        {
            Day = day;
            Market = market;
            PlayerCrafted = playerCrafted;
            GuildCrafted = guildCrafted;
            MaintPaid = maintPaid;
            MaintUnpaid = maintUnpaid;
        }

        /// <summary>플레이어가 매대 판매로 번 금액.</summary>
        public long PlayerRevenue => Market.PlayerRevenue;
    }

    /// <summary>
    /// 하룻밤(순서 ⑩~⑪)의 결과 리포트 — <see cref="EconomySimulation.EndDay"/>가 돌려주고 <see cref="EconomySimulation.LastNight"/>에 남는다.
    /// 아침 결과 팝업(원정 결과 → 습격)이 읽는다. 첫 밤 전에는 <c>default</c>(Day == 0)다.
    /// </summary>
    public readonly struct NightResult
    {
        /// <summary>원정을 수행한 날의 일차(Day++ 이전 값).</summary>
        public readonly int Day;
        public readonly OutcomeGrade Grade;
        /// <summary>x — 도달 심도(m).</summary>
        public readonly double Depth;
        /// <summary>p — 진격률.</summary>
        public readonly double Progress;
        /// <summary>원정 종료 턴.</summary>
        public readonly int Turns;
        /// <summary>원정 중 복용한 포션 수.</summary>
        public readonly int PotionsUsed;
        public readonly int WeaponsBroken;
        public readonly int ArmorsBroken;
        /// <summary>이 밤에 습격이 발동했는가. 이미 손상된 빈 창고라 털린 것이 없어도 true일 수 있다.</summary>
        public readonly bool Raided;
        /// <summary>습격 피해. 습격이 없었으면 <c>default</c>(<see cref="RaidLoss.IsQuiet"/>).</summary>
        public readonly RaidLoss Raid;
        /// <summary>N(t+1) − N(t): 성공·대성공이면 +0.5, 실패면 0.</summary>
        public readonly double PopulationDelta;
        /// <summary>D_t — 이 원정에 쓰인 위험도(갱신 전).</summary>
        public readonly double DangerBefore;
        /// <summary>밤이 끝난 뒤 던전의 위험도. 위험도는 던전을 공략했을 때만 바뀌므로 공략한 밤에만 DangerBefore와 다르다.</summary>
        public readonly double DangerAfter;
        /// <summary>S_0 — 포션 복용 전 시작 기력(연출용).</summary>
        public readonly double StartStamina;
        /// <summary>S_max — 기력 상한(연출용).</summary>
        public readonly double MaxStamina;
        /// <summary>D_target — 목표 심도(연출용).</summary>
        public readonly double TargetDepth;
        /// <summary>턴별 기록(연출용). default NightResult에서는 null.</summary>
        public readonly IReadOnlyList<ExpeditionTurn> TurnLog;
        /// <summary>습격 직후 자동으로 낸 수리비(소멸한 통화). 습격이 없었거나 돈이 모자라 못 냈으면 0.</summary>
        public readonly long RepairPaid;
        /// <summary>습격을 맞았는데 수리비를 못 내 패배했는가(창고는 손상된 채 남는다).</summary>
        public readonly bool Defeated;
        /// <summary>원정 전 던전 남은 체력.</summary>
        public readonly double HpBefore;
        /// <summary>원정 후 던전 남은 체력. 공략했으면 0(다음 던전을 열기 전 값).</summary>
        public readonly double HpAfter;
        /// <summary>싸운 던전의 최대 체력.</summary>
        public readonly double MaxHp;
        /// <summary>이 밤에 던전 체력에 입힌 피해.</summary>
        public readonly double HpDamage;
        /// <summary>싸운 던전의 번호(1부터).</summary>
        public readonly int DungeonNumber;
        /// <summary>싸운 던전의 며칠째였는가(1부터).</summary>
        public readonly int DayInDungeon;
        /// <summary>이 밤에 던전을 공략했는가(다음 날 새 던전이 열렸다).</summary>
        public readonly bool Cleared;
        /// <summary>이 밤으로 게임이 끝났다면 그 사유. 아니면 None.</summary>
        public readonly DefeatReason Defeat;

        public NightResult(int day, OutcomeGrade grade, double depth, double progress, int turns, int potionsUsed,
            int weaponsBroken, int armorsBroken, bool raided, RaidLoss raid, double populationDelta, double dangerBefore, double dangerAfter,
            double startStamina, double maxStamina, double targetDepth, IReadOnlyList<ExpeditionTurn> turnLog,
            long repairPaid = 0, bool defeated = false,
            double hpBefore = 0, double hpAfter = 0, double maxHp = 0, double hpDamage = 0, int dungeonNumber = 0, int dayInDungeon = 0,
            bool cleared = false, DefeatReason defeat = DefeatReason.None)
        {
            HpBefore = hpBefore;
            HpAfter = hpAfter;
            MaxHp = maxHp;
            HpDamage = hpDamage;
            DungeonNumber = dungeonNumber;
            DayInDungeon = dayInDungeon;
            Cleared = cleared;
            Defeat = defeat;
            RepairPaid = repairPaid;
            Defeated = defeated;
            Day = day;
            Grade = grade;
            Depth = depth;
            Progress = progress;
            Turns = turns;
            PotionsUsed = potionsUsed;
            WeaponsBroken = weaponsBroken;
            ArmorsBroken = armorsBroken;
            Raided = raided;
            Raid = raid;
            PopulationDelta = populationDelta;
            DangerBefore = dangerBefore;
            DangerAfter = dangerAfter;
            StartStamina = startStamina;
            MaxStamina = maxStamina;
            TargetDepth = targetDepth;
            TurnLog = turnLog;
        }
    }
}
