using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace Sim.Runner.Bots
{
    /// <summary>
    /// 마진을 따져 움직이는 "능숙한 플레이어" 봇. GameSession의 스냅샷과 명령만 쓴다.
    /// 하루 사이에 품목별로 기억하는 것: lastSold(어제 영업의 플레이어 판매량, 정산 단계에서 Business 보고서로 읽음),
    /// lastDisplayed(어제 확정한 매대 수량).
    ///
    /// 거래 단계 순서: 과적 비우기 → 수리 → 품목별 단위 마진·예상 수요 → 진열(마진 순) → 매입(마진 순, 작업장 빈 자리 안에서) →
    /// 연구(가장 많이 번 완제품 하나) → 확장(하루 한 번) → 영업 개시는 러너가 부른다.
    /// 정산 단계: 어제 판매·유지비를 기록하고 과적을 비운다.
    /// </summary>
    public sealed class TraderBot : IBot
    {
        const long InitialUpkeep = 100;
        const int ReserveDays = 5;
        const int FirstDayDemand = 10;
        const int ResearchGoldFactor = 3;
        const int ExpandGoldFactor = 4;
        const long ExpandMinGold = 8000;

        readonly RecipeBook recipes = RecipeBook.Default;

        readonly int[] lastSold = new int[ItemIds.Count];
        readonly int[] lastDisplayed = new int[ItemIds.Count];
        bool hasHistory;
        long upkeep = InitialUpkeep;
        bool workshopLimitedYesterday;

        public string Name => "trader";

        long Reserve => ReserveDays * upkeep;

        public void Trade(GameSession session)
        {
            BotUtil.ClearOverflow(session);
            Repair(session);

            var quote = session.Quote;
            var margin = new long[ItemIds.Count];
            var demand = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products)
            {
                var recipe = recipes.OfProduct(product);
                margin[(int)product] = quote.RowOf(product).Price - (long)recipe.InputCount * quote.RowOf(recipe.Material).Price;
                demand[(int)product] = ExpectedDemand(product);
            }

            // 어제 매대가 다 팔린 품목 수(확장 판단용). 오늘의 진열량을 기록하기 전에 센다.
            int soldOutYesterday = 0;
            foreach (var product in ItemIds.Products)
                if (SoldOut(product)) soldOutYesterday++;

            var rank = Rank(margin);
            Display(session, rank, demand);
            foreach (var product in ItemIds.Products)
                lastDisplayed[(int)product] = session.Shop.ItemOf(product).OnCounter;

            bool workshopLimited = Buy(session, rank, margin, demand);

            Research(session);
            Expand(session, soldOutYesterday, workshopLimitedYesterday);
            workshopLimitedYesterday = workshopLimited;
        }

        public void Settle(GameSession session)
        {
            var business = session.Business;
            if (business != null)
            {
                foreach (var product in ItemIds.Products)
                    lastSold[(int)product] = business.SoldOf(product).Quantity;
                hasHistory = true;
            }

            var settlement = session.Settlement;
            if (settlement != null && settlement.UpkeepPaid + settlement.UpkeepUnpaid > 0)
                upkeep = settlement.UpkeepPaid + settlement.UpkeepUnpaid;

            BotUtil.ClearOverflow(session);
        }

        // ── 판단 ────────────────────────────────────────────────

        bool SoldOut(ItemId product)
        {
            int i = (int)product;
            return lastDisplayed[i] > 0 && lastSold[i] == lastDisplayed[i];
        }

        int ExpectedDemand(ItemId product)
        {
            if (!hasHistory) return FirstDayDemand;
            int sold = lastSold[(int)product];
            if (SoldOut(product)) return (int)Math.Ceiling(sold * 1.5) + 2; // 다 팔렸다: 키운다.
            return sold + 2;                                                // 남았다: 팔린 것보다 조금만 위로.
        }

        // 마진이 양수인 품목을 마진 내림차순으로, 그 뒤에 나머지를 마진 내림차순으로(동률이면 ItemId 순).
        static List<ItemId> Rank(long[] margin)
        {
            var list = new List<ItemId>(ItemIds.Products);
            list.Sort((a, b) =>
            {
                bool pa = margin[(int)a] > 0, pb = margin[(int)b] > 0;
                if (pa != pb) return pa ? -1 : 1;
                int c = margin[(int)b].CompareTo(margin[(int)a]);
                return c != 0 ? c : ((int)a).CompareTo((int)b);
            });
            return list;
        }

        // ── 수리 ────────────────────────────────────────────────

        void Repair(GameSession session)
        {
            var repair = session.Upgrades.Repair;
            if (!repair.Damaged || repair.Scheduled || !repair.CanAfford) return;
            if (session.Shop.Gold >= repair.Cost + Reserve)
                session.RepairWarehouse();
        }

        // ── 진열 ────────────────────────────────────────────────

        void Display(GameSession session, List<ItemId> rank, int[] demand)
        {
            var shop = session.Shop;
            var target = new int[ItemIds.Count];
            var available = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products)
            {
                var row = shop.ItemOf(product);
                available[(int)product] = row.OnCounter + row.InWarehouse;
            }

            int free = shop.Counter.Capacity;
            foreach (var product in rank) // 마진 순으로 예상 수요만큼.
            {
                int n = Math.Min(free, Math.Min(demand[(int)product], available[(int)product]));
                if (n <= 0) continue;
                target[(int)product] += n;
                free -= n;
            }
            foreach (var product in rank) // 남은 자리는 재고가 남은 마진 최고 품목부터.
            {
                if (free <= 0) break;
                int n = Math.Min(free, available[(int)product] - target[(int)product]);
                if (n <= 0) continue;
                target[(int)product] += n;
                free -= n;
            }

            bool changed = false;
            foreach (var product in ItemIds.Products)
                if (target[(int)product] != shop.ItemOf(product).OnCounter) changed = true;
            if (!changed) return;

            // 전부 0으로 비운 뒤 목표를 채운다 — 초안이 다른 줄의 몫에 걸려 잘리는 일이 없다.
            foreach (var product in ItemIds.Products) session.SetDisplay(product, 0);
            foreach (var product in rank) session.SetDisplay(product, target[(int)product]);
            if (session.ConfirmDisplay().Ok) return;
            session.ClearDisplay();

            // 거절되면 한 품목씩: 줄이는 쪽을 먼저, 늘리는 쪽을 나중에.
            foreach (var product in rank)
                if (target[(int)product] < session.Shop.ItemOf(product).OnCounter)
                    BotUtil.TryDisplay(session, product, target[(int)product]);
            foreach (var product in rank)
                if (target[(int)product] > session.Shop.ItemOf(product).OnCounter)
                    BotUtil.TryDisplay(session, product, target[(int)product]);
        }

        // ── 매입 ────────────────────────────────────────────────

        // 반환: 작업장 자리가 모자라 사고 싶은 만큼 못 샀는가.
        bool Buy(GameSession session, List<ItemId> rank, long[] margin, int[] demand)
        {
            var quote = session.Quote;
            var shop = session.Shop;
            long gold = shop.Gold;
            int workshopFree = shop.Workshop.Free;
            bool limitedByWorkshop = false;
            var plan = new List<KeyValuePair<ItemId, int>>();

            foreach (var product in rank)
            {
                if (margin[(int)product] <= 0) continue;
                var recipe = recipes.OfProduct(product);
                var row = quote.RowOf(recipe.Material);
                if (row.Price < 1) continue;

                var stock = shop.ItemOf(product);
                var mat = shop.ItemOf(recipe.Material);
                int wantProducts = Math.Max(0, demand[(int)product] - (stock.InWarehouse + stock.OnCounter));
                // 이미 쥔 재료(작업장·창고의 남은 것)는 곧 그만큼의 완제품이 되므로 뺀다.
                long wantUnits = Math.Max(0L, (long)wantProducts * recipe.InputCount - (mat.InWorkshop + mat.InWarehouse));
                if (wantUnits <= 0) continue;

                long affordable = Math.Max(0L, gold - Reserve) / row.Price;
                long withoutWorkshopCap = Math.Min(wantUnits, Math.Min(row.AvailableToBuy, affordable));
                long qty = Math.Min(withoutWorkshopCap, workshopFree);
                if (qty < withoutWorkshopCap) limitedByWorkshop = true;
                if (qty <= 0) continue;

                plan.Add(new KeyValuePair<ItemId, int>(recipe.Material, (int)qty));
                gold -= qty * row.Price;
                workshopFree -= (int)qty;
            }

            foreach (var p in plan) session.SetBuy(p.Key, p.Value);
            if (plan.Count > 0 && !session.ConfirmBuy().Ok)
            {
                session.ClearBuy();
                foreach (var p in plan) // 한 재료씩.
                {
                    session.SetBuy(p.Key, p.Value);
                    if (!session.ConfirmBuy().Ok) session.ClearBuy();
                }
            }
            return limitedByWorkshop;
        }

        // ── 연구 ────────────────────────────────────────────────

        void Research(GameSession session)
        {
            var quote = session.Quote;
            bool found = false;
            ItemId best = default;
            long bestScore = 0;
            foreach (var product in ItemIds.Products)
            {
                long score = (long)lastSold[(int)product] * quote.RowOf(product).Price;
                if (score > bestScore) { bestScore = score; best = product; found = true; }
            }
            if (!found) return; // 팔린 게 없으면 연구할 이유가 없다.

            var row = session.Upgrades.ResearchOf(best);
            if (!row.CanAfford || session.Shop.Gold < ResearchGoldFactor * row.NextCost + Reserve) return;
            session.Research(best);
        }

        // ── 확장 ────────────────────────────────────────────────

        void Expand(GameSession session, int soldOutYesterday, bool workshopLimited)
        {
            if (session.Shop.Gold < ExpandMinGold) return;

            if (soldOutYesterday >= 2 && TryExpand(session, ExpansionZone.Counter)) return;
            if (workshopLimited) TryExpand(session, ExpansionZone.Workshop);
        }

        bool TryExpand(GameSession session, ExpansionZone zone)
        {
            var upgrade = session.Upgrades.ZoneOf(zone);
            if (!upgrade.CanAfford || session.Shop.Gold < ExpandGoldFactor * upgrade.NextCost + Reserve) return false;
            return session.Expand(zone).Ok;
        }
    }
}
