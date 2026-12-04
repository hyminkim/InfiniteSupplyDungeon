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
        /// <summary>c — 성공·대성공 1회당 인구 유입량(§5.9-4: 2).</summary>
        public double PopGrowthPerSuccess { get; init; } = 2;
        /// <summary>D0 — 1일 차 던전 위험도(§4.3.4: 250.0).</summary>
        public double InitialDanger { get; init; } = 250.0;

        // ── 던전 보상 (§5.1, §5.8-3) ─────────────────────────────
        /// <summary>α — Supply_value = α × D (경제 개편: 20.0). 원정 결과(대성공/성공/실패)에 따른 배율은 없다.</summary>
        public double SupplyValueAlpha { get; init; } = 20.0;


        // ── 던전 노르마 (던전 노르마 문서 §1, §3~§5) ─────────────
        /// <summary>던전 기한(일). 이 날수 안에 체력을 0으로 못 만들면 마을이 멸망한다(노르마 §1-1: 7).</summary>
        public int DungeonDeadlineDays { get; init; } = 7;
        /// <summary>던전 체력 = 이 값 × 위험도(노르마 §1-5: 36). 첫 던전은 <see cref="FirstDungeonHpPerDanger"/>.</summary>
        public double DungeonHpPerDanger { get; init; } = 36;
        /// <summary>첫 던전의 체력 = 이 값 × 위험도(노르마 §1-5: 32).</summary>
        public double FirstDungeonHpPerDanger { get; init; } = 32;
        /// <summary>실패한 밤의 장비 파손률 배수(노르마 §3: 3). 파손률 = min(1, 평소 × E^break × 이 값).</summary>
        public double FailBreakMultiplier { get; init; } = 3;
        /// <summary>대성공 다음 날 아침 추가 채굴량 비율 = 하루 채굴량 × 이 값(노르마 §4: 0.5).</summary>
        public double ClearBonusSupplyRate { get; init; } = 0.5;
        /// <summary>추가 채굴량 중 마석에 남기는 비율(노르마 §4-2: 0.25).</summary>
        public double ClearBonusManaShare { get; init; } = 0.25;
        /// <summary>던전 공략 시 다음 위험도에 더하는 기본 증가분(노르마 §5-2: 110).</summary>
        public double DangerStepOnClear { get; init; } = 110;
        /// <summary>이번 던전의 실패 밤 1회당 다음 위험도 가산(노르마 §5-2: 20).</summary>
        public double DangerPerFail { get; init; } = 20;
        /// <summary>공략 시 남은 일수 1일당 다음 위험도 감산(노르마 §5-2: 20).</summary>
        public double DangerPerDayLeft { get; init; } = 20;
        /// <summary>
        /// 습격 뒤 수리비를 못 내는 패배를 게임 오버로 칠 것인가(기본 true). false면 <see cref="EconomySimulation.IsDefeated"/> 플래그만 서고 게임은 계속된다 —
        /// 시뮬레이터가 기획자의 수치를 재현하기 위한 스위치다.
        /// </summary>
        public bool RepairDefeatEndsGame { get; init; } = true;

        // ── 품목 (§4.2 표, §5.1 배분율) ──────────────────────────
        /// <summary>
        /// Ratio_i — 원재료 가치 배분율(§5.1-2). ItemId 인덱스, 원재료 칸만 쓴다. 경제 개편으로 합계가 1.0이 아니다(합 1.3이 의도값) — 합계 검사는 없다.
        /// 철광석 .20 / 가죽 .15 / 약초 .20 / 고기(Foodstuff) .15 / 마석 .60.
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
        /// <summary>인구 1명당 방어력 기준 계수. 흡수 비율 = (계수 × N) / (계수 × N + DEF_total) (§5.8-1: 3.75).</summary>
        public double DefenseCoefPerPop { get; init; } = 3.75;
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
        /// <summary>환경 기초 피로도 비율. C = S_max × 0.0475 × E_fatigue (§5.8-1, 경제 개편).</summary>
        public double EnvFatigueRate { get; init; } = 0.0475;

        // ── 구매 가중치 · 길드 (§5.3, §5.6, §7.1) ────────────────
        /// <summary>buyWeight — 예산 부족 시 완제품 구매 가중치(§5.6). ItemId 인덱스, 완제품 칸만 쓴다. 식량 4 / 철검 3 / 갑옷 3 / 포션 1.</summary>
        public double[] BuyWeight { get; init; } = MakeWeightArray(
            (ItemId.Rations, 4), (ItemId.IronSword, 3), (ItemId.LeatherArmor, 3), (ItemId.Potion, 1));
        /// <summary>guildWeightFloor — 길드 원재료 매입 가중치 하한(§5.3: 0.1).</summary>
        public double GuildWeightFloor { get; init; } = 0.1;
        /// <summary>MagicPeg — 마석 1개당 왕국 고정 환전가(§5.3: 200).</summary>
        public int MagicPegValue { get; init; } = 200;
        /// <summary>M_life — 1인당 기본 생계·위험 감수 마진(§5.2-2: 25 G).</summary>
        public double MLife { get; init; } = 25;

        // ── 초기 자금 · 재고 (§4.3) ──────────────────────────────
        public long InitialPlayerGold { get; init; } = 2000;
        public long InitialMarketCash { get; init; } = 30000;
        public long InitialGuildGold { get; init; } = 10000;
        /// <summary>길드 완제품 시작 재고(경제 개편: 식량 8 / 포션·철검·갑옷 각 12). ItemId 인덱스, 완제품 칸만 쓴다.</summary>
        public int[] InitialGuildProductStock { get; init; } = MakeItemArray(
            (ItemId.IronSword, 12), (ItemId.LeatherArmor, 12), (ItemId.Potion, 12), (ItemId.Rations, 8));
        /// <summary>플레이어 창고 시작 재고(경제 개편: 식량 8 / 나머지 각 4). ItemId 인덱스, 완제품 칸만 쓴다.</summary>
        public int[] InitialPlayerStock { get; init; } = MakeItemArray(
            (ItemId.IronSword, 4), (ItemId.LeatherArmor, 4), (ItemId.Potion, 4), (ItemId.Rations, 8));

        public int InitialCapWarehouse { get; init; } = 50;
        public int InitialCapCraft { get; init; } = 20;
        public int InitialCapCounter { get; init; } = 20;

        // ── 상점 사양 (§5.7, §5.9) ───────────────────────────────
        /// <summary>수리비 기준(창고 칸당). Cost_repair = RepairFeeBase × 창고 기본 용량(경제 개편: 10).</summary>
        public int RepairFeeBase { get; init; } = 10;
        /// <summary>매일 창고 유지비 고정분(§5.7-3: 0, 비활성).</summary>
        public int MaintBase { get; init; } = 0;
        /// <summary>매일 창고 유지비 칸당 비용(§5.7-3: 0, 비활성).</summary>
        public int MaintPerSlot { get; init; } = 0;
        /// <summary>습격 소멸 비율(§5.9-2: 30%).</summary>
        public double RaidLossRate { get; init; } = 0.30;
        /// <summary>창고 파손 시 유효 용량 비율(§5.7-2: 60%).</summary>
        public double DamagedWarehouseRate { get; init; } = 0.60;

        // ── R&D 연구소 (R&D 기획서 v1.0 §4.2) ───────────────────
        // TODO(기획) R&D 기획서 v1.0 §4.2 임시값 — 시뮬레이션·플레이 테스트로 조율한다.
        /// <summary>창고 확장 Lv.1 마석 비용(기본 2, 유효 1 ~ 50).</summary>
        public int RndWarehouseBaseCost { get; init; } = 2;
        /// <summary>창고 확장 레벨당 추가 마석 비용(기본 2, 유효 0 ~ 50).</summary>
        public int RndWarehouseCostStep { get; init; } = 2;
        /// <summary>창고 확장 레벨당 용량 증가량(칸)(기본 20, 유효 5 ~ 100).</summary>
        public int RndWarehouseCapStep { get; init; } = 20;
        /// <summary>매장(매대) 확장 Lv.1 마석 비용(기본 2, 유효 1 ~ 50).</summary>
        public int RndCounterBaseCost { get; init; } = 2;
        /// <summary>매장(매대) 확장 레벨당 추가 마석 비용(기본 2, 유효 0 ~ 50).</summary>
        public int RndCounterCostStep { get; init; } = 2;
        /// <summary>매장(매대) 확장 레벨당 용량 증가량(칸)(기본 10, 유효 2 ~ 50).</summary>
        public int RndCounterCapStep { get; init; } = 10;
        /// <summary>공방 확장 Lv.1 마석 비용(기본 2, 유효 1 ~ 50).</summary>
        public int RndCraftBaseCost { get; init; } = 2;
        /// <summary>공방 확장 레벨당 추가 마석 비용(기본 2, 유효 0 ~ 50).</summary>
        public int RndCraftCostStep { get; init; } = 2;
        /// <summary>공방 확장 레벨당 일일 가공 횟수 증가량(회)(기본 10, 유효 2 ~ 50).</summary>
        public int RndCraftCapStep { get; init; } = 10;
        /// <summary>무기 품질 개선 Lv.1 마석 비용(기본 3, 유효 1 ~ 50).</summary>
        public int RndWeaponBaseCost { get; init; } = 3;
        /// <summary>무기 품질 개선 레벨당 추가 마석 비용(기본 3, 유효 0 ~ 50).</summary>
        public int RndWeaponCostStep { get; init; } = 3;
        /// <summary>무기 품질 개선 레벨당 ATK 증가량(기본 10, 유효 1 ~ 50).</summary>
        public int RndWeaponAtkStep { get; init; } = 10;
        /// <summary>방어구 품질 개선 Lv.1 마석 비용(기본 3, 유효 1 ~ 50).</summary>
        public int RndArmorBaseCost { get; init; } = 3;
        /// <summary>방어구 품질 개선 레벨당 추가 마석 비용(기본 3, 유효 0 ~ 50).</summary>
        public int RndArmorCostStep { get; init; } = 3;
        /// <summary>방어구 품질 개선 레벨당 DEF 증가량(기본 15, 유효 1 ~ 50).</summary>
        public int RndArmorDefStep { get; init; } = 15;
        /// <summary>포션 품질 개선 Lv.1 마석 비용(기본 2, 유효 1 ~ 50).</summary>
        public int RndPotionBaseCost { get; init; } = 2;
        /// <summary>포션 품질 개선 레벨당 추가 마석 비용(기본 2, 유효 0 ~ 50).</summary>
        public int RndPotionCostStep { get; init; } = 2;
        /// <summary>포션 품질 개선 레벨당 회복량(Heal) 증가량(기본 15, 유효 5 ~ 100).</summary>
        public int RndPotionHealStep { get; init; } = 15;
        /// <summary>품질 1레벨당 해당 품목 기초가(BasePrice) 상승 비율(기본 0.25, 유효 0.0 ~ 1.0).</summary>
        public double RndQualityPriceScale { get; init; } = 0.25;
        /// <summary>선물 거래 해금(단발) 마석 비용(기본 5, 유효 1 ~ 100).</summary>
        public int RndFuturesUnlockCost { get; init; } = 5;
        /// <summary>선물 거래 해금 시 기본 제공 배율(기본 2.0, 유효 1.5 ~ 5.0).</summary>
        public double RndFuturesBaseMultiplier { get; init; } = 2.0;
        /// <summary>선물 거래 배율 확장 Lv.1 마석 비용(기본 4, 유효 1 ~ 50).</summary>
        public int RndFuturesMultBaseCost { get; init; } = 4;
        /// <summary>선물 거래 배율 확장 레벨당 추가 마석 비용(기본 3, 유효 0 ~ 50).</summary>
        public int RndFuturesMultCostStep { get; init; } = 3;
        /// <summary>선물 거래 배율 확장 레벨당 최대 배율 증가량(기본 1.0, 유효 0.5 ~ 5.0).</summary>
        public double RndFuturesMultStep { get; init; } = 1.0;

        // ── 선물 거래 (선물 거래 시스템 §7.3) ────────────────────
        // TODO(기획) 선물 거래 시스템 v1.0 §7.3 — "(확정)" 외 수치는 임시값이며 플레이 테스트 로그로 조정한다.
        /// <summary>최소 만기 일수(기본 2 확정, 유효 1 ~ 3).</summary>
        public int FuturesMinTerm { get; init; } = 2;
        /// <summary>최대 만기 일수(기본 5 확정, 유효 2 ~ 10, 최소 만기 이상).</summary>
        public int FuturesMaxTerm { get; init; } = 5;
        /// <summary>계약 금액 대비 수수료율(소멸, 기본 0.0 확정 = 비활성, 유효 0.0 ~ 0.1).</summary>
        public double FuturesFeeRate { get; init; } = 0.0;
        /// <summary>레버리지 상한 산출용 평균 원정 결과 배율 M_expected(기본 0.85, 유효 0.4 ~ 1.5).</summary>
        public double FuturesExpectedM { get; init; } = 0.85;
        /// <summary>기대 길드 매입 누적량 중 계약 가능 비율(기본 0.8, 유효 0.1 ~ 1.0).</summary>
        public double FuturesLevCapRatio { get; init; } = 0.8;
        /// <summary>리버스 1건이 묶을 수 있는 상단 가용 금고 비율(기본 0.3, 유효 0.05 ~ 1.0).</summary>
        public double FuturesRevVaultRatio { get; init; } = 0.3;

        // ── 경제 개편: 길드 재고 · 수급 시세 · 전투 노이즈 · 거짓 소문 ──
        /// <summary>길드 목표 재고 배율. 목표 = 오늘 수요 × 이 값(기본 1.0, 0 이상).</summary>
        public double GuildStockRatio { get; init; } = 1.0;
        /// <summary>식량 비축 일수. 모험가는 인구 × 이 값까지 식량을 쌓아 두려 한다(기본 2, 1 이상).</summary>
        public int RationStockDays { get; init; } = 2;
        /// <summary>수요곡선 기울기 k. 시세 배율 = exp(−k × (공급/필요량 − 1))(기본 0.7, 0 이상).</summary>
        public double PriceCurveK { get; init; } = 0.7;
        /// <summary>모험가 몫 비율. 구매력 지수의 분모에 쓰는 전체 통화 중 모험가가 가져야 할 몫(기본 0.75, 0 초과 1 미만).</summary>
        public double AdventurerMoneyShare { get; init; } = 0.75;
        /// <summary>마석 1인당 기준 수요량. 마석 시세의 필요량 = 이 값 × 인구(기본 0.5, 0 초과).</summary>
        public double ManaStonePerCapita { get; init; } = 0.5;
        /// <summary>전투 노이즈 폭. 원정마다 피로도·목표 심도에 (1 + ε), ε ∈ [-폭, +폭)(기본 0.25, 0 이상 1 미만).</summary>
        public double CombatNoise { get; init; } = 0.25;
        /// <summary>거짓 소문 비율. 소문은 공개되지만 이 확률로 효과가 등록되지 않는다(기본 0.1, 0..1).</summary>
        public double RumourFalseRate { get; init; } = 0.1;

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
            ValidateProductStockArray(InitialPlayerStock, nameof(InitialPlayerStock));
            ValidateEventWeights();

            Require(InitialPopulation >= 1, nameof(InitialPopulation), "1 이상이어야 한다(§6: N ≥ 1).");
            Require(IsFinite(PopGrowthPerSuccess) && PopGrowthPerSuccess >= 0, nameof(PopGrowthPerSuccess), "음수·NaN일 수 없다.");
            Require(IsFinite(InitialDanger) && InitialDanger >= 1, nameof(InitialDanger), "1 이상이어야 한다(§6: D ≥ 1).");

            Require(IsFinite(SupplyValueAlpha) && SupplyValueAlpha >= 0, nameof(SupplyValueAlpha), "음수·NaN일 수 없다.");

            Require(BreakRateWeapon >= 0 && BreakRateWeapon <= 1, nameof(BreakRateWeapon), "0..1이어야 한다.");
            Require(BreakRateArmor >= 0 && BreakRateArmor <= 1, nameof(BreakRateArmor), "0..1이어야 한다.");
            Require(RaidChanceOnFail >= 0 && RaidChanceOnFail <= 1, nameof(RaidChanceOnFail), "0..1이어야 한다.");
            Require(DungeonDeadlineDays >= 1, nameof(DungeonDeadlineDays), "1 이상이어야 한다.");
            Require(IsFinite(DungeonHpPerDanger) && DungeonHpPerDanger > 0, nameof(DungeonHpPerDanger), "0보다 커야 한다.");
            Require(IsFinite(FirstDungeonHpPerDanger) && FirstDungeonHpPerDanger > 0, nameof(FirstDungeonHpPerDanger), "0보다 커야 한다.");
            Require(IsFinite(FailBreakMultiplier) && FailBreakMultiplier >= 0, nameof(FailBreakMultiplier), "음수·NaN일 수 없다.");
            Require(IsFinite(ClearBonusSupplyRate) && ClearBonusSupplyRate >= 0, nameof(ClearBonusSupplyRate), "음수·NaN일 수 없다.");
            Require(IsFinite(ClearBonusManaShare) && ClearBonusManaShare >= 0 && ClearBonusManaShare <= 1, nameof(ClearBonusManaShare), "0..1이어야 한다.");
            Require(IsFinite(DangerStepOnClear) && IsFinite(DangerPerFail) && IsFinite(DangerPerDayLeft), nameof(DangerStepOnClear), "NaN·무한일 수 없다.");
            Require(DefenseCoefPerPop > 0, nameof(DefenseCoefPerPop), "0보다 커야 한다(0 나누기 방지).");
            Require(PotionHeal >= 0, nameof(PotionHeal), "음수일 수 없다.");
            Require(MaxTurns >= 1, nameof(MaxTurns), "1 이상이어야 한다.");
            Require(AtkPerSword >= 0 && DefPerArmor >= 0, nameof(AtkPerSword), "음수일 수 없다.");
            Require(StaminaPerAdventurer > 0, nameof(StaminaPerAdventurer), "0보다 커야 한다.");
            Require(EnvFatigueRate >= 0, nameof(EnvFatigueRate), "음수일 수 없다.");

            Require(GuildWeightFloor >= 0 && GuildWeightFloor <= 1, nameof(GuildWeightFloor), "0..1이어야 한다.");
            Require(IsFinite(GuildStockRatio) && GuildStockRatio >= 0, nameof(GuildStockRatio), "음수·NaN일 수 없다.");
            Require(RationStockDays >= 1, nameof(RationStockDays), "1 이상이어야 한다.");
            Require(IsFinite(PriceCurveK) && PriceCurveK >= 0, nameof(PriceCurveK), "음수·NaN일 수 없다.");
            Require(IsFinite(AdventurerMoneyShare) && AdventurerMoneyShare > 0 && AdventurerMoneyShare < 1, nameof(AdventurerMoneyShare), "0 초과 1 미만이어야 한다.");
            Require(IsFinite(ManaStonePerCapita) && ManaStonePerCapita > 0, nameof(ManaStonePerCapita), "0보다 커야 한다.");
            Require(IsFinite(CombatNoise) && CombatNoise >= 0 && CombatNoise < 1, nameof(CombatNoise), "0 이상 1 미만이어야 한다.");
            Require(IsFinite(RumourFalseRate) && RumourFalseRate >= 0 && RumourFalseRate <= 1, nameof(RumourFalseRate), "0..1이어야 한다.");
            Require(MagicPegValue >= 1, nameof(MagicPegValue), "1 이상이어야 한다.");
            Require(MLife >= 0, nameof(MLife), "음수일 수 없다.");

            Require(InitialPlayerGold >= 0 && InitialMarketCash >= 0 && InitialGuildGold >= 0, nameof(InitialPlayerGold), "초기 골드는 음수일 수 없다.");
            Require(InitialCapWarehouse >= 0 && InitialCapCraft >= 0 && InitialCapCounter >= 0, nameof(InitialCapWarehouse), "초기 용량은 음수일 수 없다.");

            Require(RepairFeeBase >= 0 && MaintBase >= 0 && MaintPerSlot >= 0, nameof(RepairFeeBase), "비용은 음수일 수 없다.");
            Require(RaidLossRate >= 0 && RaidLossRate <= 1, nameof(RaidLossRate), "0..1이어야 한다.");
            Require(DamagedWarehouseRate >= 0 && DamagedWarehouseRate <= 1, nameof(DamagedWarehouseRate), "0..1이어야 한다.");
            Require(InitialConsumptionRate >= 0 && InitialConsumptionRate <= 1, nameof(InitialConsumptionRate), "0..1이어야 한다.");

            Require(RndWarehouseBaseCost >= 1 && RndWarehouseBaseCost <= 50, nameof(RndWarehouseBaseCost), "1..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndWarehouseCostStep >= 0 && RndWarehouseCostStep <= 50, nameof(RndWarehouseCostStep), "0..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndWarehouseCapStep >= 5 && RndWarehouseCapStep <= 100, nameof(RndWarehouseCapStep), "5..100이어야 한다(R&D 기획서 §4.2).");
            Require(RndCounterBaseCost >= 1 && RndCounterBaseCost <= 50, nameof(RndCounterBaseCost), "1..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndCounterCostStep >= 0 && RndCounterCostStep <= 50, nameof(RndCounterCostStep), "0..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndCounterCapStep >= 2 && RndCounterCapStep <= 50, nameof(RndCounterCapStep), "2..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndCraftBaseCost >= 1 && RndCraftBaseCost <= 50, nameof(RndCraftBaseCost), "1..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndCraftCostStep >= 0 && RndCraftCostStep <= 50, nameof(RndCraftCostStep), "0..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndCraftCapStep >= 2 && RndCraftCapStep <= 50, nameof(RndCraftCapStep), "2..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndWeaponBaseCost >= 1 && RndWeaponBaseCost <= 50, nameof(RndWeaponBaseCost), "1..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndWeaponCostStep >= 0 && RndWeaponCostStep <= 50, nameof(RndWeaponCostStep), "0..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndWeaponAtkStep >= 1 && RndWeaponAtkStep <= 50, nameof(RndWeaponAtkStep), "1..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndArmorBaseCost >= 1 && RndArmorBaseCost <= 50, nameof(RndArmorBaseCost), "1..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndArmorCostStep >= 0 && RndArmorCostStep <= 50, nameof(RndArmorCostStep), "0..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndArmorDefStep >= 1 && RndArmorDefStep <= 50, nameof(RndArmorDefStep), "1..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndPotionBaseCost >= 1 && RndPotionBaseCost <= 50, nameof(RndPotionBaseCost), "1..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndPotionCostStep >= 0 && RndPotionCostStep <= 50, nameof(RndPotionCostStep), "0..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndPotionHealStep >= 5 && RndPotionHealStep <= 100, nameof(RndPotionHealStep), "5..100이어야 한다(R&D 기획서 §4.2).");
            Require(IsFinite(RndQualityPriceScale) && RndQualityPriceScale >= 0.0 && RndQualityPriceScale <= 1.0, nameof(RndQualityPriceScale), "0.0..1.0이어야 한다(R&D 기획서 §4.2).");
            Require(RndFuturesUnlockCost >= 1 && RndFuturesUnlockCost <= 100, nameof(RndFuturesUnlockCost), "1..100이어야 한다(R&D 기획서 §4.2).");
            Require(IsFinite(RndFuturesBaseMultiplier) && RndFuturesBaseMultiplier >= 1.5 && RndFuturesBaseMultiplier <= 5.0, nameof(RndFuturesBaseMultiplier), "1.5..5.0이어야 한다(R&D 기획서 §4.2).");
            Require(RndFuturesMultBaseCost >= 1 && RndFuturesMultBaseCost <= 50, nameof(RndFuturesMultBaseCost), "1..50이어야 한다(R&D 기획서 §4.2).");
            Require(RndFuturesMultCostStep >= 0 && RndFuturesMultCostStep <= 50, nameof(RndFuturesMultCostStep), "0..50이어야 한다(R&D 기획서 §4.2).");
            Require(IsFinite(RndFuturesMultStep) && RndFuturesMultStep >= 0.5 && RndFuturesMultStep <= 5.0, nameof(RndFuturesMultStep), "0.5..5.0이어야 한다(R&D 기획서 §4.2).");

            Require(FuturesMinTerm >= 1 && FuturesMinTerm <= 3, nameof(FuturesMinTerm), "1..3이어야 한다(선물 거래 §7.3).");
            Require(FuturesMaxTerm >= 2 && FuturesMaxTerm <= 10, nameof(FuturesMaxTerm), "2..10이어야 한다(선물 거래 §7.3).");
            Require(FuturesMinTerm <= FuturesMaxTerm, nameof(FuturesMinTerm), "최소 만기는 최대 만기 이하여야 한다.");
            Require(IsFinite(FuturesFeeRate) && FuturesFeeRate >= 0.0 && FuturesFeeRate <= 0.1, nameof(FuturesFeeRate), "0.0..0.1이어야 한다(선물 거래 §7.3).");
            Require(IsFinite(FuturesExpectedM) && FuturesExpectedM >= 0.4 && FuturesExpectedM <= 1.5, nameof(FuturesExpectedM), "0.4..1.5여야 한다(선물 거래 §7.3).");
            Require(IsFinite(FuturesLevCapRatio) && FuturesLevCapRatio >= 0.1 && FuturesLevCapRatio <= 1.0, nameof(FuturesLevCapRatio), "0.1..1.0이어야 한다(선물 거래 §7.3).");
            Require(IsFinite(FuturesRevVaultRatio) && FuturesRevVaultRatio >= 0.05 && FuturesRevVaultRatio <= 1.0, nameof(FuturesRevVaultRatio), "0.05..1.0이어야 한다(선물 거래 §7.3).");
        }

        static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        void ValidateRatios()
        {
            if (MaterialRatio == null) throw new ArgumentNullException(nameof(MaterialRatio));
            if (MaterialRatio.Length != ItemIds.Count)
                throw new ArgumentException($"{nameof(MaterialRatio)} 배열은 {ItemIds.Count}칸이어야 하는데 {MaterialRatio.Length}칸이다.", nameof(MaterialRatio));

            foreach (var material in ItemIds.Materials)
            {
                double ratio = MaterialRatio[(int)material];
                Require(IsFinite(ratio) && ratio >= 0, nameof(MaterialRatio), $"[{material}]는 음수·NaN일 수 없다(값 {ratio}).");
            }
        }

        void ValidateBuyWeights()
        {
            if (BuyWeight == null) throw new ArgumentNullException(nameof(BuyWeight));
            if (BuyWeight.Length != ItemIds.Count)
                throw new ArgumentException($"{nameof(BuyWeight)} 배열은 {ItemIds.Count}칸이어야 하는데 {BuyWeight.Length}칸이다.", nameof(BuyWeight));
            foreach (var product in ItemIds.Products)
                Require(IsFinite(BuyWeight[(int)product]) && BuyWeight[(int)product] > 0, nameof(BuyWeight), $"[{product}]는 0보다 커야 한다.");
        }

        void ValidateGuildStock() => ValidateProductStockArray(InitialGuildProductStock, nameof(InitialGuildProductStock));

        // 완제품 칸만 0 이상 값을 가질 수 있는 시작 재고 배열(길드·플레이어 공용).
        static void ValidateProductStockArray(int[] stock, string name)
        {
            if (stock == null) throw new ArgumentNullException(name);
            if (stock.Length != ItemIds.Count)
                throw new ArgumentException($"{name} 배열은 {ItemIds.Count}칸이어야 하는데 {stock.Length}칸이다.", name);
            for (int i = 0; i < stock.Length; i++)
            {
                int quantity = stock[i];
                Require(quantity >= 0, name, $"[{(ItemId)i}]는 음수일 수 없다(값 {quantity}).");
                Require(quantity == 0 || ItemIds.IsProduct((ItemId)i), name, $"[{(ItemId)i}]는 완제품이 아니다.");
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
            (ItemId.ManaStone, 0.60), (ItemId.Foodstuff, 0.15), (ItemId.Herb, 0.20), (ItemId.IronOre, 0.20), (ItemId.Leather, 0.15));
    }
}
