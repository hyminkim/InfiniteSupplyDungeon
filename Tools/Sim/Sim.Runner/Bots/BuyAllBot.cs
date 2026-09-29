using System;
using InfiniteSupplyDungeon.Domain;

namespace Sim.Runner.Bots
{
    /// <summary>
    /// 길드 할당 전량을 살 수 있는 만큼 사고(ItemId 순서로 골드가 닿는 데까지), 가진 완제품을 매대 용량까지 전부 진열한다.
    /// 가격도 수요도 보지 않는 무지성 기준선이다.
    /// </summary>
    public sealed class BuyAllBot : IBot
    {
        public string Name => "buyall";

        public void Trade(EconomySimulation sim)
        {
            foreach (var material in ItemIds.Materials)
            {
                int price = sim.CurrentQuote[material].Price;
                int qty = (int)Math.Min(sim.RemainingQuotaOf(material), sim.Shop.Gold / Math.Max(1, price));
                if (qty > 0 && sim.CanBuy(material, qty) == DomainError.None)
                    sim.Buy(material, qty);
            }

            foreach (var product in ItemIds.Products)
            {
                int move = Math.Min(sim.Shop.FreeCounterSpace, sim.Shop.WarehouseOf(product));
                int target = sim.Shop.CounterOf(product) + move;
                if (move > 0 && sim.CanSetCounter(product, target) == DomainError.None)
                    sim.SetCounter(product, target);
            }

            BotUtil.ClearOverflow(sim);
        }

        public void Settle(EconomySimulation sim) => BotUtil.ClearOverflow(sim);
    }
}
