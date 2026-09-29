using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 모험가 집단 전체(도메인_모델.md §2, §3.3, §3.5). 개인이 아니라 시장 하나로 다룬다 —
    /// 인구 N, 공용 현금, 장비 보유 수(무기 W, 방어구 A)가 상태의 전부다. 골드의 **유일한 원천**이
    /// 이 클래스의 <see cref="EarnGold"/>(마석 금화)이고 생활비가 싱크다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class AdventurerMarket
    {
        public int Population { get; private set; }
        public long Cash { get; private set; }
        /// <summary>장비를 든 인원. 항상 0..N.</summary>
        public int EquippedWeapons { get; private set; }
        public int EquippedArmors { get; private set; }

        /// <summary>오늘 영업 시작에 산 보급 식량 수. 밤 전투에 쓰이고 <see cref="ConsumeAndBreak"/>가 비운다.</summary>
        public int RationsToday { get; private set; }
        public int PotionsToday { get; private set; }

        /// <summary>어젯밤 부서진 장비. 다음 수요 계산·리포트용으로 남겨 둔다.</summary>
        public int LastWeaponsBroken { get; private set; }
        public int LastArmorsBroken { get; private set; }

        public int EmptyWeaponSlots => Population - EquippedWeapons;
        public int EmptyArmorSlots => Population - EquippedArmors;

        public AdventurerMarket(SimulationParameters p)
            : this(p.InitialPopulation, p.InitialAdventurerCash, p.InitialWeapons, p.InitialArmors)
        {
        }

        /// <summary>테스트·세이브 복원용.</summary>
        public AdventurerMarket(int population, long cash, int equippedWeapons, int equippedArmors)
        {
            if (population < 0) throw new ArgumentOutOfRangeException(nameof(population));
            if (cash < 0) throw new ArgumentOutOfRangeException(nameof(cash));
            if (equippedWeapons < 0 || equippedWeapons > population) throw new ArgumentOutOfRangeException(nameof(equippedWeapons), "0..N이어야 한다.");
            if (equippedArmors < 0 || equippedArmors > population) throw new ArgumentOutOfRangeException(nameof(equippedArmors), "0..N이어야 한다.");

            Population = population;
            Cash = cash;
            EquippedWeapons = equippedWeapons;
            EquippedArmors = equippedArmors;
        }

        // ── 전투력 (§3.3) ────────────────────────────────────────

        /// <summary>
        /// ★ Formula: CP_base(1인당) = (W·CP_sword·swordMult + A·CP_armor·armorMult + N·CP_bare) / N. N = 0이면 0.
        /// 연구는 장비의 전투력 배율로만 들어간다(<see cref="ResearchState.CpMultiplierOf"/>).
        /// </summary>
        public double CpBasePerCapita(ResearchState research, SimulationParameters p)
        {
            if (Population == 0) return 0;

            double sword = p.CpSword * research.CpMultiplierOf(ItemId.IronSword, p);
            double armor = p.CpArmor * research.CpMultiplierOf(ItemId.LeatherArmor, p);
            return (EquippedWeapons * sword + EquippedArmors * armor + Population * p.CpBare) / Population;
        }

        /// <summary>★ Formula: 포션 배율 = 1 + PotionBonusRate · max(0, P/N − 1) (기획서 §5.2). N = 0이면 1.</summary>
        public static double PotionMultiplier(int potions, int population, SimulationParameters p)
        {
            if (population <= 0) return 1;
            return 1.0 + p.PotionBonusRate * Math.Max(0.0, (double)potions / population - 1.0);
        }

        /// <summary>
        /// ★ Formula: 식량 배율 = f + (1 − f) · RationPenalty, f = min(1, R/N). 굶은 몫에 −50%를 비례 적용한다(문서 기본값).
        /// N = 0이면 1.
        /// </summary>
        public static double RationMultiplier(int rations, int population, SimulationParameters p)
        {
            if (population <= 0) return 1;
            double fed = Math.Min(1.0, (double)rations / population);
            return fed + (1.0 - fed) * p.RationPenalty;
        }

        /// <summary>CP_actual(1인당) = CP_base · potionMult · rationMult.</summary>
        public double CpActualPerCapita(ResearchState research, SimulationParameters p)
        {
            return CpBasePerCapita(research, p)
                 * PotionMultiplier(PotionsToday, Population, p)
                 * RationMultiplier(RationsToday, Population, p);
        }

        /// <summary>CP_total = N · CP_actual — 밤에 Danger와 맞붙는 값(Q6).</summary>
        public double CpTotal(ResearchState research, SimulationParameters p)
        {
            return Population * CpActualPerCapita(research, p);
        }

        /// <summary>★ Formula: CP_opt = Danger · CpOptMultiplier (기획서 §5.2 "권장 전투력").</summary>
        public static double CpOpt(long danger, SimulationParameters p)
        {
            return danger * p.CpOptMultiplier;
        }

        /// <summary>★ Formula: deficit = max(0, CP_opt − CP_total) / CP_opt. CP_opt = 0이면 0. 시세 · 구매 · 소문이 공유하는 결핍도다.</summary>
        public static double Deficit(double cpTotal, long danger, SimulationParameters p)
        {
            double opt = CpOpt(danger, p);
            if (opt <= 0) return 0;
            return Math.Max(0.0, opt - cpTotal) / opt;
        }

        // ── 밤 이후 (§3.5) ───────────────────────────────────────

        /// <summary>
        /// ★ Formula: 오늘 산 포션·식량은 전부 소진, 파손 = floor(W·WeaponBreakRate) / floor(A·ArmorBreakRate) (기획서: 5% / 8%).
        /// 파손 수는 <see cref="LastWeaponsBroken"/>/<see cref="LastArmorsBroken"/>에도 남는다.
        /// </summary>
        public (int weapons, int armors) ConsumeAndBreak(SimulationParameters p)
        {
            RationsToday = 0;
            PotionsToday = 0;

            int weapons = (int)Math.Floor(EquippedWeapons * p.WeaponBreakRate);
            int armors = (int)Math.Floor(EquippedArmors * p.ArmorBreakRate);
            EquippedWeapons -= weapons;
            EquippedArmors -= armors;
            LastWeaponsBroken = weapons;
            LastArmorsBroken = armors;
            return (weapons, armors);
        }

        /// <summary>
        /// ★ Formula: 마석 금화(승리에만) = BaseGold · (Danger/InitialDanger)^GoldExponent · GoldMult[grade].
        /// 던전 위험도가 클수록 많이 나온다. 실패는 0. 골드의 유일한 원천이다(이 값을 <see cref="EarnGold"/>로 더한다).
        /// </summary>
        public static long ManaGold(OutcomeGrade grade, long danger, SimulationParameters p)
        {
            double mult = p.GoldMultOf(grade);
            if (mult <= 0 || danger <= 0) return 0;
            double scale = Math.Pow((double)danger / p.InitialDanger, p.GoldExponent);
            return (long)Math.Floor(p.BaseGold * scale * mult);
        }

        /// <summary>수입을 더한다(마석 금화, 경쟁 상점의 재료 매입 대금). 음수는 넣을 수 없다.</summary>
        public void EarnGold(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "음수는 넣을 수 없다.");
            Cash += amount;
        }

        /// <summary>구매 대금을 뺀다. 현금이 모자라면 InvalidOperationException.</summary>
        public void Spend(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "음수는 넣을 수 없다.");
            if (amount > Cash) throw new InvalidOperationException($"모험가 현금 {Cash}로 {amount}를 낼 수 없다.");
            Cash -= amount;
        }

        /// <summary>
        /// ★ Formula: 생활비 = min(Cash, N · LivingCostPerCapita) (싱크, 기획서 §2.2 "입장료·세금"). 낸 금액을 돌려준다.
        /// </summary>
        public long PayLivingCost(SimulationParameters p)
        {
            long due = (long)Population * p.LivingCostPerCapita;
            long paid = Math.Min(Cash, due);
            Cash -= paid;
            return paid;
        }

        /// <summary>
        /// ★ Formula: 승리 시 ΔN = floor(r[grade] · N · (1 − N/N_max)), N_max = max(1, floor(PopulationAlpha · Danger)).
        /// N &gt; N_max면 ΔN이 음수다(내림이라 더 음수쪽). N은 0 아래로 내려가지 않고, 장비 수는 N으로 잘린다.
        /// 실패의 r은 PopulationRateOnFail(기본 0)이다. 실제로 바뀐 인구 차이를 돌려준다. <paramref name="danger"/>는 위험도 감소 이전 값이다.
        /// </summary>
        public int Grow(OutcomeGrade grade, long danger, SimulationParameters p)
        {
            double rate = p.PopulationRateOf(grade);
            if (rate <= 0) return 0;

            double nMax = Math.Max(1.0, Math.Floor(p.PopulationAlpha * danger));
            int delta = (int)Math.Floor(rate * Population * (1.0 - Population / nMax));

            int before = Population;
            Population = Math.Max(0, Population + delta);
            EquippedWeapons = Math.Min(EquippedWeapons, Population);
            EquippedArmors = Math.Min(EquippedArmors, Population);
            return Population - before;
        }

        // ── 구매 훅 (AdventurerPurchasing이 쓴다) ────────────────

        /// <summary>산 무기를 장착한다. 빈 무기 슬롯을 넘으면 InvalidOperationException.</summary>
        public void AddWeapons(int quantity)
        {
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            if (quantity > EmptyWeaponSlots) throw new InvalidOperationException($"빈 무기 슬롯 {EmptyWeaponSlots}개보다 많이 장착할 수 없다.");
            EquippedWeapons += quantity;
        }

        public void AddArmors(int quantity)
        {
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            if (quantity > EmptyArmorSlots) throw new InvalidOperationException($"빈 방어구 슬롯 {EmptyArmorSlots}개보다 많이 장착할 수 없다.");
            EquippedArmors += quantity;
        }

        public void AddRations(int quantity)
        {
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            RationsToday += quantity;
        }

        public void AddPotions(int quantity)
        {
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            PotionsToday += quantity;
        }
    }
}
