using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace Sim.Runner.Bots
{
    /// <summary>
    /// 마진을 보고 움직이는 봇. 순서: 수리 → 연구 → 작업장 확장 → 매입 → 진열 → 과적 비우기.
    /// - 매입: 완제품 시세 ≥ 1.2 · 투입량 · 재료 시세인 재료만, 마진이 큰 것부터, 창고 빈 자리와 골드가 허락하는 만큼.
    ///   한 줄씩 초안을 세우고 바로 확정한다. 산 뒤에는 재료를 작업장에 넣을 수 있는 만큼 넣는다(<see cref="BotUtil.CraftAll"/>).
    /// - 진열: 시세가 높은 완제품부터 매대를 채운다(꽉 찼으면 더 싼 진열품을 창고로 내리고 바꾼다).
    /// - 수리: 창고가 손상됐고 골드 ≥ 수리비 2배. 연구: 가장 많이 팔린 완제품, 골드 ≥ 비용 5배.
    /// - 확장: 어제 작업장이 제한 요인이었고(창고에 못 넣은 재료가 남음) 골드 ≥ 작업장 1칸 확장비 5배. 확장은 ShopOps(Trade)에서만 한다.
    /// - 과적: 가치가 가장 낮은 것부터 버린다.
    /// 판매 누계는 정산 단계에서 영업 결과(<see cref="GameSession.Business"/>)를 읽어 쌓는다 — 다음 ShopOps가 열리면 사라지는 값이라서다.
    /// </summary>
    public sealed class GreedyBot : IBot
    {
        const double MarginThreshold = 1.2;
        const int RepairGoldFactor = 2;
        const int ResearchGoldFactor = 5;
        const int ExpandGoldFactor = 5;

        readonly RecipeBook recipes = RecipeBook.Default;
        readonly long[] soldTotals = new long[ItemIds.Count];
        bool workshopWasFull;

        public string Name => "greedy";

        public void Trade(GameSession session)
        {
            Repair(session);
            Research(session);
            ExpandWorkshop(session);
            Buy(session);
            Display(session);
            BotUtil.ClearOverflow(session);
        }

        public void Settle(GameSession session)
        {
            Absorb(session);
            BotUtil.ClearOverflow(session);
        }

        // 오늘 영업의 판매량을 누적한다(가장 잘 팔린 완제품 판단용). Settlement 단계마다 한 번 불리므로 두 번 세지 않는다.
        void Absorb(GameSession session)
        {
            var business = session.Business;
            if (business == null) return;
            foreach (var product in ItemIds.Products)
                soldTotals[(int)product] += business.SoldOf(product).Quantity;
        }

        void Repair(GameSession session)
        {
            var repair = session.Upgrades.Repair;
            if (!repair.Damaged || repair.Scheduled || !repair.CanAfford) return;
            if (session.Shop.Gold >= RepairGoldFactor * repair.Cost)
                session.RepairWarehouse();
        }

        void Research(GameSession session)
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

            var row = session.Upgrades.ResearchOf(best);
            if (session.Shop.Gold >= ResearchGoldFactor * row.NextCost && row.CanAfford)
                session.Research(best);
        }

        void ExpandWorkshop(GameSession session)
        {
            if (!workshopWasFull) return;
            var zone = session.Upgrades.ZoneOf(ExpansionZone.Workshop);
            if (!zone.CanAfford) return;
            if (session.Shop.Gold >= ExpandGoldFactor * zone.NextCost)
                session.Expand(ExpansionZone.Workshop);
        }

        void Buy(GameSession session)
        {
            var quote = session.Quote;
            var candidates = new List<(ItemId material, double margin)>();
            foreach (var material in ItemIds.Materials)
            {
                var recipe = recipes.OfMaterial(material);
                double cost = (double)recipe.InputCount * quote.RowOf(material).Price;
                if (cost <= 0) continue;
                double margin = quote.RowOf(recipe.Product).Price / cost;
                if (margin >= MarginThreshold) candidates.Add((material, margin));
            }
            candidates.Sort((a, b) =>
            {
                int byMargin = b.margin.CompareTo(a.margin);
                return byMargin != 0 ? byMargin : ((int)a.material).CompareTo((int)b.material);
            });

            foreach (var (material, _) in candidates)
            {
                var shop = session.Shop;
                int price = quote.RowOf(material).Price;
                int freeWarehouse = Math.Max(0, shop.Warehouse.EffectiveCapacity - shop.Warehouse.Used);
                long fit = freeWarehouse; // 매입은 전부 창고로 들어온다
                long affordable = shop.Gold / Math.Max(1, price);
                int qty = (int)Math.Min(Math.Min(session.Quote.RowOf(material).AvailableToBuy, fit), affordable);
                if (qty <= 0) continue;

                session.SetBuy(material, qty);
                if (!session.ConfirmBuy().Ok) session.ClearBuy();
            }

            workshopWasFull = BotUtil.CraftAll(session);
        }

        void Display(GameSession session)
        {
            var quote = session.Quote;
            var byPriceDesc = new List<ItemId>(ItemIds.Products);
            byPriceDesc.Sort((a, b) =>
            {
                int byPrice = quote.RowOf(b).Price.CompareTo(quote.RowOf(a).Price);
                return byPrice != 0 ? byPrice : ((int)a).CompareTo((int)b);
            });

            foreach (var product in byPriceDesc)
            {
                int want = session.Shop.ItemOf(product).InWarehouse;
                if (want <= 0) continue;

                int move = Math.Min(session.Shop.Counter.Free, want);
                if (move > 0 && BotUtil.TryDisplay(session, product, session.Shop.ItemOf(product).OnCounter + move))
                    want -= move;

                // 매대가 찼는데 더 비싼 물건이 창고에 있으면 가장 싼 진열품부터 내리고 바꾼다.
                for (int i = byPriceDesc.Count - 1; i >= 0 && want > 0; i--)
                {
                    var cheaper = byPriceDesc[i];
                    if (quote.RowOf(cheaper).Price >= quote.RowOf(product).Price) break;

                    int swap = Math.Min(session.Shop.ItemOf(cheaper).OnCounter, want);
                    if (swap <= 0) continue;
                    if (!BotUtil.TryDisplay(session, cheaper, session.Shop.ItemOf(cheaper).OnCounter - swap)) continue;

                    if (BotUtil.TryDisplay(session, product, session.Shop.ItemOf(product).OnCounter + swap))
                        want -= swap;
                }
            }
        }
    }
}
