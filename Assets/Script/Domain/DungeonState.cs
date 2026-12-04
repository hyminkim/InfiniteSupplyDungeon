using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 던전·진행 상태(던전 노르마 문서 §1, §5): 위험도 D, 던전 체력, 기한 안의 며칠째인지, 이번 던전의 실패 수, 전날 원정 결과.
    /// 값만 들고 있고 공식은 모른다 — 체력·다음 위험도 공식은 <see cref="DungeonModel"/>, 이 값을 갱신하는 순서는 오케스트레이터(<see cref="EconomySimulation"/>)가 맡는다.
    ///
    /// 위험도는 던전을 공략했을 때만 바뀐다(<see cref="OpenNext"/>). 1일 차에는 원정 결과가 없으므로 <see cref="LastResult"/>가 null이다.
    /// D는 §6에 따라 항상 1.0 이상이다. 일차(Day)는 EconomySimulation이 가진다(순환 상태의 소유자가 한 곳이어야 해서).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class DungeonState
    {
        readonly int deadlineDays;

        /// <summary>DangerLevel D — 이 던전의 위험도(초기값 D0 = 250). 한 던전 안에서는 변하지 않는다.</summary>
        public double Danger { get; private set; }

        /// <summary>이 던전의 최대 체력.</summary>
        public double MaxHp { get; private set; }

        /// <summary>이 던전의 남은 체력(0 이상). 0이면 공략 완료.</summary>
        public double Hp { get; private set; }

        /// <summary>던전 번호(1부터).</summary>
        public int DungeonNumber { get; private set; }

        /// <summary>이 던전의 며칠째인가(1부터, 던전이 열린 날이 1).</summary>
        public int DayInDungeon { get; private set; }

        /// <summary>이 던전에서 나온 실패 밤 수.</summary>
        public int FailsThisDungeon { get; private set; }

        /// <summary>LastResult — 전날 원정 결과. 1일 차는 null(원정 결과 단계 생략).</summary>
        public OutcomeGrade? LastResult { get; private set; }

        /// <summary>기한까지 남은 날 = 기한 − <see cref="DayInDungeon"/>. 기한 마지막 날(7일째)이면 0이다.</summary>
        public int DaysLeft => deadlineDays - DayInDungeon;

        /// <summary>체력이 0 이하인가(공략 완료).</summary>
        public bool IsCleared => Hp <= 0;

        public DungeonState(SimulationParameters parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            deadlineDays = parameters.DungeonDeadlineDays;
            Danger = Math.Max(1.0, parameters.InitialDanger);
            MaxHp = Hp = DungeonModel.DungeonMaxHp(parameters, Danger, first: true);
            DungeonNumber = 1;
            DayInDungeon = 1;
        }

        /// <summary>
        /// ⑪ 원정이 끝났을 때 결과를 저장하고 체력을 깎는다. 대성공이면 체력을 정확히 0으로 둔다(부동소수 잔여 방지).
        /// 실패 밤이면 이번 던전의 실패 수를 올린다.
        /// </summary>
        public void ApplyNight(OutcomeGrade grade, double hpDamage)
        {
            if (double.IsNaN(hpDamage) || double.IsInfinity(hpDamage) || hpDamage < 0)
                throw new ArgumentOutOfRangeException(nameof(hpDamage), hpDamage, "체력 피해는 유한한 0 이상이어야 한다.");

            Hp = grade == OutcomeGrade.GreatSuccess ? 0 : Math.Max(0, Hp - hpDamage);
            if (grade == OutcomeGrade.Fail) FailsThisDungeon++;
            LastResult = grade;
        }

        /// <summary>기한 안의 다음 날로 넘어간다(DayInDungeon++).</summary>
        public void AdvanceDay() => DayInDungeon++;

        /// <summary>다음 던전을 연다: 위험도·체력을 새로 정하고 번호를 올리며 일차와 실패 수를 되돌린다.</summary>
        public void OpenNext(double danger, double maxHp)
        {
            if (double.IsNaN(danger) || double.IsInfinity(danger))
                throw new ArgumentOutOfRangeException(nameof(danger), danger, "위험도가 유한하지 않다.");
            if (double.IsNaN(maxHp) || double.IsInfinity(maxHp) || maxHp <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxHp), maxHp, "체력은 유한한 양수여야 한다.");

            Danger = Math.Max(1.0, danger);
            MaxHp = Hp = maxHp;
            DungeonNumber++;
            DayInDungeon = 1;
            FailsThisDungeon = 0;
        }
    }
}
