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
            var supplyWeight = new double[ItemIds.Count];
            for (int i = 0; i < supplyWeight.Length; i++) supplyWeight[i] = 1.0; // 재료가 아닌 칸은 읽히지 않는다(Domain 기본값과 같게 1.0).
            FillRows(t.Materials, ItemIds.Materials, "materials", "재료", row => row?.id, (row, id) =>
            {
                baseBuyPrice[(int)id] = row.baseBuyPrice;
                supplyWeight[(int)id] = row.supplyWeight;
            });

            var baseValue = new int[ItemIds.Count];
            var competitorShelf = new int[ItemIds.Count];
            FillRows(t.Products, ItemIds.Products, "products", "완제품", row => row?.id, (row, id) =>
            {
                baseValue[(int)id] = row.baseValue;
                competitorShelf[(int)id] = row.competitorInitialShelf;
            });

            return new SimulationParameters
            {
                BaseBuyPrice = baseBuyPrice,
                SupplyRatioBaseWeight = supplyWeight,
                BaseValue = baseValue,
                CompetitorInitialShelf = competitorShelf,
                ExpansionCosts = new ExpansionCostTable(
                    ToCurve(t.WarehouseExpansion, "warehouseExpansion"),
                    ToCurve(t.CounterExpansion, "counterExpansion"),
                    ToCurve(t.WorkshopExpansion, "workshopExpansion")),

                // 품목
                CpSword = t.CpSword,
                CpArmor = t.CpArmor,
                CpBare = t.CpBare,
                // 던전
                RegenBase = t.RegenBase,
                RegenGamma = t.RegenGamma,
                ReductionGreat = t.ReductionGreat,
                ReductionSuccess = t.ReductionSuccess,
                DangerReductionOnFail = t.DangerReductionOnFail,
                InitialDanger = t.InitialDanger,
                SupplyValueRate = t.SupplyValueRate,
                SupplyMultGreat = t.SupplyMultGreat,
                SupplyMultSuccess = t.SupplyMultSuccess,
                SupplyMultFail = t.SupplyMultFail,
                SupplyRatioFloor = t.SupplyRatioFloor,
                // 길드 할당
                CompetitorQuota = t.CompetitorQuota,
                // 전투력
                ResearchCpBonus = t.ResearchCpBonus,
                PotionBonusRate = t.PotionBonusRate,
                RationPenalty = t.RationPenalty,
                InitialPopulation = t.InitialPopulation,
                InitialWeapons = t.InitialWeapons,
                InitialArmors = t.InitialArmors,
                InitialAdventurerCash = t.InitialAdventurerCash,
                // 전투 판정
                FailBase = t.FailBase,
                FailSlope = t.FailSlope,
                FailMin = t.FailMin,
                FailMax = t.FailMax,
                GreatCap = t.GreatCap,
                GreatSlope = t.GreatSlope,
                RaidBase = t.RaidBase,
                RaidSlope = t.RaidSlope,
                RaidCap = t.RaidCap,
                // 전투 후
                WeaponBreakRate = t.WeaponBreakRate,
                ArmorBreakRate = t.ArmorBreakRate,
                BaseGold = t.BaseGold,
                GoldExponent = t.GoldExponent,
                GoldMultGreat = t.GoldMultGreat,
                GoldMultSuccess = t.GoldMultSuccess,
                LivingCostPerCapita = t.LivingCostPerCapita,
                PopulationRateGreat = t.PopulationRateGreat,
                PopulationRateSuccess = t.PopulationRateSuccess,
                PopulationAlpha = t.PopulationAlpha,
                PopulationRateOnFail = t.PopulationRateOnFail,
                // 공시가
                PriceElasticity = t.PriceElasticity,
                PriceFloor = t.PriceFloor,
                PriceCeiling = t.PriceCeiling,
                PriceSmoothing = t.PriceSmoothing,
                ResearchValueBonus = t.ResearchValueBonus,
                CpOptMultiplier = t.CpOptMultiplier,
                // 모험가 구매
                SpendPropensity = t.SpendPropensity,
                MarketScale = t.MarketScale,
                ReservationTheta = t.ReservationTheta,
                PreferenceBetaLow = t.PreferenceBetaLow,
                PreferenceBetaHigh = t.PreferenceBetaHigh,
                // 경쟁 상점
                CompetitorInitialCash = t.CompetitorInitialCash,
                CompetitorShelfDecayRate = t.CompetitorShelfDecayRate,
                SalesSplitOfferExponent = t.SalesSplitOfferExponent,
                // 플레이어 상점
                DamagedWarehouseRate = t.DamagedWarehouseRate,
                RaidLossRate = t.RaidLossRate,
                EmergencyExpansionMultiplier = t.EmergencyExpansionMultiplier,
                BaseRepairFee = t.BaseRepairFee,
                BaseUpkeep = t.BaseUpkeep,
                UpkeepPerSlot = t.UpkeepPerSlot,
                InitialPlayerGold = t.InitialPlayerGold,
                InitialCraftCapacity = t.InitialCraftCapacity,
                InitialCounterCapacity = t.InitialCounterCapacity,
                InitialWarehouseCapacity = t.InitialWarehouseCapacity,
                // 연구
                ResearchBaseCost = t.ResearchBaseCost,
                // 소문
                AmbiguityHighChance = t.AmbiguityHighChance,
                SupplyTrendBand = t.SupplyTrendBand,
                CashRichMultiple = t.CashRichMultiple,
                CashPoorMultiple = t.CashPoorMultiple,
                ThreatDeficit = t.ThreatDeficit,
                // 이벤트
                EventDailyChancePerMyriad = t.EventDailyChancePerMyriad,
                MaxConcurrentEvents = t.MaxConcurrentEvents,
                EventSupplyFloorPercent = t.EventSupplyFloorPercent,
                EventSupplyCeilingPercent = t.EventSupplyCeilingPercent,
                EventDemandFloorPercent = t.EventDemandFloorPercent,
                EventDemandCeilingPercent = t.EventDemandCeilingPercent,
                EventRiskBonusCap = t.EventRiskBonusCap,
            };
        }

        static ExpansionCurve ToCurve(ExpansionCurveRow row, string name)
        {
            if (row == null) throw new ArgumentException($"BalanceTable.{name}이(가) 비어 있다.");
            return new ExpansionCurve(row.stepAmount, row.baseUnitCost, row.growthPerHundredCapacity);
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
