namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 하룻밤 전투 판정 결과. <see cref="CombatResolver.Resolve"/>가 만들어 낸다.
    ///
    /// <see cref="PartyPower"/>/<see cref="DungeonRisk"/>/<see cref="SuccessChancePercent"/>를
    /// 같이 담는 이유: 밸런싱 중 "왜 졌는지"를 되짚으려면 판정 입력이 결과와 같이 남아야 한다.
    /// 다만 이 셋은 원인 수치이므로 **①아침 화면에 그리면 안 된다(기획서 §4.3)** — 로그·테스트 전용이다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public readonly struct CombatOutcome
    {
        public readonly bool Succeeded;
        public readonly int Casualties;
        /// <summary>재료별 채취량. 다음날 시장 물량이 된다.</summary>
        public readonly ItemTally ResourceInflow;
        /// <summary>실패하면 상점이 습격당한다(기획서 §5.1).</summary>
        public readonly bool RaidTriggered;
        /// <summary>판정에 쓰인 전투력(기본 + 장비). 로그·테스트 전용 — §4.3 참조.</summary>
        public readonly int PartyPower;
        /// <summary>판정에 쓰인 위험도. 로그·테스트 전용 — §4.3 참조.</summary>
        public readonly int DungeonRisk;
        /// <summary>굴림에 쓰인 성공률. 로그·테스트 전용 — §4.3 참조.</summary>
        public readonly int SuccessChancePercent;

        public int TotalResourceInflow => ResourceInflow.Total;

        public CombatOutcome(
            bool succeeded,
            int casualties,
            ItemTally resourceInflow,
            bool raidTriggered,
            int partyPower,
            int dungeonRisk,
            int successChancePercent)
        {
            Succeeded = succeeded;
            Casualties = casualties;
            ResourceInflow = resourceInflow;
            RaidTriggered = raidTriggered;
            PartyPower = partyPower;
            DungeonRisk = dungeonRisk;
            SuccessChancePercent = successChancePercent;
        }
    }
}
