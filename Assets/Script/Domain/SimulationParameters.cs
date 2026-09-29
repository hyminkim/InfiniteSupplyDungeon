using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// Domain이 받는 밸런스 상수 묶음(도메인_모델.md §3). 기본값이 곧 문서의 값이다 — 기획서가 정한 값은
    /// 그대로, 기획이 비운 값은 <c>TODO(design)</c>로 표시해 답이 오면 프로퍼티 하나만 바꾸면 되게 한다.
    ///
    /// 공식 본문에는 상수를 직접 쓰지 않고 전부 여기서 읽는다. `init` 프로퍼티인 이유: 필드가 60개쯤이고
    /// 대부분 double이라 위치 인자 생성자는 순서가 뒤바뀌어도 컴파일이 통과한다 — 이름으로 짝을 맞추는
    /// 객체 초기화가 안전하다. 그래서 검증은 생성자가 아니라 <see cref="Validate"/>가 맡는다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class SimulationParameters
    {
        /// <summary>기본값 묶음. 호출마다 새 인스턴스라 배열 프로퍼티를 바꿔도 다른 호출자에게 새지 않는다.</summary>
        public static SimulationParameters Default => new SimulationParameters();

        // ── 품목 (§1) ────────────────────────────────────────────
        // TODO(design) 가격/가치: 기획서 예시끼리 서로 모순이라 자리표. 레시피(투입량)와 CP는 기획서 값이다.

        /// <summary>재료 기준 매입가. ItemId를 인덱스로 쓰며 완제품 칸은 0.</summary>
        public int[] BaseBuyPrice { get; init; } = MakeItemArray((ItemId.IronOre, 10), (ItemId.Leather, 12), (ItemId.Herb, 8), (ItemId.Foodstuff, 5));

        /// <summary>완제품 기준 가치(판매가의 기준). ItemId를 인덱스로 쓰며 재료 칸은 0.</summary>
        public int[] BaseValue { get; init; } = MakeItemArray((ItemId.IronSword, 60), (ItemId.LeatherArmor, 90), (ItemId.Potion, 15), (ItemId.Rations, 8));

        /// <summary>철검 1개의 전투력(ATK). 기획서 §5.2.</summary>
        public double CpSword { get; init; } = 10;
        /// <summary>가죽 갑옷 1개의 전투력(DEF). 기획서 §5.2.</summary>
        public double CpArmor { get; init; } = 15;
        /// <summary>맨몸 1인의 전투력. 기획서 §5.2.</summary>
        public double CpBare { get; init; } = 5;

        public int BaseBuyPriceOf(ItemId material) => BaseBuyPrice[(int)material];
        public int BaseValueOf(ItemId product) => BaseValue[(int)product];

        /// <summary>장비 1개의 기본 전투력(연구 전). 무기·방어구가 아니면 0.</summary>
        public double CpOf(ItemId product)
        {
            switch (product)
            {
                case ItemId.IronSword: return CpSword;
                case ItemId.LeatherArmor: return CpArmor;
                default: return 0;
            }
        }

        /// <summary>완제품 기준 가치의 평균(AvgCost). 모험가 구매력 · 소문 토픽의 기준선이다.</summary>
        public double AverageProductValue
        {
            get
            {
                double sum = 0;
                foreach (var product in ItemIds.Products) sum += BaseValue[(int)product];
                return sum / ItemIds.Products.Length;
            }
        }

        // ── 던전 (§3.1) ──────────────────────────────────────────
        public double RegenBase { get; init; } = 100;
        public double RegenGamma { get; init; } = 2;
        // TODO(design) Q7
        public double ReductionGreat { get; init; } = 0.20;
        public double ReductionSuccess { get; init; } = 0.10;
        // TODO(design) 초기 시장의 R_cp ≈ 1이 되도록 잡은 값.
        public long InitialDanger { get; init; } = 1600;
        // TODO(design) 기획서 예시 0.10은 100명을 못 먹여서 1.0으로 뒀다. Step 4에서 튜닝.
        public double SupplyValueRate { get; init; } = 1.0;
        public double SupplyMultGreat { get; init; } = 1.5;
        public double SupplyMultSuccess { get; init; } = 1.0;
        public double SupplyMultFail { get; init; } = 0.5;
        // TODO(design) 문서에 값이 없다. 재료 비중 w_i = floor + U(0,1)이 [0.5, 1.5]에 놓이도록 0.5.
        public double SupplyRatioFloor { get; init; } = 0.5;

        // ── 길드 할당 (§3.2) ─────────────────────────────────────
        public double CompetitorQuota { get; init; } = 0.5;

        // ── 전투력 (§3.3) ────────────────────────────────────────
        // TODO(design) 연구 레벨당 장비 전투력 증가율.
        public double ResearchCpBonus { get; init; } = 0.20;
        public double PotionBonusRate { get; init; } = 0.10;
        public double RationPenalty { get; init; } = 0.5;
        // TODO(design) 초기 시장.
        public int InitialPopulation { get; init; } = 100;
        public int InitialWeapons { get; init; } = 60;
        public int InitialArmors { get; init; } = 40;
        public long InitialAdventurerCash { get; init; } = 20000;

        // ── 전투 판정 (§3.4) ─────────────────────────────────────
        public double FailBase { get; init; } = 1.85;
        public double FailSlope { get; init; } = 1.80;
        public double FailMin { get; init; } = 0.05;
        public double FailMax { get; init; } = 0.95;
        public double GreatCap { get; init; } = 0.40;
        public double GreatSlope { get; init; } = 0.40;
        public double RaidBase { get; init; } = 0.15;
        public double RaidSlope { get; init; } = 0.10;
        public double RaidCap { get; init; } = 0.80;

        // ── 전투 후 (§3.5) ───────────────────────────────────────
        public double WeaponBreakRate { get; init; } = 0.05;
        public double ArmorBreakRate { get; init; } = 0.08;
        // TODO(design) 마석 금화.
        public double BaseGold { get; init; } = 2000;
        public double GoldExponent { get; init; } = 1.2;
        public double GoldMultGreat { get; init; } = 1.5;
        public double GoldMultSuccess { get; init; } = 1.0;
        // TODO(design) 생활비(입장료·세금).
        public int LivingCostPerCapita { get; init; } = 3;
        // TODO(design) Q7: HP_dungeon = Danger.
        public double PopulationRateGreat { get; init; } = 0.08;
        public double PopulationRateSuccess { get; init; } = 0.04;
        public double PopulationAlpha { get; init; } = 0.05;

        // ── 공시가 (§3.6) ────────────────────────────────────────
        // TODO(design) 탄력·클램프·완충.
        public double PriceElasticity { get; init; } = 0.5;
        public double PriceFloor { get; init; } = 0.5;
        public double PriceCeiling { get; init; } = 2.0;
        public double PriceSmoothing { get; init; } = 0.5;
        // TODO(design) 연구 레벨당 완제품 가치 증가율.
        public double ResearchValueBonus { get; init; } = 0.25;
        /// <summary>CP_opt = Danger · 이 값. 기획서 §5.2.</summary>
        public double CpOptMultiplier { get; init; } = 1.2;

        // ── 모험가 구매 (§3.7) ───────────────────────────────────
        public double SpendPropensity { get; init; } = 0.4;
        // TODO(design)
        public double MarketScale { get; init; } = 10000;
        public double ReservationTheta { get; init; } = 0.5;
        /// <summary>전투력이 CP_opt에 못 미칠 때의 장비 선호 지수(성능 중시).</summary>
        public double PreferenceBetaLow { get; init; } = 1.5;
        /// <summary>전투력이 CP_opt 이상일 때의 장비 선호 지수(가격 중시).</summary>
        public double PreferenceBetaHigh { get; init; } = 0.5;

        // ── 경쟁 상점 (§3.8) ─────────────────────────────────────
        // TODO(design) 문서에 값이 없다. 플레이어 시작 골드와 같게 뒀다.
        public long CompetitorInitialCash { get; init; } = 5000;

        // ── 플레이어 상점 (§3.9) ─────────────────────────────────
        public double DamagedWarehouseRate { get; init; } = 0.6;
        public double RaidLossRate { get; init; } = 0.30;
        // TODO(design)
        public double EmergencyExpansionMultiplier { get; init; } = 1.5;
        public long BaseRepairFee { get; init; } = 200;
        // TODO(design) §5.3의 유지비 식이 깨져 있다(Q4).
        public double BaseUpkeep { get; init; } = 20;
        public double UpkeepPerSlot { get; init; } = 0.5;
        // TODO(design) 초기 상점.
        public long InitialPlayerGold { get; init; } = 5000;
        public int InitialCraftCapacity { get; init; } = 20;
        public int InitialCounterCapacity { get; init; } = 30;
        public int InitialWarehouseCapacity { get; init; } = 100;

        /// <summary>
        /// 확장 비용 곡선. TODO(design) — 곡선 형태·값 모두 자리표(기획서에 없다). 곡선 모양의 스왑 지점은
        /// <see cref="ExpansionCurve.UnitCostAt"/> 하나다.
        /// </summary>
        public ExpansionCostTable ExpansionCosts { get; init; } = new ExpansionCostTable(
            warehouse: new ExpansionCurve(stepAmount: 10, baseUnitCost: 20, growthPerHundredCapacity: 20),
            counter: new ExpansionCurve(stepAmount: 5, baseUnitCost: 60, growthPerHundredCapacity: 60),
            workshop: new ExpansionCurve(stepAmount: 1, baseUnitCost: 150, growthPerHundredCapacity: 100));

        // ── 연구 (§3.10) ─────────────────────────────────────────
        // TODO(design)
        public long ResearchBaseCost { get; init; } = 1000;

        // ── 소문 (§5) ────────────────────────────────────────────
        // TODO(design)
        public double AmbiguityHighChance { get; init; } = 0.5;
        /// <summary>공급 추이 판정 대역(±). 기획서/문서 §5.</summary>
        public double SupplyTrendBand { get; init; } = 0.15;
        public double CashRichMultiple { get; init; } = 3;
        public double CashPoorMultiple { get; init; } = 1;
        public double ThreatDeficit { get; init; } = 0.2;

        // ── 이벤트 (EventScheduler가 읽는다 — 이름 유지) ─────────
        // TODO(design) 이벤트 수치 전부 미확정.
        public int EventDailyChancePerMyriad { get; init; } = 2000;
        public int MaxConcurrentEvents { get; init; } = 2;
        public int EventSupplyFloorPercent { get; init; } = 20;
        public int EventSupplyCeilingPercent { get; init; } = 200;
        public int EventDemandFloorPercent { get; init; } = 20;
        public int EventDemandCeilingPercent { get; init; } = 200;
        public int EventRiskBonusCap { get; init; } = 5000;

        // ── 등급별 조회 ──────────────────────────────────────────
        /// <summary>승리 시 위험도 감소율. 실패는 0.</summary>
        public double DangerReductionOf(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return ReductionGreat;
                case OutcomeGrade.Success: return ReductionSuccess;
                default: return 0;
            }
        }

        public double SupplyMultOf(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return SupplyMultGreat;
                case OutcomeGrade.Success: return SupplyMultSuccess;
                default: return SupplyMultFail;
            }
        }

        /// <summary>마석 금화 배율. 실패는 0(승리에만 나온다).</summary>
        public double GoldMultOf(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return GoldMultGreat;
                case OutcomeGrade.Success: return GoldMultSuccess;
                default: return 0;
            }
        }

        /// <summary>인구 성장률 r. 실패는 0(승리에만 성장한다).</summary>
        public double PopulationRateOf(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return PopulationRateGreat;
                case OutcomeGrade.Success: return PopulationRateSuccess;
                default: return 0;
            }
        }

        /// <summary>
        /// 값의 정합성을 검사한다. `init` 프로퍼티는 생성자를 거치지 않고 채울 수 있어서 검증을 여기 모았다.
        /// 어긋나면 ArgumentException / InvalidOperationException.
        /// </summary>
        public void Validate()
        {
            ValidateItemArray(BaseBuyPrice, nameof(BaseBuyPrice), ItemIds.Materials);
            ValidateItemArray(BaseValue, nameof(BaseValue), ItemIds.Products);

            Require(InitialDanger >= 1, nameof(InitialDanger), "1 이상이어야 한다.");
            Require(InitialPopulation >= 0, nameof(InitialPopulation), "음수일 수 없다.");
            Require(InitialWeapons >= 0 && InitialWeapons <= InitialPopulation, nameof(InitialWeapons), "0..인구여야 한다.");
            Require(InitialArmors >= 0 && InitialArmors <= InitialPopulation, nameof(InitialArmors), "0..인구여야 한다.");
            Require(InitialAdventurerCash >= 0 && InitialPlayerGold >= 0 && CompetitorInitialCash >= 0, nameof(InitialAdventurerCash), "초기 골드는 음수일 수 없다.");

            Require(PriceFloor > 0 && PriceFloor <= PriceCeiling, nameof(PriceFloor), "0 < 하한 <= 상한이어야 한다.");
            Require(PriceElasticity >= 0, nameof(PriceElasticity), "음수일 수 없다.");
            Require(PriceSmoothing >= 0 && PriceSmoothing <= 1, nameof(PriceSmoothing), "0..1이어야 한다.");

            Require(FailMin >= 0 && FailMin <= FailMax && FailMax <= 1, nameof(FailMin), "0 <= 하한 <= 상한 <= 1이어야 한다.");
            Require(GreatCap >= 0 && GreatCap <= 1, nameof(GreatCap), "0..1이어야 한다.");
            Require(RaidCap >= 0 && RaidCap <= 1, nameof(RaidCap), "0..1이어야 한다.");

            Require(CompetitorQuota >= 0 && CompetitorQuota <= 1, nameof(CompetitorQuota), "0..1이어야 한다.");
            Require(SupplyRatioFloor >= 0, nameof(SupplyRatioFloor), "음수일 수 없다.");
            Require(SpendPropensity >= 0 && SpendPropensity <= 1, nameof(SpendPropensity), "0..1이어야 한다.");
            Require(DamagedWarehouseRate >= 0 && DamagedWarehouseRate <= 1, nameof(DamagedWarehouseRate), "0..1이어야 한다.");
            Require(RaidLossRate >= 0 && RaidLossRate <= 1, nameof(RaidLossRate), "0..1이어야 한다.");
            Require(RationPenalty >= 0 && RationPenalty <= 1, nameof(RationPenalty), "0..1이어야 한다.");
            Require(AmbiguityHighChance >= 0 && AmbiguityHighChance <= 1, nameof(AmbiguityHighChance), "0..1이어야 한다.");
            Require(PopulationAlpha > 0, nameof(PopulationAlpha), "0보다 커야 한다.");
            Require(ExpansionCosts != null, nameof(ExpansionCosts), "null일 수 없다.");

            Require(EventSupplyFloorPercent <= EventSupplyCeilingPercent, nameof(EventSupplyFloorPercent), "하한 <= 상한이어야 한다.");
            Require(EventDemandFloorPercent <= EventDemandCeilingPercent, nameof(EventDemandFloorPercent), "하한 <= 상한이어야 한다.");
            Require(MaxConcurrentEvents >= 0, nameof(MaxConcurrentEvents), "음수일 수 없다.");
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
    }
}
