using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 던전의 상태. 위험도(RiskLevel)와 남은 자원 매장량(Resources) 두 수치로 압축된다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class DungeonState
    {
        /// <summary>위험도. 매일 밤 가속 상승한다(기획서 §6).</summary>
        public int RiskLevel { get; private set; }
        /// <summary>남은 매장량.</summary>
        public int Resources { get; private set; }

        public DungeonState(SimulationParameters p)
            : this(p.DungeonInitialRisk, p.DungeonInitialResources)
        {
        }

        /// <summary>테스트·세이브 복원용.</summary>
        public DungeonState(int riskLevel, int resources)
        {
            if (riskLevel < 0) throw new ArgumentOutOfRangeException(nameof(riskLevel));
            if (resources < 0) throw new ArgumentOutOfRangeException(nameof(resources));

            RiskLevel = riskLevel;
            Resources = resources;
        }

        /// <summary>
        /// ★ 위험도 공식의 유일한 지점. 기획 답변이 오면 이 메서드 본문만 갈아 끼운다.
        /// 중간 계산을 long으로 하는 이유: `riskLevel * p.DungeonRiskGrowthPercent`가 위험도가
        /// 커질수록 int 범위를 넘어설 수 있다(가속 상승이므로 초반보다 후반 값이 훨씬 크다) —
        /// 클램프를 걸기 전에 오버플로가 나면 클램프 자체가 무의미해진다.
        /// </summary>
        public static int NextRiskLevel(int riskLevel, SimulationParameters p)
        {
            long next = (long)riskLevel + p.DungeonRiskGrowthRate + (long)riskLevel * p.DungeonRiskGrowthPercent / 100;
            next = Math.Min(next, p.DungeonRiskCap);
            return (int)next;
        }

        /// <summary>위험도 상승 + 자원 회복을 한 번에 처리한다.</summary>
        public void AdvanceNight(SimulationParameters p)
        {
            GrowRisk(p);
            Regenerate(p);
        }

        public void GrowRisk(SimulationParameters p)
        {
            RiskLevel = NextRiskLevel(RiskLevel, p);
        }

        /// <summary>
        /// 자원을 회복한다. 초기 매장량(<see cref="SimulationParameters.DungeonInitialResources"/>)이
        /// 그대로 회복 상한이다 — 던전이 원래 매장량 이상으로 불어나지는 않는다는 뜻이다.
        /// </summary>
        public void Regenerate(SimulationParameters p)
        {
            Resources = Math.Min(p.DungeonInitialResources, Resources + p.DungeonResourceRegenPerDay);
        }

        /// <summary>실제로 뽑힌 양을 반환한다. 잔량보다 많이 요구하면 있는 만큼만 뽑힌다.</summary>
        public int Extract(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));

            int taken = Math.Min(amount, Resources);
            Resources -= taken;
            return taken;
        }
    }
}
