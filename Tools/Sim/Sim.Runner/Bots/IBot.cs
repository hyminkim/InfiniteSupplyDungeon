using System;
using InfiniteSupplyDungeon.Domain;

namespace Sim.Runner.Bots
{
    /// <summary>
    /// 시뮬레이션을 공개 명령으로만 조작하는 플레이어 봇. 하루에 두 번 움직인다: 거래 단계(사고 진열하고 과적을 비운다)와
    /// 정산 단계(영업 중 제작으로 생긴 과적을 비운다). 각 메서드가 끝나면 창고 과적이 0이어야 다음 단계로 넘어갈 수 있다.
    /// </summary>
    public interface IBot
    {
        string Name { get; }
        void Trade(EconomySimulation sim);
        void Settle(EconomySimulation sim);
    }

    /// <summary>봇 공용 도구.</summary>
    public static class BotUtil
    {
        /// <summary>
        /// 창고 과적이 풀릴 때까지 가치가 가장 낮은 품목부터(시세 가격 기준, 동률이면 ItemId가 낮은 쪽) 버린다.
        /// 정확히 초과분만큼만 버린다.
        /// </summary>
        public static void ClearOverflow(EconomySimulation sim)
        {
            int guard = ItemIds.Count + 1;
            while (sim.Shop.Overflow > 0 && guard-- > 0)
            {
                bool found = false;
                ItemId lowest = default;
                int lowestPrice = int.MaxValue;
                foreach (ItemId item in Enum.GetValues(typeof(ItemId)))
                {
                    if (sim.Shop.WarehouseOf(item) <= 0) continue;
                    int price = sim.CurrentQuote[item].Price;
                    if (!found || price < lowestPrice)
                    {
                        found = true;
                        lowest = item;
                        lowestPrice = price;
                    }
                }
                if (!found) break;

                int qty = Math.Min(sim.Shop.Overflow, sim.Shop.WarehouseOf(lowest));
                sim.Discard(lowest, qty);
            }

            if (sim.Shop.Overflow > 0)
                throw new InvalidOperationException("The bot could not clear the warehouse overflow.");
        }
    }
}
