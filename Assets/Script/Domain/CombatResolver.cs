using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>등급별 확률 세 개. 합은 1이다.</summary>
    public readonly struct CombatChances
    {
        public readonly double Fail;
        public readonly double Success;
        public readonly double Great;

        public CombatChances(double fail, double success, double great)
        {
            Fail = fail;
            Success = success;
            Great = great;
        }
    }

    /// <summary>
    /// 밤 전투 판정(도메인_모델.md §3.4). 모험가의 총 전투력과 (이벤트 보정된) 던전 위험도의 비율 R로
    /// 등급 확률을 정하고, 굴림 한 번으로 등급을 뽑는다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public static class CombatResolver
    {
        /// <summary>
        /// ★ Formula: P_fail = clamp(FailBase − FailSlope·R, FailMin, FailMax);
        /// P_great = R &lt; 1 ? 0 : min(GreatCap, GreatSlope·(R − 1)); P_success = 1 − P_fail − P_great.
        /// 확률 공식의 유일한 지점이다. R이 음수/NaN이면 0으로 본다.
        /// </summary>
        public static CombatChances ChancesAt(double ratio, SimulationParameters p)
        {
            if (double.IsNaN(ratio) || ratio < 0) ratio = 0;

            double fail = Math.Min(p.FailMax, Math.Max(p.FailMin, p.FailBase - p.FailSlope * ratio));
            double great = ratio < 1.0 ? 0.0 : Math.Min(p.GreatCap, p.GreatSlope * (ratio - 1.0));
            // Fail이 하한까지 내려가고 Great가 상한이어도 합이 1을 넘지 않는 기본 파라미터에서는 문제가 없다.
            // 파라미터를 극단으로 바꿔 넘칠 때만 Success를 0으로 붙잡는다(음수 확률 방지).
            double success = Math.Max(0.0, 1.0 - fail - great);
            return new CombatChances(fail, success, great);
        }

        /// <summary>★ Formula: P_raid = min(RaidCap, RaidBase + RaidSlope · EffectiveDanger / max(1, CP_total)). 실패했을 때만 쓰인다.</summary>
        public static double RaidChanceOf(long effectiveDanger, double cpTotal, SimulationParameters p)
        {
            return Math.Min(p.RaidCap, p.RaidBase + p.RaidSlope * effectiveDanger / Math.Max(1.0, cpTotal));
        }

        /// <summary>
        /// 하룻밤 전투를 굴린다. 이벤트 충격이 있으면 위험도가 잠깐 보정된다(<see cref="EventScheduler.EffectiveRisk"/> —
        /// 순수 함수이며 Danger 자체는 건드리지 않는다). <paramref name="events"/>는 null 허용.
        ///
        /// ★ rng는 결과와 무관하게 **정확히 3회**: NextDouble(등급), NextDouble(습격 — 실패일 때만 쓰지만 항상 뽑는다),
        /// Next()(로그 시드). 분기에 따라 호출 수가 달라지면 같은 시드로도 이후 난수열이 갈라진다.
        /// 로그는 자기 Random으로 만들어 길이가 메인 난수열을 밀지 않는다.
        /// </summary>
        public static CombatOutcome Resolve(AdventurerMarket adventurers, DungeonState dungeon, ResearchState research,
            EventScheduler events, Random rng, SimulationParameters p)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            double cpTotal = adventurers.CpTotal(research, p);
            long effectiveDanger = EffectiveDangerOf(dungeon.Danger, events);
            double ratio = cpTotal / effectiveDanger;

            var chances = ChancesAt(ratio, p);
            double raidChance = RaidChanceOf(effectiveDanger, cpTotal, p);

            double gradeRoll = rng.NextDouble();
            double raidRoll = rng.NextDouble();
            int logSeed = rng.Next();

            OutcomeGrade grade;
            if (gradeRoll < chances.Fail) grade = OutcomeGrade.Fail;
            else if (gradeRoll < chances.Fail + chances.Great) grade = OutcomeGrade.GreatSuccess;
            else grade = OutcomeGrade.Success;

            bool raid = grade == OutcomeGrade.Fail && raidRoll < raidChance;
            var log = CombatLog.Generate(grade, cpTotal, effectiveDanger, adventurers.PotionsToday, new Random(logSeed));

            return new CombatOutcome(grade, chances.Fail, chances.Success, chances.Great,
                ratio, cpTotal, effectiveDanger, raid, raidChance, log);
        }

        /// <summary>이벤트 보정이 반영된 위험도. EventScheduler가 int를 받으므로 Danger를 먼저 int로 잘라 넣는다. 항상 1 이상.</summary>
        public static long EffectiveDangerOf(long danger, EventScheduler events)
        {
            if (events == null) return Math.Max(1L, danger);

            int clamped = (int)Math.Min(int.MaxValue, Math.Max(0L, danger));
            return events.EffectiveRisk(clamped);
        }
    }
}
