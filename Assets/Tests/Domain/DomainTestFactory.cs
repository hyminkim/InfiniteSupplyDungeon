using System;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // Domain 테스트의 공용 픽스처. ShopState는 생성자 인자가 5개이고 재고를 채우는 경로가
    // 공개 API뿐이라, 테스트마다 준비 코드를 쓰면 검증하려는 조건이 준비 코드에 묻힌다.
    //
    // 이 어셈블리는 Domain과 달리 noEngineReferences를 쓸 수 없다 — UnityEngine.TestRunner가
    // UnityEngine을 참조하기 때문이다. Domain.asmdef 자신은 계속 true이므로
    // "Domain 폴더만 떼어내 콘솔 프로젝트에서 컴파일된다"(스크립트_구조.md §③)는 기준은 그대로다.
    internal static class DomainTestFactory
    {
        // 기본 1:1 레시피 3종. 기획서 §2.1 "재료 1 : 상품 1 고정"을 그대로 옮긴 것이다.
        public static CraftingRecipe[] DefaultRecipes()
            => new[]
            {
                new CraftingRecipe(ItemId.IronOre, ItemId.IronSword),
                new CraftingRecipe(ItemId.Leather, ItemId.LeatherArmor),
                new CraftingRecipe(ItemId.Herb, ItemId.Potion),
            };

        // 기본값은 "어느 한도에도 먼저 걸리지 않는" 넉넉한 상점이다.
        // 한도를 검증하는 테스트가 그 한도만 좁혀 쓸 수 있게 한다.
        public static ShopState Shop(
            int gold = 1000,
            int storageCapacity = 100,
            int stallCapacity = 20,
            int workshopCapacity = 10,
            CraftingRecipe[] recipes = null)
            => new ShopState(gold, storageCapacity, stallCapacity, workshopCapacity,
                             recipes ?? DefaultRecipes());

        // 창고에 재고를 공짜로 꽂는다. 단가 0의 Buy라서 소지금이 줄지 않는다 —
        // 준비 단계가 검증 대상(소지금)을 오염시키지 않게 하려는 것이다.
        //
        // ⚠️ Buy는 완제품도 받는다(재료 검사가 없다). 그 성질에 기대고 있으므로,
        //    나중에 Buy에 IsMaterial 검사가 붙으면 이 메서드 하나만 고치면 된다.
        public static void GiveStock(ShopState shop, ItemId id, int quantity)
            => shop.Buy(id, quantity, 0);

        // 창고를 거치지 않고 곧바로 매대에 재고를 꽂는다. GiveStock + Display를 매번 쓰지 않게 한다.
        public static void GiveDisplayed(ShopState shop, ItemId product, int quantity)
        {
            GiveStock(shop, product, quantity);
            shop.Display(product, quantity);
        }

        // ResetOrder된 PlayerOrder. "하루의 시작" 상태(매입 0, 진열 목표 = 지금 매대)를
        // 준비 코드 한 줄로 만든다 — 목표 수량 계약에서는 `new PlayerOrder()`가 아니라
        // 이 상태가 진짜 기본값이다.
        public static PlayerOrder Order(ShopState shop)
        {
            var order = new PlayerOrder();
            shop.ResetOrder(order);
            return order;
        }

        // 모든 품목이 같은 가격 · 같은 시장 물량인 시세표.
        public static DailyQuote Quote(int day = 1, int price = 10, int delta = 0, int marketStock = 1000)
        {
            var quotes = new ItemQuote[ItemIds.Count];
            for (int i = 0; i < quotes.Length; i++)
                quotes[i] = new ItemQuote(price, delta, marketStock);
            return new DailyQuote(day, quotes);
        }

        // BalanceTable.cs의 기본값과 같은 값을 갖는 SimulationParameters. 자주 흔들 값들만
        // 선택 인자로 열어 두고 나머지는 고정한다 — 테스트마다 30개 필드를 전부 나열하지 않게 한다.
        public static SimulationParameters Params(
            int dungeonInitialRisk = 100,
            int dungeonInitialResources = 5000,
            int adventurerInitialPopulation = 10,
            int adventurerInitialPower = 100,
            int adventurerPopulationCap = 30,
            int combatBaseSuccessPercent = 50,
            int dungeonRiskGrowthRate = 1,
            int dungeonRiskGrowthPercent = 2,
            int eventDailyChancePerMyriad = 2000,
            int maxConcurrentEvents = 2)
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
                DungeonRiskGrowthRate = dungeonRiskGrowthRate,
                AdventurerInitialPopulation = adventurerInitialPopulation,
                AdventurerInitialPower = adventurerInitialPower,
                AdventurerInitialGold = 500,
                DungeonInitialRisk = dungeonInitialRisk,
                DungeonRiskGrowthPercent = dungeonRiskGrowthPercent,
                DungeonRiskCap = 1000000,
                DungeonInitialResources = dungeonInitialResources,
                DungeonResourceRegenPerDay = 200,
                AdventurerReplenishPerDay = 1,
                AdventurerPopulationCap = adventurerPopulationCap,
                EquipmentPower = new[] { 0, 0, 0, 30, 20, 5 },
                CombatBaseSuccessPercent = combatBaseSuccessPercent,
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
                EventDailyChancePerMyriad = eventDailyChancePerMyriad,
                MaxConcurrentEvents = maxConcurrentEvents,
                EventSupplyFloorPercent = 20,
                EventSupplyCeilingPercent = 200,
                EventDemandFloorPercent = 20,
                EventDemandCeilingPercent = 200,
                EventRiskBonusCap = 5000,
            };
            p.Validate();
            return p;
        }
    }

    // Next(int maxValue)를 고정값으로 override한다. 전투 판정의 성공/실패 분기를 시드 뽑기 없이
    // 고정하려는 것이다 — CombatResolver.Resolve는 rng.Next(100) 한 번만 부르므로,
    // 이 값 하나로 성공/실패를 확정할 수 있다.
    internal sealed class FixedRandom : Random
    {
        readonly int value;

        FixedRandom(int value)
        {
            this.value = value;
        }

        public override int Next(int maxValue) => value;

        public static Random AlwaysRoll(int value) => new FixedRandom(value);
    }

    // FixedRandom과 같은 모양이지만, Next(int) 호출 횟수를 센다. EventScheduler.Advance가
    // 분기(발동/미발동/상한 도달)와 무관하게 항상 rng를 정확히 2회 부르는지(★ 결정성 불변식)
    // 검증하는 데 쓴다.
    internal sealed class CountingRandom : Random
    {
        readonly int value;

        public int CallCount { get; private set; }

        CountingRandom(int value)
        {
            this.value = value;
        }

        public override int Next(int maxValue)
        {
            CallCount++;
            return value;
        }

        public static CountingRandom AlwaysRoll(int value) => new CountingRandom(value);
    }

    // 품목별로 가격·물량을 달리 줘야 할 때 쓴다. 체이닝.
    //   QuoteBuilder.Default().Price(ItemId.IronOre, 5).Stock(ItemId.Leather, 3).Build()
    // ItemQuote는 readonly struct이고 세터가 없으므로, prices/deltas/stocks 3개 배열을
    // 따로 들고 Build()에서 ItemQuote를 한꺼번에 만든다.
    internal sealed class QuoteBuilder
    {
        readonly int day;
        readonly int[] prices;
        readonly int[] deltas;
        readonly int[] stocks;

        QuoteBuilder(int day, int price, int delta, int marketStock)
        {
            this.day = day;
            prices = new int[ItemIds.Count];
            deltas = new int[ItemIds.Count];
            stocks = new int[ItemIds.Count];
            for (int i = 0; i < ItemIds.Count; i++)
            {
                prices[i] = price;
                deltas[i] = delta;
                stocks[i] = marketStock;
            }
        }

        public static QuoteBuilder Default(int day = 1, int price = 10, int delta = 0, int marketStock = 1000)
            => new QuoteBuilder(day, price, delta, marketStock);

        public QuoteBuilder Price(ItemId id, int price)
        {
            prices[(int)id] = price;
            return this;
        }

        public QuoteBuilder Delta(ItemId id, int delta)
        {
            deltas[(int)id] = delta;
            return this;
        }

        public QuoteBuilder Stock(ItemId id, int marketStock)
        {
            stocks[(int)id] = marketStock;
            return this;
        }

        public DailyQuote Build()
        {
            var quotes = new ItemQuote[ItemIds.Count];
            for (int i = 0; i < ItemIds.Count; i++)
                quotes[i] = new ItemQuote(prices[i], deltas[i], stocks[i]);
            return new DailyQuote(day, quotes);
        }
    }
}
