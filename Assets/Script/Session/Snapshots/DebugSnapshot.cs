namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// ★ 개발·밸런싱 전용. 출시 UI가 읽어서는 안 된다 — 정보 비대칭이 이 게임의 기둥이라(기획서 §4.2-5, §6.1)
    /// 위험도·모험가 인구/자금·경쟁 상점·판정 확률은 플레이어에게 끝까지 감춘다. 일반 스냅샷 타입에는 이런 이름의 멤버가
    /// 하나도 없어야 하고, 테스트가 리플렉션으로 지킨다(이 타입만 예외).
    /// </summary>
    public sealed class DebugSnapshot
    {
        public long Danger { get; }
        public int Population { get; }
        public int EquippedWeapons { get; }
        public int EquippedArmors { get; }
        public long AdventurerCash { get; }
        public long CompetitorCash { get; }
        public double EquipmentBaselineCp { get; }

        /// <summary>어젯밤 전투가 있었는지(1일차에는 없다). 아래 판정 값은 있을 때만 의미가 있다.</summary>
        public bool HasLastCombat { get; }
        public double FailChance { get; }
        public double SuccessChance { get; }
        public double GreatChance { get; }
        public double Ratio { get; }
        public double CpTotal { get; }
        public long EffectiveDanger { get; }
        public double RaidChance { get; }
        public bool RaidTriggered { get; }

        /// <summary>어젯밤 발동한 이벤트. 없으면 -1(<c>EventScheduler.NoEvent</c>).</summary>
        public int FiredEventId { get; }
        public long TotalGold { get; }
        public long ExpectedTotalGold { get; }

        public DebugSnapshot(long danger, int population, int equippedWeapons, int equippedArmors, long adventurerCash, long competitorCash,
            double equipmentBaselineCp, bool hasLastCombat, double failChance, double successChance, double greatChance, double ratio,
            double cpTotal, long effectiveDanger, double raidChance, bool raidTriggered, int firedEventId, long totalGold, long expectedTotalGold)
        {
            Danger = danger;
            Population = population;
            EquippedWeapons = equippedWeapons;
            EquippedArmors = equippedArmors;
            AdventurerCash = adventurerCash;
            CompetitorCash = competitorCash;
            EquipmentBaselineCp = equipmentBaselineCp;
            HasLastCombat = hasLastCombat;
            FailChance = failChance;
            SuccessChance = successChance;
            GreatChance = greatChance;
            Ratio = ratio;
            CpTotal = cpTotal;
            EffectiveDanger = effectiveDanger;
            RaidChance = raidChance;
            RaidTriggered = raidTriggered;
            FiredEventId = firedEventId;
            TotalGold = totalGold;
            ExpectedTotalGold = expectedTotalGold;
        }
    }
}
