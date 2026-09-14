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
        // 매일 정산에서 그대로 차감되는 고정 유지비. 식 없음 → EconomySimulation.AdvanceDay ④결산
        [Tooltip("매일 고정으로 나가는 유지비")]
        [SerializeField] int upkeepPerDay = 50;
        // 세금 = 총매출 × 이 값 / 100 → EconomySimulation.AdvanceDay ④결산
        [Tooltip("매출에 매기는 세율(%)")]
        [SerializeField] int taxRatePercent = 10;

        [Header("시세 — 품목 순서는 ItemId와 같다 (IronOre·Leather·Herb·IronSword·LeatherArmor·Potion)")]
        // 모든 시세 계산의 기준값 b. 최종가 = b + b × 압력 / 100 → MarketModel.ComputePrice
        [Tooltip("품목별 기준 가격")]
        [SerializeField] int[] basePrice = { 45, 32, 15, 1200, 800, 50 };
        // 재료 공급 압력의 기준 재고. 압력 = (baseStock − 당일유입) × marketSupplySensitivityPercent / baseStock → MarketModel.ComputePrice
        [Tooltip("품목별 기준 재고량")]
        [SerializeField] int[] baseStock = { 80, 40, 12, 0, 0, 0 };
        // 최종가를 b×(100−이 값)/100 ~ b×(100+이 값)/100 으로 클램프한다. 가격 발산을 막는 유일한 장치 → MarketModel.ComputePrice
        [Tooltip("가격이 기준가에서 얼마나 벗어날 수 있는지(%)")]
        [SerializeField] int priceSwingPercent = 20;

        [Header("습격 (TODO(기획) 손실 규모 산정 방식 미확정)")]
        // 습격 시 약탈 수량을 이 범위에서 난수로 뽑는다(max 포함) → EconomySimulation.AdvanceDay ⑤밤
        [Tooltip("습격 시 약탈당하는 수량의 최솟값")]
        [SerializeField] int raidLootCountMin = 1;
        // 습격 시 약탈 수량을 이 범위에서 난수로 뽑는다(max 포함) → EconomySimulation.AdvanceDay ⑤밤
        [Tooltip("습격 시 약탈당하는 수량의 최댓값")]
        [SerializeField] int raidLootCountMax = 10;
        // 습격 시 창고 용량 손실을 이 범위에서 난수로 뽑는다(max 포함) → EconomySimulation.AdvanceDay ⑤밤
        [Tooltip("습격 시 창고 용량이 줄어드는 최솟값")]
        [SerializeField] int storageCapacityLossMin = 0;
        // 습격 시 창고 용량 손실을 이 범위에서 난수로 뽑는다(max 포함) → EconomySimulation.AdvanceDay ⑤밤
        [Tooltip("습격 시 창고 용량이 줄어드는 최댓값")]
        [SerializeField] int storageCapacityLossMax = 20;
        // 습격 시 매대 용량 손실을 이 범위에서 난수로 뽑는다(max 포함) → EconomySimulation.AdvanceDay ⑤밤
        [Tooltip("습격 시 매대 용량이 줄어드는 최솟값")]
        [SerializeField] int stallCapacityLossMin = 0;
        // 습격 시 매대 용량 손실을 이 범위에서 난수로 뽑는다(max 포함) → EconomySimulation.AdvanceDay ⑤밤
        [Tooltip("습격 시 매대 용량이 줄어드는 최댓값")]
        [SerializeField] int stallCapacityLossMax = 5;

        [Header("던전 · 모험가 (TODO(기획) 모델 미확정)")]
        // 위험도 증가식의 정액 항. 다음위험도 = 현재 + 이 값 + 현재 × dungeonRiskGrowthPercent / 100 → DungeonState.AdvanceNight
        [Tooltip("매일 위험도에 더해지는 고정값")]
        [SerializeField] int dungeonRiskGrowthRate = 1;
        // 파티 초기 인원. 제품 수요 스케일의 분모로도 쓰인다: 수요 = marketProductDemandReference × 현재인원 / 이 값 → AdventurerParty 생성자, EconomySimulation
        [Tooltip("파티의 시작 인원 수")]
        [SerializeField] int adventurerInitialPopulation = 10;
        // 1인당 기본 전력(PowerPerCapita)의 초기값. 파티전력 = 인원 × 이 값 + Σ(공급장비 수량 × equipmentPower)
        // → AdventurerParty.BasePower, CombatResolver.Resolve
        [Tooltip("모험가 1인당 기본 전력. 파티 기본 전력은 여기에 인원을 곱한 값이다")]
        [SerializeField] int adventurerInitialPower = 100;
        // 파티 초기 보유 금액. 식 없음 → AdventurerParty 생성자
        [Tooltip("파티가 처음에 갖고 시작하는 골드")]
        [SerializeField] int adventurerInitialGold = 500;

        [Header("던전 (TODO(기획) 위험도·매장량 공식 미확정)")]
        // 위험도 시작값 → DungeonState 생성자
        [Tooltip("던전의 시작 위험도")]
        [SerializeField] int dungeonInitialRisk = 100;
        // 위험도 증가식의 복리 항(%). 이 값 때문에 위험도가 지수적으로 오른다 → DungeonState.AdvanceNight
        [Tooltip("위험도가 매일 복리로 오르는 비율(%)")]
        [SerializeField] int dungeonRiskGrowthPercent = 2;
        // 위험도 상한. 증가 후 이 값에서 잘린다 → DungeonState.AdvanceNight
        [Tooltip("위험도가 오를 수 있는 최댓값")]
        [SerializeField] int dungeonRiskCap = 1000000;
        // 매장량 시작값이자 회복 상한 → DungeonState
        [Tooltip("던전 매장량의 시작값이자 회복 상한")]
        [SerializeField] int dungeonInitialResources = 5000;
        // 매일 회복하는 매장량. 단 dungeonInitialResources를 넘지 않는다 → DungeonState.AdvanceNight
        [Tooltip("매일 자연 회복되는 매장량")]
        [SerializeField] int dungeonResourceRegenPerDay = 200;

        [Header("모험가 (TODO(기획) 충원·상한 규칙 미확정)")]
        // 하루 충원 인원. 실제 충원 = min(이 값, adventurerPopulationCap − 현재인원) → AdventurerParty.Replenish
        [Tooltip("매일 새로 충원되는 인원 수")]
        [SerializeField] int adventurerReplenishPerDay = 1;
        // 파티 인원 상한 → AdventurerParty.Replenish
        [Tooltip("파티가 가질 수 있는 최대 인원")]
        [SerializeField] int adventurerPopulationCap = 30;

        [Header("전투 (TODO(기획) 판정 계수 미확정)")]
        // 품목별 전력 기여. 파티전력 = 인원 × adventurerInitialPower + Σ(공급수량 × 이 값) → CombatResolver.Resolve
        [Tooltip("품목별로 파티 전력에 더해주는 값")]
        [SerializeField] int[] equipmentPower = { 0, 0, 0, 30, 20, 5 };
        // 성공률 = 이 값 + (파티전력 − 위험도) × 100 / 위험도 → CombatResolver.Resolve
        [Tooltip("전투 성공률 계산의 기준값")]
        [SerializeField] int combatBaseSuccessPercent = 50;
        // 위 성공률을 이 범위로 클램프한다 → CombatResolver.Resolve
        [Tooltip("전투 성공률의 최솟값")]
        [SerializeField] int combatMinSuccessPercent = 5;
        // 위 성공률을 이 범위로 클램프한다 → CombatResolver.Resolve
        [Tooltip("전투 성공률의 최댓값")]
        [SerializeField] int combatMaxSuccessPercent = 95;
        // 사망자 = 인원 × (100 − 성공률) × 이 값 / 10000. 성공이면 전자, 실패면 후자를 쓴다 → CombatResolver.Resolve
        [Tooltip("전투 성공 시 사망률에 곱하는 계수")]
        [SerializeField] int casualtyPercentOnSuccess = 20;
        // 사망자 = 인원 × (100 − 성공률) × 이 값 / 10000. 성공이면 전자, 실패면 후자를 쓴다 → CombatResolver.Resolve
        [Tooltip("전투 실패 시 사망률에 곱하는 계수")]
        [SerializeField] int casualtyPercentOnFailure = 60;
        // 채취 시도량 = 생존자 × 이 값 × (성공 100 / 실패 failureYieldPercent) / 100 → CombatResolver.Resolve
        [Tooltip("생존자 1인당 채취하는 자원량")]
        [SerializeField] int resourceYieldPerCapita = 6;
        // 채취량을 재료별로 나누는 비율(%). 재료 칸 합은 100이어야 하고, 정수 나눗셈 나머지는 첫 재료에 몰아준다 → CombatResolver.Resolve
        [Tooltip("채취량을 재료별로 나누는 비율")]
        [SerializeField] int[] resourceYieldWeight = { 50, 30, 20, 0, 0, 0 };
        // 전투 실패 시 채취량에 곱하는 비율(%) → CombatResolver.Resolve
        [Tooltip("전투 실패 시 채취량에 곱하는 비율(%)")]
        [SerializeField] int failureYieldPercent = 30;

        [Header("시세 (TODO(기획) 민감도 계수 미확정)")]
        // 재료 공급 압력의 강도(%). 압력 = (baseStock − 당일유입) × 이 값 / baseStock → MarketModel.ComputePrice
        [Tooltip("재료 공급량이 가격에 미치는 민감도(%)")]
        [SerializeField] int marketSupplySensitivityPercent = 80;
        // 제품 수요 압력의 강도(%). 압력 = (어제판매량 − marketProductDemandReference) × 이 값 / marketProductDemandReference → MarketModel.ComputePrice
        [Tooltip("제품 수요량이 가격에 미치는 민감도(%)")]
        [SerializeField] int marketDemandSensitivityPercent = 60;
        // 사망자 1명당 제품 가격 압력(%). 압력에 사망자 × 이 값이 더해진다 → MarketModel.ComputePrice
        [Tooltip("사망자 1명당 제품 가격에 더해지는 압력(%)")]
        [SerializeField] int marketDeathPressurePercent = 5;
        // 제품 수요의 기준 판매량. 수요 압력의 기준이자, 수요 = 이 값 × 현재인원 / adventurerInitialPopulation 의 계수 → MarketModel.ComputePrice, EconomySimulation
        [Tooltip("제품 수요를 계산하는 기준 판매량")]
        [SerializeField] int marketProductDemandReference = 5;

        [Header("이벤트 (TODO(기획) 전부 관측용 자리표)")]
        // 매일 이 값보다 작은 값을 rng.Next(10000)로 뽑으면 발동한다(1/10000 단위) → EventScheduler.Advance
        // 2000(=20%/day)은 밸런싱된 값이 아니라 "발동이 되는지 눈으로 확인"하려고 일부러 높게 잡은 값이다.
        [Tooltip("하루 이벤트 발동 확률(1/10000 단위). 2000 = 20%")]
        [SerializeField] int eventDailyChancePerMyriad = 2000;
        // 동시에 활성화될 수 있는 이벤트 수의 상한 → EventScheduler.Advance
        [Tooltip("동시 활성 이벤트 상한")]
        [SerializeField] int maxConcurrentEvents = 2;
        // 공급 배율 = clamp(100 + Σintensity, 이 값, eventSupplyCeilingPercent) → EventScheduler.SupplyMultiplierPercent
        [Tooltip("공급 배율 클램프 하한(%)")]
        [SerializeField] int eventSupplyFloorPercent = 20;
        // 공급 배율 = clamp(100 + Σintensity, eventSupplyFloorPercent, 이 값) → EventScheduler.SupplyMultiplierPercent
        [Tooltip("공급 배율 클램프 상한(%)")]
        [SerializeField] int eventSupplyCeilingPercent = 200;
        // 수요 배율 = clamp(100 + Σintensity, 이 값, eventDemandCeilingPercent) → EventScheduler.DemandMultiplierPercent
        [Tooltip("수요 배율 클램프 하한(%)")]
        [SerializeField] int eventDemandFloorPercent = 20;
        // 수요 배율 = clamp(100 + Σintensity, eventDemandFloorPercent, 이 값) → EventScheduler.DemandMultiplierPercent
        [Tooltip("수요 배율 클램프 상한(%)")]
        [SerializeField] int eventDemandCeilingPercent = 200;
        // 유효위험도 = riskLevel + min(riskLevel × Σintensity / 100, 이 값) → EventScheduler.EffectiveRisk
        [Tooltip("위험도 일시 보정의 절대 상한")]
        [SerializeField] int eventRiskBonusCap = 5000;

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

        public int EventDailyChancePerMyriad => eventDailyChancePerMyriad;
        public int MaxConcurrentEvents => maxConcurrentEvents;
        public int EventSupplyFloorPercent => eventSupplyFloorPercent;
        public int EventSupplyCeilingPercent => eventSupplyCeilingPercent;
        public int EventDemandFloorPercent => eventDemandFloorPercent;
        public int EventDemandCeilingPercent => eventDemandCeilingPercent;
        public int EventRiskBonusCap => eventRiskBonusCap;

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

            if (eventDailyChancePerMyriad < 0) Debug.LogWarning("[BalanceTable] eventDailyChancePerMyriad는 음수일 수 없다.", this);
            if (maxConcurrentEvents < 0) Debug.LogWarning("[BalanceTable] maxConcurrentEvents는 음수일 수 없다.", this);
            CheckRange(eventSupplyFloorPercent, eventSupplyCeilingPercent, nameof(eventSupplyFloorPercent), nameof(eventSupplyCeilingPercent));
            CheckRange(eventDemandFloorPercent, eventDemandCeilingPercent, nameof(eventDemandFloorPercent), nameof(eventDemandCeilingPercent));
            if (eventRiskBonusCap < 0) Debug.LogWarning("[BalanceTable] eventRiskBonusCap은 음수일 수 없다.", this);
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
