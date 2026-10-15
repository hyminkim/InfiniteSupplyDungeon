using System;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 오케스트레이터를 하루씩 몰아 주는 스크립트 봇들. 장기 시뮬레이션 테스트(원장·결정성·불변식)가 같이 쓴다.
    // 봇은 CanXxx로 먼저 확인하고 통과한 명령만 실행한다 — 봇이 도메인 예외를 일으키면 그 자체가 버그다.
    internal static class SimBots
    {
        // 아무것도 사지 않는 플레이어: 영업 개시 → (습격 과적이면 정리) → 하루 종료. 수리도 하지 않는다.
        public static NightResult IdleDay(EconomySimulation sim, Action afterCommand = null)
        {
            ClearOverflow(sim, afterCommand);
            sim.OpenBusiness();
            afterCommand?.Invoke();
            ClearOverflow(sim, afterCommand);
            var night = sim.EndDay();
            afterCommand?.Invoke();
            return night;
        }

        // 살 수 있는 만큼 사고 → 가능한 만큼 가공하고 → 매대를 채우고 → 영업 → 정리 → 하루 종료.
        // 수리비를 낼 수 있으면 즉시 수리한다(수리비가 통화 소멸로 원장에 잡히는지도 같이 굴려 본다).
        public static NightResult BuyCraftDisplayDay(EconomySimulation sim, Action afterCommand = null)
        {
            Action after = afterCommand ?? (() => { });

            if (sim.CanRepair() == DomainError.None) { sim.Repair(); after(); }
            ClearOverflow(sim, afterCommand);

            // 매입: 마석은 길드의 몫이라 건드리지 않고(창고만 차지한다) 가공 가능한 원재료만 산다.
            foreach (var raw in ItemIds.Materials)
            {
                if (!sim.Recipes.HasRecipeFor(raw)) continue;
                int price = sim.CurrentQuote[raw].Price;
                int qty = Math.Min(sim.RemainingMarketSupplyOf(raw), (int)Math.Min(int.MaxValue, sim.Shop.Gold / price));
                qty = Math.Min(qty, sim.Shop.EffectiveWarehouseCapacity - sim.Shop.WarehouseUsed);
                while (qty > 0 && sim.CanBuy(raw, qty) != DomainError.None) qty--;
                if (qty > 0) { sim.Buy(raw, qty); after(); }
            }

            // 가공: 작업장 빈 자리가 허락하는 한 최대 횟수.
            foreach (var raw in ItemIds.Materials)
            {
                if (!sim.Recipes.HasRecipeFor(raw)) continue;
                int batches = Math.Min(sim.Shop.WarehouseOf(raw) / sim.Recipes.InputCountOf(raw), sim.Shop.FreeWorkshopSpace);
                if (batches > 0 && sim.CanLoadWorkshop(raw, batches) == DomainError.None) { sim.LoadWorkshop(raw, batches); after(); }
            }

            // 진열: 창고의 완제품을 매대 빈자리만큼 올린다.
            foreach (var product in ItemIds.Products)
            {
                int target = sim.Shop.CounterOf(product) + Math.Min(sim.Shop.WarehouseOf(product), sim.Shop.FreeCounterSpace);
                if (target > sim.Shop.CounterOf(product) && sim.CanSetCounter(product, target) == DomainError.None)
                {
                    sim.SetCounter(product, target);
                    after();
                }
            }

            ClearOverflow(sim, afterCommand);
            sim.OpenBusiness();
            after();

            // 결산: 입고로 생긴 과적은 매대로 옮기고, 그래도 남으면 폐기한다.
            foreach (var product in ItemIds.Products)
            {
                int target = sim.Shop.CounterOf(product) + Math.Min(sim.Shop.WarehouseOf(product), sim.Shop.FreeCounterSpace);
                if (sim.Shop.Overflow > 0 && target > sim.Shop.CounterOf(product) && sim.CanSetCounter(product, target) == DomainError.None)
                {
                    sim.SetCounter(product, target);
                    after();
                }
            }
            ClearOverflow(sim, afterCommand);

            var night = sim.EndDay();
            after();
            return night;
        }

        // 창고 과적이 풀릴 때까지 가장 많이 쌓인 품목부터 필요한 만큼 버린다(§5.7-2 초과분 무상 폐기).
        public static void ClearOverflow(EconomySimulation sim, Action afterCommand = null)
        {
            while (sim.Shop.Overflow > 0)
            {
                ItemId biggest = ItemId.IronOre;
                int most = -1;
                for (int i = 0; i < ItemIds.Count; i++)
                {
                    int have = sim.Shop.WarehouseOf((ItemId)i);
                    if (have > most) { most = have; biggest = (ItemId)i; }
                }
                sim.Discard(biggest, Math.Min(most, sim.Shop.Overflow));
                afterCommand?.Invoke();
            }
        }
    }
}
