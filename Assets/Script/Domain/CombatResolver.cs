using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 밤 전투 판정. 던전 위험도와 모험가 전투력을 비교해 성공/실패를 굴리고, 사상자와 채취량을 계산한다.
    ///
    /// ⚠️ 위험도를 올리지 않는다 — 그건 <see cref="DungeonState.AdvanceNight"/>의 몫이고,
    /// Stage 3의 `EconomySimulation`이 부른다. `Resolve`는 "오늘 밤의 판정"만 담당하고,
    /// "내일을 위한 던전 갱신"은 별도 호출로 분리되어 있다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class CombatResolver
    {
        readonly SimulationParameters p;
        // 매일 새 배열을 만들지 않으려고 재사용한다 — ShopState.Loot과 같은 패턴.
        readonly ItemTally.Builder inflowBuilder = new ItemTally.Builder();

        public CombatResolver(SimulationParameters parameters)
        {
            p = parameters;
        }

        /// <summary>
        /// ★ 전투 판정 공식의 유일한 지점. <paramref name="events"/>는 선택 인자다(Stage 7
        /// 4단계 이전의 모든 기존 호출부가 4개 인자만 넘기고도 그대로 컴파일돼야 한다) — null이면
        /// 위험도 충격이 전혀 없는 것처럼 동작한다.
        /// </summary>
        public CombatOutcome Resolve(DungeonState dungeon, AdventurerParty party, ItemTally suppliedEquipment, Random rng, EventScheduler events = null)
        {
            if (dungeon == null) throw new ArgumentNullException(nameof(dungeon));
            if (party == null) throw new ArgumentNullException(nameof(party));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            int equipPower = 0;
            foreach (var id in ItemIds.Products)
                equipPower += suppliedEquipment[id] * p.EquipmentPowerOf(id);

            int partyPower = party.BasePower + equipPower;

            // 확정 4(EventScheduler.EffectiveRisk 문서 참조): 위험도 충격은 이번 판정 한 번에만
            // 쓰는 턴제 일시 보정이다. events가 null이 아니면 EffectiveRisk가 이미 Math.Max(1, …)
            // 클램프를 적용해 돌려주므로 여기서 다시 감싸지 않는다. 이 값은 절대
            // DungeonState.RiskLevel에 다시 쓰지 않는다 — RiskLevel은 매일 복리로 오르는 영구
            // 상태라, 여기서 만든 일시 보정값을 써 넣으면 durationTurns가 의미를 잃는다.
            int risk = events == null
                ? Math.Max(1, dungeon.RiskLevel) // 0 나눗셈 방지
                : events.EffectiveRisk(dungeon.RiskLevel);

            long rawChance = p.CombatBaseSuccessPercent + (long)(partyPower - risk) * 100 / risk;
            int chance = Math.Min(p.CombatMaxSuccessPercent, Math.Max(p.CombatMinSuccessPercent, (int)rawChance));

            // ★ rng 호출은 이 한 번뿐이고, 분기보다 먼저 호출된다. 호출 횟수가 분기(성공/실패)에
            // 따라 달라지면 같은 시드로 돌려도 이후 난수열이 어긋난다 — 결정성 검증(같은 시드 →
            // 같은 결과)이 여기서 깨지기 가장 쉽다.
            bool succeeded = rng.Next(100) < chance;

            int casualtyRate = succeeded ? p.CasualtyPercentOnSuccess : p.CasualtyPercentOnFailure;
            long rawCasualties = (long)party.Population * (100 - chance) * casualtyRate / 10000;
            int casualties = Math.Min(party.Population, Math.Max(0, (int)rawCasualties));
            int actualCasualties = party.Kill(casualties);

            int survivors = party.Population; // Kill 이후의 값
            int yieldPercent = succeeded ? 100 : p.FailureYieldPercent;
            int yieldTotal = (int)((long)survivors * p.ResourceYieldPerCapita * yieldPercent / 100);
            int extracted = dungeon.Extract(yieldTotal);

            inflowBuilder.Clear();
            int distributed = 0;
            foreach (var material in ItemIds.Materials)
            {
                int share = extracted * p.ResourceYieldWeightOf(material) / 100;
                inflowBuilder.Add(material, share);
                distributed += share;
            }
            // 정수 나눗셈으로 남는 나머지는 ItemIds.Materials[0]에 몰아준다 — 총량이 extracted와
            // 정확히 일치해야 던전 매장량 회계(Extract로 빠진 양 == ResourceInflow.Total)가 맞는다.
            int remainder = extracted - distributed;
            if (remainder != 0)
                inflowBuilder.Add(ItemIds.Materials[0], remainder);

            var resourceInflow = inflowBuilder.Build();

            return new CombatOutcome(
                succeeded,
                actualCasualties,
                resourceInflow,
                raidTriggered: !succeeded,
                partyPower: partyPower,
                dungeonRisk: risk,
                successChancePercent: chance);
        }
    }
}
