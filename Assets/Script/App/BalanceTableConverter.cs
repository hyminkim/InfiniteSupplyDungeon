using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// BalanceTable(Data, SO)을 Domain이 받는 순수 struct로 바꾼다.
    ///
    /// App 계층 — Data와 Domain을 둘 다 참조할 수 있는 유일한 지점(스크립트 구조 §④ 규칙).
    /// </summary>
    public static class BalanceTableConverter
    {
        public static SimulationParameters ToSimulationParameters(this BalanceTable table)
        {
            var parameters = new SimulationParameters
            {
                UpkeepPerDay = table.UpkeepPerDay,
                TaxRatePercent = table.TaxRatePercent,
                BasePrice = table.BasePrice,
                BaseStock = table.BaseStock,
                PriceSwingPercent = table.PriceSwingPercent,
                RaidLootCountMin = table.RaidLootCountMin,
                RaidLootCountMax = table.RaidLootCountMax,
                StorageCapacityLossMin = table.StorageCapacityLossMin,
                StorageCapacityLossMax = table.StorageCapacityLossMax,
                StallCapacityLossMin = table.StallCapacityLossMin,
                StallCapacityLossMax = table.StallCapacityLossMax,
                DungeonRiskGrowthRate = table.DungeonRiskGrowthRate,
                AdventurerInitialPopulation = table.AdventurerInitialPopulation,
                AdventurerInitialPower = table.AdventurerInitialPower,
                AdventurerInitialGold = table.AdventurerInitialGold,
                DungeonInitialRisk = table.DungeonInitialRisk,
                DungeonRiskGrowthPercent = table.DungeonRiskGrowthPercent,
                DungeonRiskCap = table.DungeonRiskCap,
                DungeonInitialResources = table.DungeonInitialResources,
                DungeonResourceRegenPerDay = table.DungeonResourceRegenPerDay,
                AdventurerReplenishPerDay = table.AdventurerReplenishPerDay,
                AdventurerPopulationCap = table.AdventurerPopulationCap,
                EquipmentPower = table.EquipmentPower,
                CombatBaseSuccessPercent = table.CombatBaseSuccessPercent,
                CombatMinSuccessPercent = table.CombatMinSuccessPercent,
                CombatMaxSuccessPercent = table.CombatMaxSuccessPercent,
                CasualtyPercentOnSuccess = table.CasualtyPercentOnSuccess,
                CasualtyPercentOnFailure = table.CasualtyPercentOnFailure,
                ResourceYieldPerCapita = table.ResourceYieldPerCapita,
                ResourceYieldWeight = table.ResourceYieldWeight,
                FailureYieldPercent = table.FailureYieldPercent,
                MarketSupplySensitivityPercent = table.MarketSupplySensitivityPercent,
                MarketDemandSensitivityPercent = table.MarketDemandSensitivityPercent,
                MarketDeathPressurePercent = table.MarketDeathPressurePercent,
                MarketProductDemandReference = table.MarketProductDemandReference,
                EventDailyChancePerMyriad = table.EventDailyChancePerMyriad,
                MaxConcurrentEvents = table.MaxConcurrentEvents,
                EventSupplyFloorPercent = table.EventSupplyFloorPercent,
                EventSupplyCeilingPercent = table.EventSupplyCeilingPercent,
                EventDemandFloorPercent = table.EventDemandFloorPercent,
                EventDemandCeilingPercent = table.EventDemandCeilingPercent,
                EventRiskBonusCap = table.EventRiskBonusCap,
            };

            // 생성자가 사라져 검증 시점이 여기(변환 직후)로 옮겨 왔다 — SimulationParameters.Validate 참조.
            parameters.Validate();
            return parameters;
        }
    }
}
