using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace Sim.Runner.Bots
{
    /// <summary>
    /// 마진을 보고 움직이는 봇. 순서: 수리 → 연구 → 작업장 확장 → 매입 → 진열 → 과적 비우기.
    /// - 매입: 완제품 시세 ≥ 1.2 · 투입량 · 재료 시세인 재료만, 마진이 큰 것부터, 작업장+창고의 빈 자리와 골드가 허락하는 만큼.
    /// - 진열: 시세가 높은 완제품부터 매대를 채운다(꽉 찼으면 더 싼 진열품을 창고로 내리고 바꾼다).
    /// - 수리: 창고가 손상됐고 골드 ≥ 수리비 2배. 연구: 가장 많이 팔린 완제품, 골드 ≥ 비용 5배.
    /// - 확장: 어제 작업장이 다 찼고 골드 ≥ 작업장 1칸 확장비 5배.
    /// - 과적: 가치가 가장 낮은 것부터 버린다.
    /// </summary>
    public sealed class GreedyBot : IBot
    {
        const double MarginThreshold = 1.2;
        const int RepairGoldFactor = 2;
        const int ResearchGoldFactor = 5;
        const int ExpandGoldFactor = 5;

        readonly RecipeBook recipes = RecipeBook.Default;
        readonly long[] soldTotals = new long[ItemIds.Count];
        BusinessResult seenBusiness;
        bool workshopWasFull;

        public string Name => "greedy";

        public void Trade(EconomySimulation sim)
        {
            Absorb(sim);
            Repair(sim);
            Research(sim);
            ExpandWorkshop(sim);
            Buy(sim);
            Display(sim);
            BotUtil.ClearOverflow(sim);
        }

        public void Settle(EconomySimulation sim) => BotUtil.ClearOverflow(sim);

        // 어제 영업의 판매량을 누적한다(가장 잘 팔린 완제품 판단용). LastBusiness는 같은 객체를 두 번 세지 않는다.
        void Absorb(EconomySimulation sim)
        {
            var business = sim.LastBusiness;
            if (business == null || ReferenceEquals(business, seenBusiness)) return;
            seenBusiness = business;
            foreach (var product in ItemIds.Products)
                soldTotals[(int)product] += business.Purchase.PlayerSold[product];
        }

        void Repair(EconomySimulation sim)
        {
            if (sim.CanScheduleRepair() != DomainError.None) return;
            if (sim.Shop.Gold >= RepairGoldFactor * sim.Shop.RepairCost)
                sim.ScheduleRepair();
        }

        void Research(EconomySimulation sim)
        {
            ItemId best = default;
            long bestSold = 0;
            foreach (var product in ItemIds.Products)
            {
                if (soldTotals[(int)product] > bestSold)
                {
                    best = product;
                    bestSold = soldTotals[(int)product];
                }
            }
            if (bestSold == 0) return;

            long cost = sim.Research.CostOfNext(best, sim.Parameters);
            if (sim.Shop.Gold >= ResearchGoldFactor * cost && sim.CanResearchProduct(best) == DomainError.None)
                sim.ResearchProduct(best);
        }

        void ExpandWorkshop(EconomySimulation sim)
        {
            if (!workshopWasFull) return;
            if (sim.CanExpand(ExpansionZone.Workshop, 1) != DomainError.None) return;
            if (sim.Shop.Gold >= ExpandGoldFactor * sim.QuoteExpansion(ExpansionZone.Workshop, 1))
                sim.Expand(ExpansionZone.Workshop, 1);
        }

        void Buy(EconomySimulation sim)
        {
            var quote = sim.CurrentQuote;
            var candidates = new List<(ItemId material, double margin)>();
            foreach (var material in ItemIds.Materials)
            {
                var recipe = recipes.OfMaterial(material);
                double cost = (double)recipe.InputCount * quote[material].Price;
                if (cost <= 0) continue;
                double margin = quote[recipe.Product].Price / cost;
                if (margin >= MarginThreshold) candidates.Add((material, margin));
            }
            candidates.Sort((a, b) =>
            {
                int byMargin = b.margin.CompareTo(a.margin);
                return byMargin != 0 ? byMargin : ((int)a.material).CompareTo((int)b.material);
            });

            foreach (var (material, _) in candidates)
            {
                int price = quote[material].Price;
                int freeWarehouse = Math.Max(0, sim.Shop.EffectiveWarehouseCapacity - sim.Shop.WarehouseUsed);
                long fit = (long)sim.Shop.FreeWorkshopSpace + freeWarehouse;
                long affordable = sim.Shop.Gold / Math.Max(1, price);
                int qty = (int)Math.Min(Math.Min(sim.RemainingQuotaOf(material), fit), affordable);
                if (qty > 0 && sim.CanBuy(material, qty) == DomainError.None)
                    sim.Buy(material, qty);
            }

            workshopWasFull = sim.Shop.FreeWorkshopSpace == 0;
        }

        void Display(EconomySimulation sim)
        {
            var quote = sim.CurrentQuote;
            var byPriceDesc = new List<ItemId>(ItemIds.Products);
            byPriceDesc.Sort((a, b) =>
            {
                int byPrice = quote[b].Price.CompareTo(quote[a].Price);
                return byPrice != 0 ? byPrice : ((int)a).CompareTo((int)b);
            });

            foreach (var product in byPriceDesc)
            {
                int want = sim.Shop.WarehouseOf(product);
                if (want <= 0) continue;

                int move = Math.Min(sim.Shop.FreeCounterSpace, want);
                if (move > 0 && sim.CanSetCounter(product, sim.Shop.CounterOf(product) + move) == DomainError.None)
                {
                    sim.SetCounter(product, sim.Shop.CounterOf(product) + move);
                    want -= move;
                }

                // 매대가 찼는데 더 비싼 물건이 창고에 있으면 가장 싼 진열품부터 내리고 바꾼다.
                for (int i = byPriceDesc.Count - 1; i >= 0 && want > 0; i--)
                {
                    var cheaper = byPriceDesc[i];
                    if (quote[cheaper].Price >= quote[product].Price) break;

                    int swap = Math.Min(sim.Shop.CounterOf(cheaper), want);
                    if (swap <= 0) continue;
                    if (sim.CanSetCounter(cheaper, sim.Shop.CounterOf(cheaper) - swap) != DomainError.None) continue;

                    sim.SetCounter(cheaper, sim.Shop.CounterOf(cheaper) - swap);
                    if (sim.CanSetCounter(product, sim.Shop.CounterOf(product) + swap) == DomainError.None)
                    {
                        sim.SetCounter(product, sim.Shop.CounterOf(product) + swap);
                        want -= swap;
                    }
                }
            }
        }
    }
}
