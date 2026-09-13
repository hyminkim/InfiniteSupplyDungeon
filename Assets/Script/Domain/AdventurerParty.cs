using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 모험가 집단의 상태. 인구 · 1인 기본 전투력 · 집단 지갑 세 수치로 압축된다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class AdventurerParty
    {
        public int Population { get; private set; }
        /// <summary>1인 기본 전투력. 장비 보정은 <see cref="CombatResolver"/>가 더한다.</summary>
        public int PowerPerCapita { get; private set; }
        /// <summary>
        /// 집단 지갑 총액. **폐쇄계다**(기획서 §5.1) — 충원된 모험가는 돈을 들고 오지 않는다.
        /// 지갑이 늘어나는 유일한 경로는 플레이어가 재료를 사면서 지불하는 것뿐이다(<see cref="Earn"/>).
        /// 외부에서 값을 만들어 주입하면 §5.1의 폐쇄 루프가 깨진다.
        /// </summary>
        public int Gold { get; private set; }

        public AdventurerParty(SimulationParameters p)
            : this(p.AdventurerInitialPopulation, p.AdventurerInitialPower, p.AdventurerInitialGold)
        {
        }

        public AdventurerParty(int population, int powerPerCapita, int gold)
        {
            if (population < 0) throw new ArgumentOutOfRangeException(nameof(population));
            if (powerPerCapita < 0) throw new ArgumentOutOfRangeException(nameof(powerPerCapita));
            if (gold < 0) throw new ArgumentOutOfRangeException(nameof(gold));

            Population = population;
            PowerPerCapita = powerPerCapita;
            Gold = gold;
        }

        public int BasePower => Population * PowerPerCapita;

        // TODO(기획) 전멸(§6의 "시장 붕괴" 조건)이 곧 승패 조건인지는 미확정.
        public bool IsWipedOut => Population == 0;

        /// <summary>실제 사망 수를 반환한다. 인구는 0 밑으로 안 내려간다.</summary>
        public int Kill(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));

            int actual = Math.Min(count, Population);
            Population -= actual;
            // TODO(기획) 사망자가 들고 있던 몫을 지갑에서 뺄지는 미확정 — 지금은 줄이지 않는다.
            return actual;
        }

        /// <summary>실제 충원 수를 반환한다. <see cref="SimulationParameters.AdventurerPopulationCap"/>을 넘지 않는다.</summary>
        public int Replenish(SimulationParameters p)
        {
            int room = Math.Max(0, p.AdventurerPopulationCap - Population);
            int actual = Math.Min(p.AdventurerReplenishPerDay, room);
            Population += actual;
            return actual;
        }

        public void Earn(int gold)
        {
            if (gold < 0) throw new ArgumentOutOfRangeException(nameof(gold));
            Gold += gold;
        }

        /// <summary>지갑에 있는 만큼만 지출한다. 실제 지출을 반환한다.</summary>
        public int Spend(int gold)
        {
            if (gold < 0) throw new ArgumentOutOfRangeException(nameof(gold));

            int actual = Math.Min(gold, Gold);
            Gold -= actual;
            return actual;
        }
    }
}
