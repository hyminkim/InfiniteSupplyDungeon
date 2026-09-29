using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>전투 로그의 한 라운드. HP는 각 진영의 시작을 100으로 본 상대값이다(연출 전용).</summary>
    public readonly struct CombatRound
    {
        /// <summary>1부터.</summary>
        public readonly int Round;
        public readonly int AdventurerDamage;
        public readonly int MonsterDamage;
        /// <summary>이 라운드가 끝난 뒤의 값.</summary>
        public readonly int AdventurerHp;
        public readonly int MonsterHp;
        public readonly bool PotionUsed;

        public CombatRound(int round, int adventurerDamage, int monsterDamage, int adventurerHp, int monsterHp, bool potionUsed)
        {
            Round = round;
            AdventurerDamage = adventurerDamage;
            MonsterDamage = monsterDamage;
            AdventurerHp = adventurerHp;
            MonsterHp = monsterHp;
            PotionUsed = potionUsed;
        }
    }

    /// <summary>
    /// 밤 전투의 시각 연출 로그(Q1). **판정에는 관여하지 않는다** — 등급이 먼저 정해지고 로그가 그 등급에 맞춰 만들어진다.
    /// 불변. 자기만의 <see cref="Random"/>으로 만들어지므로 라운드 수가 메인 난수열을 밀지 않는다.
    /// </summary>
    public sealed class CombatLog
    {
        const int StartHp = 100;
        const int PotionHeal = 20;
        const int PotionThreshold = 50;
        const int MinRounds = 3;
        /// <summary>도메인_모델.md §3.4: 최대 6라운드. 연출 전용이라 SimulationParameters가 아니라 상수로 둔다.</summary>
        public const int MaxRounds = 6;

        readonly CombatRound[] rounds;

        public IReadOnlyList<CombatRound> Rounds => rounds;
        public int Count => rounds.Length;

        CombatLog(CombatRound[] rounds)
        {
            this.rounds = rounds;
        }

        /// <summary>
        /// 등급에 정합한 로그를 만든다. ★ 마지막 라운드는 항상 등급과 맞는다:
        /// Great → 몬스터 HP 0(모험가 생존), Success → 둘 다 생존, Fail → 모험가 HP 0(몬스터 생존).
        ///
        /// 방식: 최종 HP를 등급별로 먼저 정하고(양쪽의 우열 비율로 살짝 기울인다), 총 피해를 라운드별 무작위
        /// 가중치로 나눈다. 마지막 라운드가 나머지를 떠안아 최종값을 정확히 맞춘다. 포션은 모험가 HP가 절반 아래로
        /// 내려간 라운드에 (마지막 라운드가 아니면) 있는 만큼 쓴다.
        /// </summary>
        public static CombatLog Generate(OutcomeGrade grade, double cpTotal, long effectiveDanger, int potions, Random logRng)
        {
            if (logRng == null) throw new ArgumentNullException(nameof(logRng));

            int count = MinRounds + logRng.Next(MaxRounds - MinRounds + 1);

            // 우위 c: 0(모험가가 크게 밀림)..1(크게 앞섬). 최종 HP를 기울이는 데만 쓴다.
            double ratio = cpTotal / Math.Max(1L, effectiveDanger);
            double c = Math.Min(1.0, Math.Max(0.0, ratio / 2.0));

            int advFinal, monFinal;
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess:
                    advFinal = 30 + (int)(50 * c) + logRng.Next(11); // 30..90
                    monFinal = 0;
                    break;
                case OutcomeGrade.Success:
                    advFinal = 15 + (int)(40 * c) + logRng.Next(11); // 15..65
                    monFinal = 15 + (int)(40 * (1 - c)) + logRng.Next(11); // 15..65
                    break;
                default:
                    advFinal = 0;
                    monFinal = 20 + (int)(40 * c) + logRng.Next(11); // 20..70
                    break;
            }

            int advLoss = StartHp - advFinal;
            int monLoss = StartHp - monFinal;

            var advWeights = new int[count];
            var monWeights = new int[count];
            int advWeightSum = 0, monWeightSum = 0;
            for (int i = 0; i < count; i++)
            {
                advWeights[i] = 1 + logRng.Next(3);
                monWeights[i] = 1 + logRng.Next(3);
                advWeightSum += advWeights[i];
                monWeightSum += monWeights[i];
            }

            var result = new CombatRound[count];
            int advHp = StartHp, monHp = StartHp;
            int potionsLeft = Math.Max(0, potions);
            for (int i = 0; i < count; i++)
            {
                bool last = i == count - 1;
                int advDamage = last ? advHp - advFinal : advLoss * advWeights[i] / advWeightSum;
                int monDamage = last ? monHp - monFinal : monLoss * monWeights[i] / monWeightSum;

                advHp -= advDamage;
                monHp -= monDamage;

                // 마지막 라운드에는 포션으로 최종값을 흐트러뜨리지 않는다.
                bool potionUsed = false;
                if (!last && potionsLeft > 0 && advHp < PotionThreshold)
                {
                    potionsLeft--;
                    potionUsed = true;
                    advHp = Math.Min(StartHp, advHp + PotionHeal);
                }

                result[i] = new CombatRound(i + 1, advDamage, monDamage, advHp, monHp, potionUsed);
            }

            return new CombatLog(result);
        }
    }
}
