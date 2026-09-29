namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>하룻밤 전투의 등급(기획서 §5.2). 실패만 패배이고 나머지 둘은 승리다.</summary>
    public enum OutcomeGrade
    {
        Fail,
        Success,
        GreatSuccess,
    }

    /// <summary>
    /// 하룻밤 전투 판정 결과. <see cref="CombatResolver.Resolve"/>가 만들어 낸다.
    ///
    /// 확률·전투력·위험도를 같이 담는 이유: 밸런싱 중 "왜 졌는지"를 되짚으려면 판정 입력이 결과와 같이
    /// 남아야 한다. 다만 원인 수치이므로 **아침 화면에는 등급만 보여준다(기획서 §6.1-1)** — 로그·테스트 전용이다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public readonly struct CombatOutcome
    {
        public readonly OutcomeGrade Grade;
        public readonly double FailChance;
        public readonly double SuccessChance;
        public readonly double GreatChance;
        /// <summary>R = CP_total / EffectiveDanger.</summary>
        public readonly double Ratio;
        public readonly double CpTotal;
        /// <summary>이벤트 충격까지 반영된 위험도(판정에 실제로 쓰인 값).</summary>
        public readonly long EffectiveDanger;
        /// <summary>실패했고 습격 굴림에도 걸렸을 때만 true.</summary>
        public readonly bool RaidTriggered;
        /// <summary>습격 확률. 실패가 아니어도 계산해 둔다(로그·테스트 전용).</summary>
        public readonly double RaidChance;
        /// <summary>시각 연출용 로그(Q1). 판정에는 영향을 주지 않는다.</summary>
        public readonly CombatLog Log;

        public bool Succeeded => Grade != OutcomeGrade.Fail;

        public CombatOutcome(OutcomeGrade grade, double failChance, double successChance, double greatChance,
            double ratio, double cpTotal, long effectiveDanger, bool raidTriggered, double raidChance, CombatLog log)
        {
            Grade = grade;
            FailChance = failChance;
            SuccessChance = successChance;
            GreatChance = greatChance;
            Ratio = ratio;
            CpTotal = cpTotal;
            EffectiveDanger = effectiveDanger;
            RaidTriggered = raidTriggered;
            RaidChance = raidChance;
            Log = log;
        }
    }
}
