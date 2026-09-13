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
            return new SimulationParameters(
                table.UpkeepPerDay,
                table.TaxRatePercent,
                table.BasePrice,
                table.BaseStock,
                table.PriceSwingPercent,
                table.RaidLootCountMin,
                table.RaidLootCountMax,
                table.StorageCapacityLossMin,
                table.StorageCapacityLossMax,
                table.StallCapacityLossMin,
                table.StallCapacityLossMax,
                table.DungeonRiskGrowthRate,
                table.AdventurerInitialPopulation,
                table.AdventurerInitialPower,
                table.AdventurerInitialGold);
        }
    }
}
