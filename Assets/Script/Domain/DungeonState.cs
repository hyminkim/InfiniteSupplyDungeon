using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 던전·진행 상태(명세 v1.1 §4.3.4): 위험도 D, 전날 원정 결과와 진격률 p. 상태만 들고 있고 공식은 모른다 —
    /// 다음 날 위험도를 계산하는 것은 <see cref="PostExpedition"/>, 이 값을 저장하는 것은 오케스트레이터(<see cref="EconomySimulation"/>)다.
    ///
    /// 1일 차에는 원정 결과가 없으므로 <see cref="LastResult"/>와 <see cref="LastProgress"/>가 null이다(§2.3, §4.3.4).
    /// D는 §6에 따라 항상 1.0 이상이다. 일차(Day)는 EconomySimulation이 가진다(순환 상태의 소유자가 한 곳이어야 해서).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class DungeonState
    {
        /// <summary>DangerLevel D — 오늘 원정에 쓰이는 던전 위험도(초기값 D0 = 250).</summary>
        public double Danger { get; private set; }

        /// <summary>LastResult — 전날 원정 결과. 1일 차는 null(원정 결과 단계 생략).</summary>
        public OutcomeGrade? LastResult { get; private set; }

        /// <summary>LastProgress — 전날 진격률 p(0..1). 1일 차는 null.</summary>
        public double? LastProgress { get; private set; }

        public DungeonState(SimulationParameters parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            Danger = Math.Max(1.0, parameters.InitialDanger);
        }

        /// <summary>
        /// ⑪ 원정이 끝났을 때 결과와 진격률을 저장하고 다음 날 위험도 D_{t+1}을 반영한다.
        /// nextDanger는 <see cref="PostExpedition.NextDanger"/>의 결과이며 여기서도 1.0 미만을 1.0으로 올려 §6을 이중으로 지킨다.
        /// </summary>
        public void ApplyNight(OutcomeGrade grade, double progress, double nextDanger)
        {
            if (double.IsNaN(progress) || progress < 0 || progress > 1.0 + 1e-9)
                throw new ArgumentOutOfRangeException(nameof(progress), progress, "진격률 p는 0..1이어야 한다.");
            if (double.IsNaN(nextDanger) || double.IsInfinity(nextDanger))
                throw new ArgumentOutOfRangeException(nameof(nextDanger), nextDanger, "위험도가 유한하지 않다.");

            LastResult = grade;
            LastProgress = Math.Min(1.0, progress);
            Danger = Math.Max(1.0, nextDanger);
        }
    }
}
