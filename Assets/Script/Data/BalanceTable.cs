using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>
    /// 경제 시뮬레이션 밸런스 상수 테이블. `BalanceTableConverter`(App)가 `SimulationParameters`
    /// (Domain)로 변환해 주입한다 — `RecipeTable`과 같은 역할 분담이다.
    ///
    /// Data 계층 — Presentation이 직접 참조해도 되지만, Domain에는 이 SO 자체를 넘기지 않는다.
    ///
    /// ⚠️ 값 대부분이 기획 미확정이다(프로젝트_개요 §11). 기본값은 TradingPhaseDriver의 현재
    /// 하드코딩 값(§5.3 덱 샘플 수치)을 옮긴 것이거나, 합리적으로 추측한 임시값이다.
    /// </summary>
    [CreateAssetMenu(fileName = "BalanceTable", menuName = "InfiniteSupplyDungeon/Balance Table")]
    public class BalanceTable : ScriptableObject
    {
        [Header("유지비 · 세율 (TODO(기획) 미확정)")]
        [SerializeField] int upkeepPerDay = 50;
        [SerializeField] int taxRatePercent = 10;

        [Header("시세 — 품목 순서는 ItemId와 같다 (IronOre·Leather·Herb·IronSword·LeatherArmor·Potion)")]
        [SerializeField] int[] basePrice = { 45, 32, 15, 1200, 800, 50 };
        [SerializeField] int[] baseStock = { 80, 40, 12, 0, 0, 0 };
        [SerializeField] int priceSwingPercent = 20;

        [Header("습격 (TODO(기획) 손실 규모 산정 방식 미확정)")]
        [SerializeField] int raidLootCountMin = 1;
        [SerializeField] int raidLootCountMax = 10;
        [SerializeField] int storageCapacityLossMin = 0;
        [SerializeField] int storageCapacityLossMax = 20;
        [SerializeField] int stallCapacityLossMin = 0;
        [SerializeField] int stallCapacityLossMax = 5;

        [Header("던전 · 모험가 (TODO(기획) 모델 미확정)")]
        [SerializeField] int dungeonRiskGrowthRate = 1;
        [SerializeField] int adventurerInitialPopulation = 10;
        [SerializeField] int adventurerInitialPower = 100;
        [SerializeField] int adventurerInitialGold = 500;

        [Header("던전 (TODO(기획) 위험도·매장량 공식 미확정)")]
        [SerializeField] int dungeonInitialRisk = 100;
        [SerializeField] int dungeonRiskGrowthPercent = 2;
        [SerializeField] int dungeonRiskCap = 1000000;
        [SerializeField] int dungeonInitialResources = 5000;
        [SerializeField] int dungeonResourceRegenPerDay = 200;

        [Header("모험가 (TODO(기획) 충원·상한 규칙 미확정)")]
        [SerializeField] int adventurerReplenishPerDay = 1;
        [SerializeField] int adventurerPopulationCap = 30;

        [Header("전투 (TODO(기획) 판정 계수 미확정)")]
        [SerializeField] int[] equipmentPower = { 0, 0, 0, 30, 20, 5 };
        [SerializeField] int combatBaseSuccessPercent = 50;
        [SerializeField] int combatMinSuccessPercent = 5;
        [SerializeField] int combatMaxSuccessPercent = 95;
        [SerializeField] int casualtyPercentOnSuccess = 20;
        [SerializeField] int casualtyPercentOnFailure = 60;
        [SerializeField] int resourceYieldPerCapita = 6;
        [SerializeField] int[] resourceYieldWeight = { 50, 30, 20, 0, 0, 0 };
        [SerializeField] int failureYieldPercent = 30;

        [Header("시세 (TODO(기획) 민감도 계수 미확정)")]
        [SerializeField] int marketSupplySensitivityPercent = 80;
        [SerializeField] int marketDemandSensitivityPercent = 60;
        [SerializeField] int marketDeathPressurePercent = 5;
        [SerializeField] int marketProductDemandReference = 5;

        public int UpkeepPerDay => upkeepPerDay;
        public int TaxRatePercent => taxRatePercent;
        public int[] BasePrice => basePrice;
        public int[] BaseStock => baseStock;
        public int PriceSwingPercent => priceSwingPercent;
        public int RaidLootCountMin => raidLootCountMin;
        public int RaidLootCountMax => raidLootCountMax;
        public int StorageCapacityLossMin => storageCapacityLossMin;
        public int StorageCapacityLossMax => storageCapacityLossMax;
        public int StallCapacityLossMin => stallCapacityLossMin;
        public int StallCapacityLossMax => stallCapacityLossMax;
        public int DungeonRiskGrowthRate => dungeonRiskGrowthRate;
        public int AdventurerInitialPopulation => adventurerInitialPopulation;
        public int AdventurerInitialPower => adventurerInitialPower;
        public int AdventurerInitialGold => adventurerInitialGold;

        public int DungeonInitialRisk => dungeonInitialRisk;
        public int DungeonRiskGrowthPercent => dungeonRiskGrowthPercent;
        public int DungeonRiskCap => dungeonRiskCap;
        public int DungeonInitialResources => dungeonInitialResources;
        public int DungeonResourceRegenPerDay => dungeonResourceRegenPerDay;

        public int AdventurerReplenishPerDay => adventurerReplenishPerDay;
        public int AdventurerPopulationCap => adventurerPopulationCap;

        public int[] EquipmentPower => equipmentPower;
        public int CombatBaseSuccessPercent => combatBaseSuccessPercent;
        public int CombatMinSuccessPercent => combatMinSuccessPercent;
        public int CombatMaxSuccessPercent => combatMaxSuccessPercent;
        public int CasualtyPercentOnSuccess => casualtyPercentOnSuccess;
        public int CasualtyPercentOnFailure => casualtyPercentOnFailure;
        public int ResourceYieldPerCapita => resourceYieldPerCapita;
        public int[] ResourceYieldWeight => resourceYieldWeight;
        public int FailureYieldPercent => failureYieldPercent;

        public int MarketSupplySensitivityPercent => marketSupplySensitivityPercent;
        public int MarketDemandSensitivityPercent => marketDemandSensitivityPercent;
        public int MarketDeathPressurePercent => marketDeathPressurePercent;
        public int MarketProductDemandReference => marketProductDemandReference;

#if UNITY_EDITOR
        void OnValidate()
        {
            if (upkeepPerDay < 0) Debug.LogWarning("[BalanceTable] upkeepPerDay는 음수일 수 없다.", this);
            if (taxRatePercent < 0) Debug.LogWarning("[BalanceTable] taxRatePercent는 음수일 수 없다.", this);

            CheckItemArray(basePrice, nameof(basePrice));
            CheckItemArray(baseStock, nameof(baseStock));
            if (priceSwingPercent < 0) Debug.LogWarning("[BalanceTable] priceSwingPercent는 음수일 수 없다.", this);

            CheckRange(raidLootCountMin, raidLootCountMax, nameof(raidLootCountMin), nameof(raidLootCountMax));
            CheckRange(storageCapacityLossMin, storageCapacityLossMax, nameof(storageCapacityLossMin), nameof(storageCapacityLossMax));
            CheckRange(stallCapacityLossMin, stallCapacityLossMax, nameof(stallCapacityLossMin), nameof(stallCapacityLossMax));

            if (dungeonRiskGrowthRate < 0) Debug.LogWarning("[BalanceTable] dungeonRiskGrowthRate는 음수일 수 없다.", this);
            if (adventurerInitialPopulation < 0) Debug.LogWarning("[BalanceTable] adventurerInitialPopulation은 음수일 수 없다.", this);
            if (adventurerInitialPower < 0) Debug.LogWarning("[BalanceTable] adventurerInitialPower는 음수일 수 없다.", this);
            if (adventurerInitialGold < 0) Debug.LogWarning("[BalanceTable] adventurerInitialGold는 음수일 수 없다.", this);

            if (dungeonInitialRisk < 0) Debug.LogWarning("[BalanceTable] dungeonInitialRisk는 음수일 수 없다.", this);
            if (dungeonRiskGrowthPercent < 0) Debug.LogWarning("[BalanceTable] dungeonRiskGrowthPercent는 음수일 수 없다.", this);
            if (dungeonRiskCap < 0) Debug.LogWarning("[BalanceTable] dungeonRiskCap은 음수일 수 없다.", this);
            if (dungeonInitialResources < 0) Debug.LogWarning("[BalanceTable] dungeonInitialResources는 음수일 수 없다.", this);
            if (dungeonResourceRegenPerDay < 0) Debug.LogWarning("[BalanceTable] dungeonResourceRegenPerDay는 음수일 수 없다.", this);

            if (adventurerReplenishPerDay < 0) Debug.LogWarning("[BalanceTable] adventurerReplenishPerDay는 음수일 수 없다.", this);
            if (adventurerPopulationCap < 0) Debug.LogWarning("[BalanceTable] adventurerPopulationCap은 음수일 수 없다.", this);

            CheckItemArray(equipmentPower, nameof(equipmentPower));
            if (combatBaseSuccessPercent < 0) Debug.LogWarning("[BalanceTable] combatBaseSuccessPercent는 음수일 수 없다.", this);
            CheckRange(combatMinSuccessPercent, combatMaxSuccessPercent, nameof(combatMinSuccessPercent), nameof(combatMaxSuccessPercent));
            if (casualtyPercentOnSuccess < 0) Debug.LogWarning("[BalanceTable] casualtyPercentOnSuccess는 음수일 수 없다.", this);
            if (casualtyPercentOnFailure < 0) Debug.LogWarning("[BalanceTable] casualtyPercentOnFailure는 음수일 수 없다.", this);
            if (resourceYieldPerCapita < 0) Debug.LogWarning("[BalanceTable] resourceYieldPerCapita는 음수일 수 없다.", this);
            CheckItemArray(resourceYieldWeight, nameof(resourceYieldWeight));
            CheckMaterialWeightSum(resourceYieldWeight, nameof(resourceYieldWeight));
            if (failureYieldPercent < 0) Debug.LogWarning("[BalanceTable] failureYieldPercent는 음수일 수 없다.", this);

            if (marketSupplySensitivityPercent < 0) Debug.LogWarning("[BalanceTable] marketSupplySensitivityPercent는 음수일 수 없다.", this);
            if (marketDemandSensitivityPercent < 0) Debug.LogWarning("[BalanceTable] marketDemandSensitivityPercent는 음수일 수 없다.", this);
            if (marketDeathPressurePercent < 0) Debug.LogWarning("[BalanceTable] marketDeathPressurePercent는 음수일 수 없다.", this);
            if (marketProductDemandReference < 0) Debug.LogWarning("[BalanceTable] marketProductDemandReference는 음수일 수 없다.", this);
        }

        // resourceYieldWeight의 재료 칸 합이 100이 아니면 채취량 배분이 어긋난다(CombatResolver §11).
        void CheckMaterialWeightSum(int[] values, string fieldName)
        {
            if (values == null || values.Length != ItemIds.Count) return;

            int sum = 0;
            foreach (var material in ItemIds.Materials)
                sum += values[(int)material];

            if (sum != 100)
                Debug.LogWarning($"[BalanceTable] {fieldName}의 재료 칸 합은 100이어야 하는데 {sum}이다.", this);
        }

        void CheckItemArray(int[] values, string fieldName)
        {
            if (values == null || values.Length != ItemIds.Count)
            {
                Debug.LogWarning($"[BalanceTable] {fieldName}은(는) {ItemIds.Count}칸이어야 한다.", this);
                return;
            }

            foreach (var v in values)
            {
                if (v < 0)
                {
                    Debug.LogWarning($"[BalanceTable] {fieldName}에 음수 값이 있다.", this);
                    break;
                }
            }
        }

        void CheckRange(int min, int max, string minName, string maxName)
        {
            if (min < 0) Debug.LogWarning($"[BalanceTable] {minName}은(는) 음수일 수 없다.", this);
            if (max < 0) Debug.LogWarning($"[BalanceTable] {maxName}은(는) 음수일 수 없다.", this);
            if (min > max) Debug.LogWarning($"[BalanceTable] {minName}이(가) {maxName}보다 크다.", this);
        }
#endif
    }
}
