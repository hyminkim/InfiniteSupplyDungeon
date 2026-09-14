using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// Domain이 받는 순수 밸런스 상수 묶음. `BalanceTable`(Data, ScriptableObject)을
    /// `BalanceTableConverter`(App)가 이 struct로 변환해 주입한다 — `CraftingRecipe[]`를
    /// `ShopState`에 주입하는 것과 같은 경로다.
    ///
    /// ⚠️ 대부분의 값이 기획 미확정이다(프로젝트_개요 §11). grep 한 번으로 전부 찾을 수 있도록
    /// 미확정 필드에는 전부 <c>TODO(기획)</c> 표식을 달아 둔다. Stage 1~3이 실제로 쓰는 값으로만
    /// 한정했다 — 아직 쓰이지 않는 밸런스 항목(연구 R&D, 신용 거래 등)은 넣지 않는다.
    ///
    /// ⚠️ 위치 인자 생성자를 없애고 전부 `init` 프로퍼티로 바꿨다. 필드가 30개를 넘는데
    /// 전부 `int`라, 위치 인자 생성자는 두 필드의 순서가 뒤바뀌어도 컴파일 에러가 나지 않는다
    /// (예: RaidLootCountMax와 StorageCapacityLossMin이 바뀌어도 둘 다 int라 조용히 통과한다).
    /// `DayResult`를 `init` 프로퍼티로 만든 것과 같은 판단이다 — 이름으로 짝을 맞추는 객체
    /// 초기화 구문이 위치로 맞추는 생성자 호출보다 안전하다.
    ///
    /// 생성자가 사라졌으므로 검증(배열 null·길이 체크)은 호출자 책임이다 — <see cref="Validate"/>를
    /// `BalanceTableConverter`가 변환 직후 부른다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public readonly struct SimulationParameters
    {
        // ── 유지비 · 세율 ───────────────────────────────────────
        // TODO(기획) 창고 유지비 산정 방식 미확정 — 지금은 일 단위 고정 지출로 가정했다.
        public int UpkeepPerDay { get; init; }
        // TODO(기획) 세율 미확정.
        public int TaxRatePercent { get; init; }

        // ── 시세 ────────────────────────────────────────────────
        /// <summary>품목별 기준가. ItemId를 인덱스로 쓴다.</summary>
        public int[] BasePrice { get; init; }
        /// <summary>품목별 기준 물량 (완제품은 0 — TradingPhaseDriver.MakeQuote와 같은 관례).</summary>
        public int[] BaseStock { get; init; }
        // TODO(기획) 시세 변동 폭(스윙 비율) 미확정 — TradingPhaseDriver는 임시로 ±20%를 쓰고 있다.
        public int PriceSwingPercent { get; init; }

        public int BasePriceOf(ItemId id) => BasePrice[(int)id];
        public int BaseStockOf(ItemId id) => BaseStock[(int)id];

        // ── 습격 ────────────────────────────────────────────────
        // TODO(기획) 습격 손실 "규모" 산정 방식 미확정(§11). 대상 선정만 확정 4번으로 완전 랜덤이다.
        public int RaidLootCountMin { get; init; }
        public int RaidLootCountMax { get; init; }
        // TODO(기획) 창고 용량 파괴량 범위 미확정.
        public int StorageCapacityLossMin { get; init; }
        public int StorageCapacityLossMax { get; init; }
        // TODO(기획) 매대 용량 파괴량 범위 미확정.
        public int StallCapacityLossMin { get; init; }
        public int StallCapacityLossMax { get; init; }

        // ── 던전 · 모험가 (기존) ────────────────────────────────
        // TODO(기획) 던전 위험도 상승 곡선의 구체 함수 미확정 — 지금은 계수 하나로 가정한 선형/가속 근사치.
        public int DungeonRiskGrowthRate { get; init; }
        // TODO(기획) 모험가 집단 모델(인구/전투력/현금의 갱신 규칙, 사망·충원 규칙) 미확정 — 초기값만 잡아 둔다.
        public int AdventurerInitialPopulation { get; init; }
        public int AdventurerInitialPower { get; init; }
        public int AdventurerInitialGold { get; init; }

        // ── 던전 (신규) ─────────────────────────────────────────
        // TODO(기획) 던전 위험도 초기값.
        public int DungeonInitialRisk { get; init; }
        // TODO(기획) 매일 현재 위험도의 몇 %가 추가로 붙는지(가속분).
        public int DungeonRiskGrowthPercent { get; init; }
        // TODO(기획) 위험도 상한. **없으면 가속 상승이 1000일 만에 int를 오버플로한다.**
        // 기획 공식이 오면 상한 자체가 사라질 수도 있다.
        public int DungeonRiskCap { get; init; }
        // TODO(기획) 던전 자원 매장량 초기값. **회복 상한으로도 쓰인다.**
        public int DungeonInitialResources { get; init; }
        // TODO(기획) 하루에 회복되는 자원량.
        public int DungeonResourceRegenPerDay { get; init; }

        // ── 모험가 (신규) ───────────────────────────────────────
        // TODO(기획) 하루 충원 인원.
        public int AdventurerReplenishPerDay { get; init; }
        // TODO(기획) 인구 상한.
        public int AdventurerPopulationCap { get; init; }

        // ── 전투 ────────────────────────────────────────────────
        /// <summary>완제품 1개가 더해 주는 전투력. ItemId를 인덱스로 쓰며 재료 칸은 0.</summary>
        // TODO(기획) 장비별 전투력 수치 미확정.
        public int[] EquipmentPower { get; init; }
        // TODO(기획) 전투력과 위험도가 같을 때의 기본 성공률.
        public int CombatBaseSuccessPercent { get; init; }
        // TODO(기획) 성공률 하한. 확정 패배를 막는다.
        public int CombatMinSuccessPercent { get; init; }
        // TODO(기획) 성공률 상한. 확정 승리를 막는다.
        public int CombatMaxSuccessPercent { get; init; }
        // TODO(기획) 성공 시 사상률 계수.
        public int CasualtyPercentOnSuccess { get; init; }
        // TODO(기획) 실패 시 사상률 계수.
        public int CasualtyPercentOnFailure { get; init; }
        // TODO(기획) 생존자 1인당 채취량.
        public int ResourceYieldPerCapita { get; init; }
        /// <summary>채취량을 재료별로 나누는 비중(%). 완제품 칸은 0, 재료 칸 합이 100.</summary>
        // TODO(기획) 재료별 채취 비중 미확정.
        public int[] ResourceYieldWeight { get; init; }
        // TODO(기획) 실패했을 때 채취량이 성공 대비 몇 %인지.
        public int FailureYieldPercent { get; init; }

        public int EquipmentPowerOf(ItemId id) => EquipmentPower[(int)id];
        public int ResourceYieldWeightOf(ItemId id) => ResourceYieldWeight[(int)id];

        // ── 시세 (신규) ─────────────────────────────────────────
        // TODO(기획) 시장 물량 편차가 재료가에 반영되는 강도.
        public int MarketSupplySensitivityPercent { get; init; }
        // TODO(기획) 전날 판매량 편차가 완제품가에 반영되는 강도.
        public int MarketDemandSensitivityPercent { get; init; }
        // TODO(기획) 사망자 1명당 완제품가가 오르는 %.
        public int MarketDeathPressurePercent { get; init; }
        // TODO(기획) 완제품 1종의 하루 기준 판매량(수요 편차의 기준선).
        public int MarketProductDemandReference { get; init; }

        // ── 이벤트 ──────────────────────────────────────────────
        // TODO(기획) 하루 이벤트 발동 확률(1/10000 단위) 미확정 — 지금 값은 관측용으로 높게 잡았다.
        public int EventDailyChancePerMyriad { get; init; }
        // TODO(기획) 동시 활성 이벤트 상한 미확정.
        public int MaxConcurrentEvents { get; init; }
        // TODO(기획) 공급 배율 클램프 하한(%) 미확정.
        public int EventSupplyFloorPercent { get; init; }
        // TODO(기획) 공급 배율 클램프 상한(%) 미확정.
        public int EventSupplyCeilingPercent { get; init; }
        // TODO(기획) 수요 배율 클램프 하한(%) 미확정.
        public int EventDemandFloorPercent { get; init; }
        // TODO(기획) 수요 배율 클램프 상한(%) 미확정.
        public int EventDemandCeilingPercent { get; init; }
        // TODO(기획) 위험도 일시 보정의 절대 상한 미확정.
        public int EventRiskBonusCap { get; init; }

        /// <summary>
        /// 생성자가 하던 검증을 여기로 옮겼다 — `init` 프로퍼티는 생성자를 통하지 않고도
        /// 값을 채울 수 있어서, 배열 null·길이 체크를 생성자 안에 둘 수 없다.
        /// 생성자가 사라졌으므로 검증은 호출자 책임이다 — `BalanceTableConverter`가 변환 직후 부른다.
        /// </summary>
        public void Validate()
        {
            ValidateItemArray(BasePrice, nameof(BasePrice));
            ValidateItemArray(BaseStock, nameof(BaseStock));
            ValidateItemArray(EquipmentPower, nameof(EquipmentPower));
            ValidateItemArray(ResourceYieldWeight, nameof(ResourceYieldWeight));
        }

        static void ValidateItemArray(int[] values, string name)
        {
            if (values == null) throw new ArgumentNullException(name);
            if (values.Length != ItemIds.Count)
                throw new ArgumentException($"{name} 배열은 {ItemIds.Count}칸이어야 하는데 {values.Length}칸이다.", name);
        }
    }
}
