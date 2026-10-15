using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// Domain이 받는 밸런스 상수 묶음 — 명세 v1.1 §7.1 "조절 가능 기본 파라미터"의 코드 표현이다.
    /// 기본값이 곧 명세의 기본값이다. 명세가 비워 둔 값은 <c>판단</c> 주석으로 표시해 답이 오면 프로퍼티 하나만 바꾸면 되게 한다.
    ///
    /// 공식 본문에는 상수를 직접 쓰지 않고 전부 여기서 읽는다(명세 §7.1: 하드코딩 금지). `init` 프로퍼티인 이유:
    /// 필드가 50개쯤이고 대부분 double이라 위치 인자 생성자는 순서가 뒤바뀌어도 컴파일이 통과한다 —
    /// 이름으로 짝을 맞추는 객체 초기화가 안전하다. 그래서 검증은 생성자가 아니라 <see cref="Validate"/>가 맡는다.
    ///
    /// 품목별 값은 <see cref="ItemId"/>를 인덱스로 쓰는 배열이다(해당하지 않는 칸은 0).
    /// 옛 원본 기획서의 파라미터(경쟁 상점·탄력성·뉴스·연구·확장 등)는 v1.1 컷오버에서 모두 제거했다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class SimulationParameters
    {
        /// <summary>기본값 묶음. 호출마다 새 인스턴스라 배열 프로퍼티를 바꿔도 다른 호출자에게 새지 않는다.</summary>
        public static SimulationParameters Default => new SimulationParameters();

        // ── 인구 & 위험도 (§7.1, §4.3) ───────────────────────────
        /// <summary>N0 — 1일 차 모험가 인구(§7.1: 20).</summary>
        public int InitialPopulation { get; init; } = 20;
        /// <summary>c — 성공·대성공 1회당 인구 유입량(§5.9-4: 0.5).</summary>
        public double PopGrowthPerSuccess { get; init; } = 0.5;
        /// <summary>D0 — 1일 차 던전 위험도(§4.3.4: 250.0).</summary>
        public double InitialDanger { get; init; } = 250.0;
        /// <summary>BaseRegen — 일일 위험도 자연 회복량(§5.9-3: 10.0).</summary>
        public double BaseRegen { get; init; } = 10.0;
        /// <summary>RegenAcceleration — 난이도 가속 계수(§5.9-3: 1.0).</summary>
        public double RegenAcceleration { get; init; } = 1.0;

        // ── 던전 보상 (§5.1, §5.8-3) ─────────────────────────────
        /// <summary>α — Supply_value = α × D × M_result (§5.1: 20.0).</summary>
        public double SupplyValueAlpha { get; init; } = 20.0;
        /// <summary>대성공 채굴 배율 M_great(§5.1: 1.5).</summary>
        public double MultGreatSuccess { get; init; } = 1.5;
        /// <summary>
        /// 성공 시 최대 채굴 배율(p = 1일 때). 성공 배율은 MultFailure + (MultSuccess - MultFailure) × p 로 일반화한다
        /// (§7.1 설명: "진격률 p에 따라 multFailure ~ multSuccess 보간"). 기본값 0.4 / 1.0이면 명세 공식 0.4 + 0.6p와 같다.
        /// </summary>
        public double MultSuccess { get; init; } = 1.0;
        /// <summary>실패 채굴 배율 M_fail(§5.1: 0.4). 성공 보간의 하단이기도 하다.</summary>
        public double MultFailure { get; init; } = 0.4;

        /// <summary>대성공의 위험도 변동 ΔD(§5.8-3: -40).</summary>
        public double DangerDeltaGreat { get; init; } = -40;
        /// <summary>실패의 위험도 변동 ΔD(§5.8-3: +25).</summary>
        public double DangerDeltaFailure { get; init; } = 25;
        /// <summary>성공의 위험도 변동 계수. ΔD_success = coef × (1 - p) (§5.8-3: 25).</summary>
        public double DangerDeltaSuccessCoef { get; init; } = 25;

        // ── 품목 (§4.2 표, §5.1 배분율) ──────────────────────────
        /// <summary>
        /// Ratio_i — 원재료 가치 배분율(§5.1-2). ItemId 인덱스, 원재료 칸만 쓰고 합계는 1.0(고정). Validate가 1e-9 이내로 확인한다.
        /// 마석 .15 / 고기(Foodstuff) .30 / 약초 .25 / 철광석 .15 / 가죽 .15.
        /// </summary>
        public double[] MaterialRatio { get; init; } = MakeRatioArray();

        /// <summary>원재료 기초가 BasePrice_i(§4.2 표). ItemId 인덱스, 완제품 칸은 0. 철광석 150 / 가죽 100 / 약초 100 / 고기 100 / 마석 200.</summary>
        public int[] BaseBuyPrice { get; init; } = MakeItemArray(
            (ItemId.IronOre, 150), (ItemId.Leather, 100), (ItemId.Herb, 100), (ItemId.Foodstuff, 100), (ItemId.ManaStone, 200));

        /// <summary>완제품 기초가 BasePrice_j(§4.2 표). ItemId 인덱스, 원재료 칸은 0. 철검 450 / 갑옷 450 / 포션 75 / 식량 50.</summary>
        public int[] BaseValue { get; init; } = MakeItemArray(
            (ItemId.IronSword, 450), (ItemId.LeatherArmor, 450), (ItemId.Potion, 75), (ItemId.Rations, 50));

        public int BaseBuyPriceOf(ItemId material) => BaseBuyPrice[(int)material];
        public int BaseValueOf(ItemId product) => BaseValue[(int)product];
        public double RatioOf(ItemId material) => MaterialRatio[(int)material];

        // ── 장비 파손 · 습격 · 전투 (§5.8, §5.9) ─────────────────
        /// <summary>무기 개별 파손 확률(§5.9-1: 0.08).</summary>
        public double BreakRateWeapon { get; init; } = 0.08;
        /// <summary>방어구 개별 파손 확률(§5.9-1: 0.05).</summary>
        public double BreakRateArmor { get; init; } = 0.05;
        /// <summary>P_raid — 원정 실패 시 습격 확률(§5.9-2: 1.0).</summary>
        public double RaidChanceOnFail { get; init; } = 1.0;
        /// <summary>k — 목표 심도 계수. D_target = k × D (§5.8-1: 10.0).</summary>
        public double TargetDepthCoef { get; init; } = 10.0;
        /// <summary>K — 방어력 기준 계수(§5.8-1: 150.0).</summary>
        public double DefenseCoefK { get; init; } = 150.0;
        /// <summary>Heal — 포션 1개당 기력 회복량(§5.8-2: 40).</summary>
        public int PotionHeal { get; init; } = 40;
        /// <summary>T_max — 원정 제한 턴 수(§5.8: 20).</summary>
        public int MaxTurns { get; init; } = 20;
        /// <summary>철검 1자루의 공격력. v_max = ATK_total(§5.8-1) — 1일 차 20자루 = 200 이므로 10. (§4.2의 CombatStat; 수치는 §5.8 예시에서 역산)</summary>
        public double AtkPerSword { get; init; } = 10;
        /// <summary>가죽 갑옷 1벌의 방어력. 20벌 = 300 이므로 15 (§5.8-1 예시에서 역산).</summary>
        public double DefPerArmor { get; init; } = 15;
        /// <summary>인구 1명당 최대 기력. S_max = 100 × N (§5.8-2).</summary>
        public double StaminaPerAdventurer { get; init; } = 100;
        /// <summary>환경 기초 피로도 비율. C = S_max × 0.05 × E_fatigue (§5.8-1).</summary>
        public double EnvFatigueRate { get; init; } = 0.05;

        // ── 구매 가중치 · 길드 (§5.3, §5.6, §7.1) ────────────────
        /// <summary>buyWeight — 예산 부족 시 완제품 구매 가중치(§5.6). ItemId 인덱스, 완제품 칸만 쓴다. 식량 4 / 철검 3 / 갑옷 3 / 포션 1.</summary>
        public double[] BuyWeight { get; init; } = MakeWeightArray(
            (ItemId.Rations, 4), (ItemId.IronSword, 3), (ItemId.LeatherArmor, 3), (ItemId.Potion, 1));
        /// <summary>guildWeightFloor — 길드 원재료 매입 가중치 하한(§5.3: 0.1).</summary>
        public double GuildWeightFloor { get; init; } = 0.1;
        /// <summary>GuildQuotaRatio — 길드 선배정 쿼터율(§5.1: 0.5).</summary>
        public double GuildQuotaRatio { get; init; } = 0.5;
        /// <summary>MagicPeg — 마석 1개당 왕국 고정 환전가(§5.3: 200).</summary>
        public int MagicPegValue { get; init; } = 200;
        /// <summary>M_life — 1인당 기본 생계·위험 감수 마진(§5.2-2: 25 G).</summary>
        public double MLife { get; init; } = 25;

        // ── 초기 자금 · 재고 (§4.3) ──────────────────────────────
        public long InitialPlayerGold { get; init; } = 2000;
        public long InitialMarketCash { get; init; } = 10000;
        public long InitialGuildGold { get; init; } = 10000;
        /// <summary>길드 완제품 시작 재고(§4.3.2: 4종 각 20). ItemId 인덱스, 완제품 칸만 쓴다.</summary>
        public int[] InitialGuildProductStock { get; init; } = MakeItemArray(
            (ItemId.IronSword, 20), (ItemId.LeatherArmor, 20), (ItemId.Potion, 20), (ItemId.Rations, 20));

        public int InitialCapWarehouse { get; init; } = 50;
        public int InitialCapCraft { get; init; } = 20;
        public int InitialCapCounter { get; init; } = 20;

        // ── 상점 사양 (§5.7, §5.9) ───────────────────────────────
        /// <summary>수리비 기준. Cost_repair = RepairFeeBase × WarehouseLevel (§5.9-2: 200).</summary>
        public int RepairFeeBase { get; init; } = 200;
        /// <summary>매일 창고 유지비 고정분(§5.7-3: 0, 비활성).</summary>
        public int MaintBase { get; init; } = 0;
        /// <summary>매일 창고 유지비 칸당 비용(§5.7-3: 0, 비활성).</summary>
        public int MaintPerSlot { get; init; } = 0;
        /// <summary>습격 소멸 비율(§5.9-2: 30%).</summary>
        public double RaidLossRate { get; init; } = 0.30;
        /// <summary>창고 파손 시 유효 용량 비율(§5.7-2: 60%).</summary>
        public double DamagedWarehouseRate { get; init; } = 0.60;

        // ── 사건 (§7.1) ──────────────────────────────────────────
        /// <summary>하루 사건 발생 수 0/1/2/3의 확률(§7.1: 0.3/0.4/0.2/0.1, 합계 1). 단계 3에서 쓴다.</summary>
        public double[] EventCountWeights { get; init; } = new[] { 0.3, 0.4, 0.2, 0.1 };

        // ── 명세 공백 ────────────────────────────────────────────
        /// <summary>
        /// 판단(명세 공백): PrevRawCR / PrevProductCR의 초기값. §4.3.3이 "— (1일 차 결산에서 처음 산출)"로 비워 두었는데
        /// 2일 차 시세 계산이 그 값을 읽기 전에 1일 차 결산(⑨)이 항상 먼저 값을 채우므로 정상 루프에선 쓰이지 않는다.
        /// 분모가 0이라 측정되지 않은 날의 "전날 값 유지"(§5.2-3)에도 첫 값이 필요해서 중립값 0.5(수급 균형, §5.2-4)를 둔다.
        /// </summary>
        public double InitialConsumptionRate { get; init; } = 0.5;

        // ── 등급별 조회 ──────────────────────────────────────────

        /// <summary>
        /// ★ Formula §5.1-1 M_result: 대성공 = MultGreatSuccess, 성공 = MultFailure + (MultSuccess - MultFailure) × p, 실패 = MultFailure.
        /// p는 [0,1]로 클램프한다(§5.8: p = min(1, x/D_target), 음수 방지).
        /// </summary>
        public double MiningMultiplierOf(OutcomeGrade grade, double progress)
        {
            double p = Math.Min(1.0, Math.Max(0.0, progress));
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return MultGreatSuccess;
                case OutcomeGrade.Success: return MultFailure + (MultSuccess - MultFailure) * p;
                default: return MultFailure;
            }
        }

        /// <summary>★ Formula §5.8-3 ΔD_result: 대성공 -40, 성공 +25 × (1 - p), 실패 +25.</summary>
        public double DangerDeltaOf(OutcomeGrade grade, double progress)
        {
            double p = Math.Min(1.0, Math.Max(0.0, progress));
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return DangerDeltaGreat;
                case OutcomeGrade.Success: return DangerDeltaSuccessCoef * (1.0 - p);
                default: return DangerDeltaFailure;
            }
        }

        /// <summary>장비(철검/가죽 갑옷)의 개별 파손 확률 기본값(§5.9-1). 장비가 아니면 0(식량·포션은 파손이 아니라 소모).</summary>
        public double BreakRateOf(ItemId equipment)
        {
            switch (equipment)
            {
                case ItemId.IronSword: return BreakRateWeapon;
                case ItemId.LeatherArmor: return BreakRateArmor;
                default: return 0;
            }
        }

        /// <summary>
        /// 값의 정합성을 검사한다. `init` 프로퍼티는 생성자를 거치지 않고 채울 수 있어서 검증을 여기 모았다.
        /// 어긋나면 ArgumentException / ArgumentNullException.
        /// </summary>
        public void Validate()
        {
            ValidateItemArray(BaseBuyPrice, nameof(BaseBuyPrice), ItemIds.Materials);
            ValidateItemArray(BaseValue, nameof(BaseValue), ItemIds.Products);
            ValidateRatios();
            ValidateBuyWeights();
            ValidateGuildStock();
            ValidateEventWeights();

            Require(InitialPopulation >= 1, nameof(InitialPopulation), "1 이상이어야 한다(§6: N ≥ 1).");
            Require(IsFinite(PopGrowthPerSuccess) && PopGrowthPerSuccess >= 0, nameof(PopGrowthPerSuccess), "음수·NaN일 수 없다.");
            Require(IsFinite(InitialDanger) && InitialDanger >= 1, nameof(InitialDanger), "1 이상이어야 한다(§6: D ≥ 1).");
            Require(IsFinite(BaseRegen) && IsFinite(RegenAcceleration), nameof(BaseRegen), "NaN·무한일 수 없다.");

            Require(IsFinite(SupplyValueAlpha) && SupplyValueAlpha >= 0, nameof(SupplyValueAlpha), "음수·NaN일 수 없다.");
            Require(MultFailure >= 0 && MultSuccess >= 0 && MultGreatSuccess >= 0, nameof(MultFailure), "채굴 배율은 음수일 수 없다.");
            Require(IsFinite(DangerDeltaGreat) && IsFinite(DangerDeltaFailure) && IsFinite(DangerDeltaSuccessCoef), nameof(DangerDeltaGreat), "NaN·무한일 수 없다.");

            Require(BreakRateWeapon >= 0 && BreakRateWeapon <= 1, nameof(BreakRateWeapon), "0..1이어야 한다.");
            Require(BreakRateArmor >= 0 && BreakRateArmor <= 1, nameof(BreakRateArmor), "0..1이어야 한다.");
            Require(RaidChanceOnFail >= 0 && RaidChanceOnFail <= 1, nameof(RaidChanceOnFail), "0..1이어야 한다.");
            Require(TargetDepthCoef > 0, nameof(TargetDepthCoef), "0보다 커야 한다.");
            Require(DefenseCoefK > 0, nameof(DefenseCoefK), "0보다 커야 한다(0 나누기 방지).");
            Require(PotionHeal >= 0, nameof(PotionHeal), "음수일 수 없다.");
            Require(MaxTurns >= 1, nameof(MaxTurns), "1 이상이어야 한다.");
            Require(AtkPerSword >= 0 && DefPerArmor >= 0, nameof(AtkPerSword), "음수일 수 없다.");
            Require(StaminaPerAdventurer > 0, nameof(StaminaPerAdventurer), "0보다 커야 한다.");
            Require(EnvFatigueRate >= 0, nameof(EnvFatigueRate), "음수일 수 없다.");

            Require(GuildWeightFloor >= 0 && GuildWeightFloor <= 1, nameof(GuildWeightFloor), "0..1이어야 한다.");
            Require(GuildQuotaRatio >= 0 && GuildQuotaRatio <= 1, nameof(GuildQuotaRatio), "0..1이어야 한다.");
            Require(MagicPegValue >= 1, nameof(MagicPegValue), "1 이상이어야 한다.");
            Require(MLife >= 0, nameof(MLife), "음수일 수 없다.");

            Require(InitialPlayerGold >= 0 && InitialMarketCash >= 0 && InitialGuildGold >= 0, nameof(InitialPlayerGold), "초기 골드는 음수일 수 없다.");
            Require(InitialCapWarehouse >= 0 && InitialCapCraft >= 0 && InitialCapCounter >= 0, nameof(InitialCapWarehouse), "초기 용량은 음수일 수 없다.");

            Require(RepairFeeBase >= 0 && MaintBase >= 0 && MaintPerSlot >= 0, nameof(RepairFeeBase), "비용은 음수일 수 없다.");
            Require(RaidLossRate >= 0 && RaidLossRate <= 1, nameof(RaidLossRate), "0..1이어야 한다.");
            Require(DamagedWarehouseRate >= 0 && DamagedWarehouseRate <= 1, nameof(DamagedWarehouseRate), "0..1이어야 한다.");
            Require(InitialConsumptionRate >= 0 && InitialConsumptionRate <= 1, nameof(InitialConsumptionRate), "0..1이어야 한다.");
        }

        static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        void ValidateRatios()
        {
            if (MaterialRatio == null) throw new ArgumentNullException(nameof(MaterialRatio));
            if (MaterialRatio.Length != ItemIds.Count)
                throw new ArgumentException($"{nameof(MaterialRatio)} 배열은 {ItemIds.Count}칸이어야 하는데 {MaterialRatio.Length}칸이다.", nameof(MaterialRatio));

            double sum = 0;
            foreach (var material in ItemIds.Materials)
            {
                double ratio = MaterialRatio[(int)material];
                Require(IsFinite(ratio) && ratio >= 0, nameof(MaterialRatio), $"[{material}]는 음수·NaN일 수 없다(값 {ratio}).");
                sum += ratio;
            }
            Require(Math.Abs(sum - 1.0) <= 1e-9, nameof(MaterialRatio), $"원재료 배분율 합계는 1.0이어야 한다(§5.1-2, 값 {sum}).");
        }

        void ValidateBuyWeights()
        {
            if (BuyWeight == null) throw new ArgumentNullException(nameof(BuyWeight));
            if (BuyWeight.Length != ItemIds.Count)
                throw new ArgumentException($"{nameof(BuyWeight)} 배열은 {ItemIds.Count}칸이어야 하는데 {BuyWeight.Length}칸이다.", nameof(BuyWeight));
            foreach (var product in ItemIds.Products)
                Require(IsFinite(BuyWeight[(int)product]) && BuyWeight[(int)product] > 0, nameof(BuyWeight), $"[{product}]는 0보다 커야 한다.");
        }

        void ValidateGuildStock()
        {
            if (InitialGuildProductStock == null) throw new ArgumentNullException(nameof(InitialGuildProductStock));
            if (InitialGuildProductStock.Length != ItemIds.Count)
                throw new ArgumentException($"{nameof(InitialGuildProductStock)} 배열은 {ItemIds.Count}칸이어야 하는데 {InitialGuildProductStock.Length}칸이다.", nameof(InitialGuildProductStock));
            for (int i = 0; i < InitialGuildProductStock.Length; i++)
            {
                int quantity = InitialGuildProductStock[i];
                Require(quantity >= 0, nameof(InitialGuildProductStock), $"[{(ItemId)i}]는 음수일 수 없다(값 {quantity}).");
                Require(quantity == 0 || ItemIds.IsProduct((ItemId)i), nameof(InitialGuildProductStock), $"[{(ItemId)i}]는 완제품이 아니다.");
            }
        }

        void ValidateEventWeights()
        {
            if (EventCountWeights == null) throw new ArgumentNullException(nameof(EventCountWeights));
            Require(EventCountWeights.Length == 4, nameof(EventCountWeights), "발생 수 0/1/2/3 네 칸이어야 한다.");
            double sum = 0;
            foreach (var w in EventCountWeights)
            {
                Require(IsFinite(w) && w >= 0 && w <= 1, nameof(EventCountWeights), "각 값은 0..1이어야 한다.");
                sum += w;
            }
            Require(Math.Abs(sum - 1.0) <= 1e-9, nameof(EventCountWeights), $"합계는 1.0이어야 한다(값 {sum}).");
        }

        static void Require(bool condition, string name, string message)
        {
            if (!condition) throw new ArgumentException($"{name}: {message}", name);
        }

        // 지정한 품목들이 전부 1 이상이고, 나머지 칸은 쓰이지 않는다.
        static void ValidateItemArray(int[] values, string name, ItemId[] required)
        {
            if (values == null) throw new ArgumentNullException(name);
            if (values.Length != ItemIds.Count)
                throw new ArgumentException($"{name} 배열은 {ItemIds.Count}칸이어야 하는데 {values.Length}칸이다.", name);
            foreach (var id in required)
                if (values[(int)id] < 1)
                    throw new ArgumentException($"{name}[{id}]는 1 이상이어야 한다(값 {values[(int)id]}).", name);
        }

        static int[] MakeItemArray(params (ItemId id, int value)[] entries)
        {
            var array = new int[ItemIds.Count];
            foreach (var (id, value) in entries) array[(int)id] = value;
            return array;
        }

        static double[] MakeWeightArray(params (ItemId id, double value)[] entries)
        {
            var array = new double[ItemIds.Count];
            foreach (var (id, value) in entries) array[(int)id] = value;
            return array;
        }

        static double[] MakeRatioArray() => MakeWeightArray(
            (ItemId.ManaStone, 0.15), (ItemId.Foodstuff, 0.30), (ItemId.Herb, 0.25), (ItemId.IronOre, 0.15), (ItemId.Leather, 0.15));
    }
}
