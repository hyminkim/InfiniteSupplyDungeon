using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// ★ 개발·밸런싱 전용. 출시 UI가 읽어서는 안 된다 — 정보 비대칭이 이 게임의 기둥이라(명세 v1.1 §4.3.2 IsGuildStockHidden 등)
    /// 위험도·모험가 인구/자금·길드 금고/재고/이월 물량·소화율은 플레이어에게 끝까지 감춘다. 일반 스냅샷 타입에는 이런 이름의 멤버가
    /// 하나도 없어야 하고, 테스트가 리플렉션으로 지킨다(이 타입만 예외).
    /// 배열(ProductStock/RawStock/Backlog/PrevRawCR/PrevProductCR)은 <see cref="Domain.ItemId"/>가 인덱스이고 해당 칸만 값이 있다.
    /// </summary>
    public sealed class DebugSnapshot
    {
        public double Danger { get; }
        public double Population { get; }
        public long MarketCash { get; }
        public int EquippedWeapons { get; }
        public int EquippedArmors { get; }
        public int HeldPotions { get; }

        public long GuildGold { get; }
        public IReadOnlyList<int> GuildProductStock { get; }
        public IReadOnlyList<int> GuildRawStock { get; }
        public IReadOnlyList<int> GuildBacklog { get; }

        public IReadOnlyList<double> PrevRawCR { get; }
        public IReadOnlyList<double> PrevProductCR { get; }

        /// <summary>어젯밤 원정이 있었는지(1일차에는 없다). 아래 원정 값은 있을 때만 의미가 있다.</summary>
        public bool HasLastNight { get; }
        public OutcomeGrade LastGrade { get; }
        public double LastProgress { get; }
        public double LastDepth { get; }
        public int LastTurns { get; }
        public int LastPotionsUsed { get; }
        public int LastWeaponsBroken { get; }
        public int LastArmorsBroken { get; }
        public bool LastRaided { get; }
        public double LastPopulationDelta { get; }
        public double LastDangerBefore { get; }
        public double LastDangerAfter { get; }

        public long InitialTotalGold { get; }
        public long MagicIssuedTotal { get; }
        public long RepairSpentTotal { get; }
        public long MaintPaidTotal { get; }
        public long TotalGold { get; }
        public long ExpectedTotalGold { get; }

        /// <summary>연구별 완료 레벨(RND-001..008 순서).</summary>
        public IReadOnlyList<int> ResearchLevels { get; }
        /// <summary>R&amp;D로 영구 소멸한 누적 마석 수.</summary>
        public long ManaStoneResearchTotal { get; }

        public DebugSnapshot(double danger, double population, long marketCash, int equippedWeapons, int equippedArmors, int heldPotions,
            long guildGold, IReadOnlyList<int> guildProductStock, IReadOnlyList<int> guildRawStock, IReadOnlyList<int> guildBacklog,
            IReadOnlyList<double> prevRawCR, IReadOnlyList<double> prevProductCR,
            bool hasLastNight, OutcomeGrade lastGrade, double lastProgress, double lastDepth, int lastTurns, int lastPotionsUsed,
            int lastWeaponsBroken, int lastArmorsBroken, bool lastRaided, double lastPopulationDelta, double lastDangerBefore, double lastDangerAfter,
            long initialTotalGold, long magicIssuedTotal, long repairSpentTotal, long maintPaidTotal, long totalGold, long expectedTotalGold,
            IReadOnlyList<int> researchLevels, long manaStoneResearchTotal)
        {
            Danger = danger;
            Population = population;
            MarketCash = marketCash;
            EquippedWeapons = equippedWeapons;
            EquippedArmors = equippedArmors;
            HeldPotions = heldPotions;
            GuildGold = guildGold;
            GuildProductStock = guildProductStock;
            GuildRawStock = guildRawStock;
            GuildBacklog = guildBacklog;
            PrevRawCR = prevRawCR;
            PrevProductCR = prevProductCR;
            HasLastNight = hasLastNight;
            LastGrade = lastGrade;
            LastProgress = lastProgress;
            LastDepth = lastDepth;
            LastTurns = lastTurns;
            LastPotionsUsed = lastPotionsUsed;
            LastWeaponsBroken = lastWeaponsBroken;
            LastArmorsBroken = lastArmorsBroken;
            LastRaided = lastRaided;
            LastPopulationDelta = lastPopulationDelta;
            LastDangerBefore = lastDangerBefore;
            LastDangerAfter = lastDangerAfter;
            InitialTotalGold = initialTotalGold;
            MagicIssuedTotal = magicIssuedTotal;
            RepairSpentTotal = repairSpentTotal;
            MaintPaidTotal = maintPaidTotal;
            TotalGold = totalGold;
            ExpectedTotalGold = expectedTotalGold;
            ResearchLevels = researchLevels;
            ManaStoneResearchTotal = manaStoneResearchTotal;
        }
    }
}
