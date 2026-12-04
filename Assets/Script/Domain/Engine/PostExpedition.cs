using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>원정 후처리 결과(§5.9 출력). 상태 반영은 호출자의 몫이다.</summary>
    public readonly struct PostExpeditionResult
    {
        /// <summary>파손된 철검 수. EquippedWeapon에서 빠진다.</summary>
        public readonly int BrokenWeapons;
        /// <summary>파손된 가죽 갑옷 수. EquippedArmor에서 빠진다.</summary>
        public readonly int BrokenArmors;
        /// <summary>습격 발동 여부. true면 PlayerShop.Raid()를 부른다.</summary>
        public readonly bool Raid;
        /// <summary>다음 날 인구 N(0.5 단위로 늘 수 있는 실수).</summary>
        public readonly double NextPopulation;

        public PostExpeditionResult(int brokenWeapons, int brokenArmors, bool raid, double nextPopulation)
        {
            BrokenWeapons = brokenWeapons;
            BrokenArmors = brokenArmors;
            Raid = raid;
            NextPopulation = nextPopulation;
        }
    }

    /// <summary>
    /// ⑪ 원정 후처리(명세 v1.1 §5.9): 개별 장비 파손(실패한 밤은 배수) → 습격 판정 → 인구 갱신. 위험도는 매일 갱신하지 않는다(<see cref="DungeonModel.DangerOnClear"/>).
    ///
    /// 난수는 호출자가 넘긴 System.Random 하나에서만 뽑으며 순서가 고정이다(결정성):
    ///  1) 철검 EquippedWeapon개 각각 NextDouble() 1회, 이어서 갑옷 EquippedArmor개 각각 1회. 파손율이 0이어도 뽑는다(뽑기 수가 입력 수량에만 의존).
    ///  2) 습격은 등급이 실패이고 0 &lt; P_raid &lt; 1일 때만 NextDouble() 1회. P_raid = 1이면 무조건 발동, 0이면 불발이며 뽑지 않는다.
    /// 상태 클래스를 모르는 정적 순수 계산이다.
    /// </summary>
    public static class PostExpedition
    {
        /// <summary>
        /// ★ Formula §5.9-1: 출정한 개별 장비마다 독립 시행 Random &lt; breakRate × E^break (상한 1.0)이면 파손 소멸한다.
        /// 전체 수량에 확률을 곱해 일괄 산출하지 않는다(이항 분포로 요동치는 것이 의도). 파손 수를 돌려준다.
        /// ★ Formula 노르마 §3: 실패한 밤은 rateMultiplier(FailBreakMultiplier)를 곱한다 — rate = min(1, breakRate × E^break × rateMultiplier). 배수와 무관하게 장비마다 NextDouble 1회를 뽑는다.
        /// </summary>
        public static int BreakCount(int equippedCount, double breakRate, double eBreak, Random rng, double rateMultiplier = 1.0)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            double rate = Math.Min(1.0, EngineMath.NonNegative(breakRate) * EngineMath.NonNegative(eBreak) * EngineMath.NonNegative(rateMultiplier));
            int broken = 0;
            for (int k = 0; k < Math.Max(0, equippedCount); k++)
                if (rng.NextDouble() < rate) broken++;
            return broken;
        }

        /// <summary>
        /// ★ Formula §5.9-2 습격 판정: 실패일 때만 확률 P_raid(= RaidChanceOnFail)로 발동. 대성공·성공은 항상 불발(난수 소비 없음).
        /// 0 &lt; P_raid &lt; 1일 때만 NextDouble() 1회를 뽑는다.
        /// </summary>
        public static bool RollRaid(OutcomeGrade grade, double raidChanceOnFail, Random rng)
        {
            if (grade != OutcomeGrade.Fail) return false;
            if (raidChanceOnFail >= 1.0) return true;
            if (raidChanceOnFail <= 0.0) return false;
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            return rng.NextDouble() < raidChanceOnFail;
        }

        /// <summary>
        /// ★ Formula §5.9-4: 성공·대성공이면 N += c × E^growth, 실패면 +0(이탈은 없다). N은 float 0.5 단위이며 사용처가 ⌊N⌋을 쓴다.
        /// eGrowth는 인구 성장률 효과 배율로 이번 빌드엔 1.0이다.
        /// </summary>
        public static double NextPopulation(SimulationParameters p, double population, OutcomeGrade grade, double eGrowth = 1.0)
            => grade == OutcomeGrade.Fail
                ? population
                : population + p.PopGrowthPerSuccess * EngineMath.NonNegative(eGrowth);

        /// <summary>
        /// 후처리 전체를 명세 순서대로 실행한다: 철검 파손 → 갑옷 파손 → 습격 판정 → 인구. 실패한 밤은 파손률에 FailBreakMultiplier가 곱해진다.
        /// 각 효과 배율은 effects에서 읽는다(null이면 효과 없음).
        /// </summary>
        public static PostExpeditionResult Resolve(SimulationParameters p, OutcomeGrade grade,
            int equippedWeapon, int equippedArmor, double population, Random rng, IEffectModifiers effects = null)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            effects = effects ?? NoEffects.Instance;

            double mult = grade == OutcomeGrade.Fail ? p.FailBreakMultiplier : 1.0;
            int brokenWeapons = BreakCount(equippedWeapon, p.BreakRateWeapon, effects.Break(ItemId.IronSword), rng, mult);
            int brokenArmors = BreakCount(equippedArmor, p.BreakRateArmor, effects.Break(ItemId.LeatherArmor), rng, mult);
            bool raid = RollRaid(grade, p.RaidChanceOnFail, rng);
            double nextN = NextPopulation(p, population, grade);

            return new PostExpeditionResult(brokenWeapons, brokenArmors, raid, nextN);
        }
    }
}
