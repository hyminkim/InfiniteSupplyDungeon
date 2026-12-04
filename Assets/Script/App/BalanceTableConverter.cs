using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// <see cref="BalanceTable"/>(Data, SO) → <see cref="SimulationParameters"/>(Domain) 변환. 프로퍼티를 전부 이름으로 명시 대입한다
    /// (필드 ↔ 프로퍼티 짝이 빠지면 BalanceTableConverterTests가 잡는다). 값 검증은 여기서 하지 않는다 — <c>EconomySimulation</c>
    /// 생성자가 <c>SimulationParameters.Validate()</c>를 부르므로 한 곳에서만 한다. 여기서 던지는 것은 "행이 빠졌다/중복됐다"처럼
    /// 배열로 풀 수 없는 구조 오류뿐이다.
    ///
    /// App 계층 — Data와 Domain을 모두 보는 얇은 변환기. Domain은 Data를 모른다.
    /// </summary>
    public static class BalanceTableConverter
    {
        public static SimulationParameters ToParameters(BalanceTable t)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));

            var baseBuyPrice = new int[ItemIds.Count];
            var materialRatio = new double[ItemIds.Count];
            FillRows(t.Materials, ItemIds.Materials, "materials", "원재료", row => row?.id, (row, id) =>
            {
                baseBuyPrice[(int)id] = row.baseBuyPrice;
                materialRatio[(int)id] = row.ratio;
            });

            var baseValue = new int[ItemIds.Count];
            var guildStock = new int[ItemIds.Count];
            var playerStock = new int[ItemIds.Count];
            var buyWeight = new double[ItemIds.Count];
            FillRows(t.Products, ItemIds.Products, "products", "완제품", row => row?.id, (row, id) =>
            {
                baseValue[(int)id] = row.baseValue;
                guildStock[(int)id] = row.initialGuildStock;
                playerStock[(int)id] = row.initialPlayerStock;
                buyWeight[(int)id] = row.buyWeight;
            });

            var eventCountWeights = new double[t.EventCountWeights.Count];
            for (int i = 0; i < eventCountWeights.Length; i++) eventCountWeights[i] = t.EventCountWeights[i];

            return new SimulationParameters
            {
                BaseBuyPrice = baseBuyPrice,
                MaterialRatio = materialRatio,
                BaseValue = baseValue,
                InitialGuildProductStock = guildStock,
                InitialPlayerStock = playerStock,
                BuyWeight = buyWeight,
                EventCountWeights = eventCountWeights,

                // 월드·던전
                InitialPopulation = t.InitialPopulation,
                PopGrowthPerSuccess = t.PopGrowthPerSuccess,
                InitialDanger = t.InitialDanger,
                // 채굴
                SupplyValueAlpha = t.SupplyValueAlpha,
                // 던전 노르마
                DungeonDeadlineDays = t.DungeonDeadlineDays,
                DungeonHpPerDanger = t.DungeonHpPerDanger,
                FirstDungeonHpPerDanger = t.FirstDungeonHpPerDanger,
                FailBreakMultiplier = t.FailBreakMultiplier,
                ClearBonusSupplyRate = t.ClearBonusSupplyRate,
                ClearBonusManaShare = t.ClearBonusManaShare,
                DangerStepOnClear = t.DangerStepOnClear,
                DangerPerFail = t.DangerPerFail,
                DangerPerDayLeft = t.DangerPerDayLeft,
                RepairDefeatEndsGame = t.RepairDefeatEndsGame,
                // 파손·습격·원정
                BreakRateWeapon = t.BreakRateWeapon,
                BreakRateArmor = t.BreakRateArmor,
                RaidChanceOnFail = t.RaidChanceOnFail,
                DefenseCoefPerPop = t.DefenseCoefPerPop,
                PotionHeal = t.PotionHeal,
                MaxTurns = t.MaxTurns,
                AtkPerSword = t.AtkPerSword,
                DefPerArmor = t.DefPerArmor,
                StaminaPerAdventurer = t.StaminaPerAdventurer,
                EnvFatigueRate = t.EnvFatigueRate,
                // 길드·시장
                GuildWeightFloor = t.GuildWeightFloor,
                MagicPegValue = t.MagicPegValue,
                MLife = t.MLife,
                // 초기 상태
                InitialPlayerGold = t.InitialPlayerGold,
                InitialMarketCash = t.InitialMarketCash,
                InitialGuildGold = t.InitialGuildGold,
                InitialCapWarehouse = t.InitialCapWarehouse,
                InitialCapCraft = t.InitialCapCraft,
                InitialCapCounter = t.InitialCapCounter,
                // 창고·수리·습격
                RepairFeeBase = t.RepairFeeBase,
                MaintBase = t.MaintBase,
                MaintPerSlot = t.MaintPerSlot,
                RaidLossRate = t.RaidLossRate,
                DamagedWarehouseRate = t.DamagedWarehouseRate,
                // 기타
                InitialConsumptionRate = t.InitialConsumptionRate,
                // 경제 개편
                GuildStockRatio = t.GuildStockRatio,
                RationStockDays = t.RationStockDays,
                PriceCurveK = t.PriceCurveK,
                AdventurerMoneyShare = t.AdventurerMoneyShare,
                ManaStonePerCapita = t.ManaStonePerCapita,
                CombatNoise = t.CombatNoise,
                RumourFalseRate = t.RumourFalseRate,
                // R&D 연구소
                RndWarehouseBaseCost = t.RndWarehouseBaseCost,
                RndWarehouseCostStep = t.RndWarehouseCostStep,
                RndWarehouseCapStep = t.RndWarehouseCapStep,
                RndCounterBaseCost = t.RndCounterBaseCost,
                RndCounterCostStep = t.RndCounterCostStep,
                RndCounterCapStep = t.RndCounterCapStep,
                RndCraftBaseCost = t.RndCraftBaseCost,
                RndCraftCostStep = t.RndCraftCostStep,
                RndCraftCapStep = t.RndCraftCapStep,
                RndWeaponBaseCost = t.RndWeaponBaseCost,
                RndWeaponCostStep = t.RndWeaponCostStep,
                RndWeaponAtkStep = t.RndWeaponAtkStep,
                RndArmorBaseCost = t.RndArmorBaseCost,
                RndArmorCostStep = t.RndArmorCostStep,
                RndArmorDefStep = t.RndArmorDefStep,
                RndPotionBaseCost = t.RndPotionBaseCost,
                RndPotionCostStep = t.RndPotionCostStep,
                RndPotionHealStep = t.RndPotionHealStep,
                RndQualityPriceScale = t.RndQualityPriceScale,
                RndFuturesUnlockCost = t.RndFuturesUnlockCost,
                RndFuturesBaseMultiplier = t.RndFuturesBaseMultiplier,
                RndFuturesMultBaseCost = t.RndFuturesMultBaseCost,
                RndFuturesMultCostStep = t.RndFuturesMultCostStep,
                RndFuturesMultStep = t.RndFuturesMultStep,
                FuturesMinTerm = t.FuturesMinTerm,
                FuturesMaxTerm = t.FuturesMaxTerm,
                FuturesFeeRate = t.FuturesFeeRate,
                FuturesExpectedM = t.FuturesExpectedM,
                FuturesLevCapRatio = t.FuturesLevCapRatio,
                FuturesRevVaultRatio = t.FuturesRevVaultRatio,
            };
        }

        // required의 품목마다 정확히 한 행이 있어야 한다. 빠지거나 겹치거나 엉뚱한 종류의 ItemId가 있으면 ArgumentException.
        static void FillRows<T>(IReadOnlyList<T> rows, ItemId[] required, string listName, string kind,
            Func<T, ItemId?> idOf, Action<T, ItemId> apply) where T : class
        {
            var seen = new HashSet<ItemId>();
            foreach (var row in rows)
            {
                var id = idOf(row);
                if (!id.HasValue) throw new ArgumentException($"BalanceTable.{listName}에 빈 행이 있다.");
                if (Array.IndexOf(required, id.Value) < 0)
                    throw new ArgumentException($"BalanceTable.{listName}의 {id.Value}은(는) {kind}가 아니다.");
                if (!seen.Add(id.Value))
                    throw new ArgumentException($"BalanceTable.{listName}에 {id.Value} 행이 중복됐다.");
                apply(row, id.Value);
            }

            foreach (var id in required)
                if (!seen.Contains(id))
                    throw new ArgumentException($"BalanceTable.{listName}에 {id} 행이 없다({kind} 전종 필요).");
        }
    }
}
