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
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public readonly struct SimulationParameters
    {
        // ── 유지비 · 세율 ───────────────────────────────────────
        // TODO(기획) 창고 유지비 산정 방식 미확정 — 지금은 일 단위 고정 지출로 가정했다.
        public readonly int UpkeepPerDay;
        // TODO(기획) 세율 미확정.
        public readonly int TaxRatePercent;

        // ── 시세 ────────────────────────────────────────────────
        readonly int[] basePrice; // 품목별 기준가. ItemId를 인덱스로 쓴다
        readonly int[] baseStock; // 품목별 기준 물량 (완제품은 0 — TradingPhaseDriver.MakeQuote와 같은 관례)
        // TODO(기획) 시세 변동 폭(스윙 비율) 미확정 — TradingPhaseDriver는 임시로 ±20%를 쓰고 있다.
        public readonly int PriceSwingPercent;

        public int BasePriceOf(ItemId id) => basePrice[(int)id];
        public int BaseStockOf(ItemId id) => baseStock[(int)id];

        // ── 습격 ────────────────────────────────────────────────
        // TODO(기획) 습격 손실 "규모" 산정 방식 미확정(§11). 대상 선정만 확정 4번으로 완전 랜덤이다.
        public readonly int RaidLootCountMin;
        public readonly int RaidLootCountMax;
        // TODO(기획) 창고 용량 파괴량 범위 미확정.
        public readonly int StorageCapacityLossMin;
        public readonly int StorageCapacityLossMax;
        // TODO(기획) 매대 용량 파괴량 범위 미확정.
        public readonly int StallCapacityLossMin;
        public readonly int StallCapacityLossMax;

        // ── 던전 · 모험가 ───────────────────────────────────────
        // TODO(기획) 던전 위험도 상승 곡선의 구체 함수 미확정 — 지금은 계수 하나로 가정한 선형/가속 근사치.
        public readonly int DungeonRiskGrowthRate;
        // TODO(기획) 모험가 집단 모델(인구/전투력/현금의 갱신 규칙, 사망·충원 규칙) 미확정 — 초기값만 잡아 둔다.
        public readonly int AdventurerInitialPopulation;
        public readonly int AdventurerInitialPower;
        public readonly int AdventurerInitialGold;

        public SimulationParameters(
            int upkeepPerDay,
            int taxRatePercent,
            int[] basePrice,
            int[] baseStock,
            int priceSwingPercent,
            int raidLootCountMin,
            int raidLootCountMax,
            int storageCapacityLossMin,
            int storageCapacityLossMax,
            int stallCapacityLossMin,
            int stallCapacityLossMax,
            int dungeonRiskGrowthRate,
            int adventurerInitialPopulation,
            int adventurerInitialPower,
            int adventurerInitialGold)
        {
            if (basePrice == null) throw new ArgumentNullException(nameof(basePrice));
            if (basePrice.Length != ItemIds.Count)
                throw new ArgumentException($"기준가 배열은 {ItemIds.Count}칸이어야 하는데 {basePrice.Length}칸이다.", nameof(basePrice));
            if (baseStock == null) throw new ArgumentNullException(nameof(baseStock));
            if (baseStock.Length != ItemIds.Count)
                throw new ArgumentException($"기준 물량 배열은 {ItemIds.Count}칸이어야 하는데 {baseStock.Length}칸이다.", nameof(baseStock));

            UpkeepPerDay = upkeepPerDay;
            TaxRatePercent = taxRatePercent;
            this.basePrice = basePrice;
            this.baseStock = baseStock;
            PriceSwingPercent = priceSwingPercent;
            RaidLootCountMin = raidLootCountMin;
            RaidLootCountMax = raidLootCountMax;
            StorageCapacityLossMin = storageCapacityLossMin;
            StorageCapacityLossMax = storageCapacityLossMax;
            StallCapacityLossMin = stallCapacityLossMin;
            StallCapacityLossMax = stallCapacityLossMax;
            DungeonRiskGrowthRate = dungeonRiskGrowthRate;
            AdventurerInitialPopulation = adventurerInitialPopulation;
            AdventurerInitialPower = adventurerInitialPower;
            AdventurerInitialGold = adventurerInitialGold;
        }
    }
}
