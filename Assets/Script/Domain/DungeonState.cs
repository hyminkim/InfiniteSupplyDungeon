using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 던전의 상태. 위험도(Danger) 하나로 압축된다(도메인_모델.md §3.1). 이 값이 밤 전투의 적 전력이자
    /// 다음 날 재료 공급량의 원천이다 — 폐쇄 순환계의 축이다(기획서 §5.1).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class DungeonState
    {
        // 매일 도는 경로(§4-3 성능 감각)라 재료별 임시 배열·누산기를 인스턴스에 두고 재사용한다.
        readonly ItemTally.Builder supplyBuilder = new ItemTally.Builder();
        readonly double[] weights = new double[ItemIds.Materials.Length];

        /// <summary>던전 위험도. 매일 밤 Regen만큼 오르고 승리하면 일부 깎인다.</summary>
        public long Danger { get; private set; }

        public DungeonState(SimulationParameters p)
            : this(p.InitialDanger)
        {
        }

        /// <summary>테스트·세이브 복원용.</summary>
        public DungeonState(long danger)
        {
            if (danger < 0) throw new ArgumentOutOfRangeException(nameof(danger), danger, "위험도는 음수일 수 없다.");
            Danger = danger;
        }

        /// <summary>
        /// ★ Formula: Regen(t) = RegenBase + RegenGamma · t (기획서 §5.1: 100, 2). 매일 밤 전투 후에 더한다.
        /// 위험도 회복 곡선을 바꾸려면 이 메서드만 고친다.
        /// </summary>
        public static long Regen(int day, SimulationParameters p)
        {
            return (long)Math.Floor(p.RegenBase + p.RegenGamma * day);
        }

        /// <summary>
        /// ★ Formula: 승리하면(실패는 DangerReductionOnFail) Danger -= floor(Danger · Reduction[grade]) (Great 0.20 / Success 0.10 / Fail 0.05(Step 4 기본값; 기획서 0), Q7).
        /// </summary>
        public void ApplyOutcome(OutcomeGrade grade, SimulationParameters p)
        {
            long reduction = (long)Math.Floor(Danger * p.DangerReductionOf(grade));
            Danger -= reduction;
        }

        /// <summary>하룻밤의 위험도 회복. <paramref name="day"/>는 방금 끝난 날이다(Regen(t)의 t).</summary>
        public void Regenerate(int day, SimulationParameters p)
        {
            Danger += Regen(day, p);
        }

        /// <summary>
        /// ★ Formula: value = Danger · SupplyValueRate · SupplyMult[grade]; 재료별 비중 w_i = BaseWeight_i · (SupplyRatioFloor + U(0,1)) (BaseWeight 기본 1.0);
        /// qty_i = floor(value · w_i/Σw / BaseBuyPrice_i); 공급 충격은 qty_i · SupplyMultiplierPercent(i) / 100.
        ///
        /// ★ rng는 <see cref="ItemIds.Materials"/> 순서로 **정확히 재료 수(4)만큼 NextDouble**을 부른다 —
        /// 던전이 비었든, 이벤트가 있든 없든 같다(결정성). <paramref name="events"/>는 null이면 충격 없음.
        /// 반환 값은 길드 할당 이전의 전체 공급이다(<see cref="GuildQuota.Split"/>이 나눈다).
        /// </summary>
        public ItemTally ProduceSupply(double supplyMultiplier, Random rng, EventScheduler events, SimulationParameters p)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var materials = ItemIds.Materials;
            double sum = 0;
            for (int i = 0; i < materials.Length; i++)
            {
                weights[i] = p.SupplyRatioFloor + rng.NextDouble();
                // 밸런싱 손잡이: 재료별 가중치. 1.0이면 곱셈을 건너뛰어 기본 결과가 비트까지 같다.
                double baseWeight = p.SupplyRatioBaseWeight[(int)materials[i]];
                if (baseWeight != 1.0) weights[i] *= baseWeight;
                sum += weights[i];
            }

            double value = Danger * p.SupplyValueRate * supplyMultiplier;

            supplyBuilder.Clear();
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                double share = sum > 0 ? weights[i] / sum : 0;
                long qty = (long)Math.Floor(value * share / p.BaseBuyPriceOf(material));

                if (events != null)
                    qty = qty * events.SupplyMultiplierPercent(material) / 100;

                supplyBuilder.Add(material, (int)Math.Min(qty, int.MaxValue));
            }
            return supplyBuilder.Build();
        }
    }
}
