using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.App
{
    // App 테스트의 공용 픽스처. Assets/Tests/Domain/DomainTestFactory.cs는 internal이라 이
    // 어셈블리에서 재사용할 수 없으므로, 필요한 최소한만 새로 만든다. 값은 그 파일의
    // DomainTestFactory.Params()/Shop()과 동일하게 맞춘다 — 별도 검증 대상은 아니고 그냥
    // 도메인 객체를 조립하기 위한 재료다.
    internal static class AppTestFactory
    {
        public static CraftingRecipe[] DefaultRecipes()
            => new[]
            {
                new CraftingRecipe(ItemId.IronOre, ItemId.IronSword),
                new CraftingRecipe(ItemId.Leather, ItemId.LeatherArmor),
                new CraftingRecipe(ItemId.Herb, ItemId.Potion),
            };

        public static ShopState Shop(
            int gold = 1000,
            int storageCapacity = 100,
            int stallCapacity = 20,
            int workshopCapacity = 10)
            => new ShopState(gold, storageCapacity, stallCapacity, workshopCapacity, DefaultRecipes());

        public static SimulationParameters Params()
        {
            var p = new SimulationParameters
            {
                UpkeepPerDay = 50,
                TaxRatePercent = 10,
                BasePrice = new[] { 45, 32, 15, 1200, 800, 50 },
                BaseStock = new[] { 80, 40, 12, 0, 0, 0 },
                PriceSwingPercent = 20,
                RaidLootCountMin = 1,
                RaidLootCountMax = 10,
                StorageCapacityLossMin = 0,
                StorageCapacityLossMax = 20,
                StallCapacityLossMin = 0,
                StallCapacityLossMax = 5,
                DungeonRiskGrowthRate = 1,
                AdventurerInitialPopulation = 10,
                AdventurerInitialPower = 100,
                AdventurerInitialGold = 500,
                DungeonInitialRisk = 100,
                DungeonRiskGrowthPercent = 2,
                DungeonRiskCap = 1000000,
                DungeonInitialResources = 5000,
                DungeonResourceRegenPerDay = 200,
                AdventurerReplenishPerDay = 1,
                AdventurerPopulationCap = 30,
                EquipmentPower = new[] { 0, 0, 0, 30, 20, 5 },
                CombatBaseSuccessPercent = 50,
                CombatMinSuccessPercent = 5,
                CombatMaxSuccessPercent = 95,
                CasualtyPercentOnSuccess = 20,
                CasualtyPercentOnFailure = 60,
                ResourceYieldPerCapita = 6,
                ResourceYieldWeight = new[] { 50, 30, 20, 0, 0, 0 },
                FailureYieldPercent = 30,
                MarketSupplySensitivityPercent = 80,
                MarketDemandSensitivityPercent = 60,
                MarketDeathPressurePercent = 5,
                MarketProductDemandReference = 5,
            };
            p.Validate();
            return p;
        }

        // GameContext 하나를 통짜로 만든다. 대부분의 GameContext 테스트가 "그냥 하나 있으면 되는" 조립이라
        // 매번 5줄씩 반복하지 않게 한다.
        public static GameContext Context(int randomSeed = 1)
        {
            var shop = Shop();
            var order = new PlayerOrder();
            shop.ResetOrder(order);
            var sim = new EconomySimulation(Params(), shop, new System.Random(randomSeed));
            return new GameContext(sim, shop, order);
        }
    }
}
