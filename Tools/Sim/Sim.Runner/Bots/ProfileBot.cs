using System;
using System.Collections.Generic;
using System.Linq;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace Sim.Runner.Bots
{
    /// <summary>
    /// 실제 플레이 기록에서 뽑은 일 템플릿(<see cref="Profile"/>)을 흉내 내는 봇. 매 거래 단계마다 같은 날짜 구간의 템플릿 중
    /// 골드/유지비 배수가 가장 가까운 k=5개에서 하나를 봇 전용 난수로 뽑아, 그 비율을 오늘 상태에 적용한다.
    /// 순서: 과적 비우기 → 수리 → 연구 → 진열 → 매입 → 제작 → 과적 비우기. GameSession의 스냅샷과 명령만 쓴다.
    /// </summary>
    public sealed class ProfileBot : IBot
    {
        const int NearestK = 5;
        const long InitialUpkeepEstimate = 100;

        readonly Profile profile;
        readonly Random rng;
        readonly RecipeBook recipes = RecipeBook.Default;
        long upkeepEstimate = InitialUpkeepEstimate;

        public string Name => "profile";

        public ProfileBot(Profile profile, int seed)
        {
            this.profile = profile ?? throw new ArgumentNullException(nameof(profile));
            if (profile.Templates.Count == 0) throw new ArgumentException("profile has no templates", nameof(profile));
            rng = new Random(seed);
        }

        public void Trade(GameSession session)
        {
            BotUtil.ClearOverflow(session);

            long startGold = session.Shop.Gold;
            var quote = session.Quote;
            var t = Pick(session.Day, startGold, quote, null);

            Repair(session, quote, startGold);
            Research(session, t);
            Display(session, t);
            Buy(session, t);
            Craft(session, t);

            BotUtil.ClearOverflow(session);
        }

        public void Settle(GameSession session)
        {
            var settlement = session.Settlement;
            if (settlement != null && settlement.UpkeepPaid + settlement.UpkeepUnpaid > 0)
                upkeepEstimate = settlement.UpkeepPaid + settlement.UpkeepUnpaid;
            BotUtil.ClearOverflow(session);
        }

        const double Eps = 0.05;
        const double GoldWeight = 3.0;
        static double LogDist(double a, double b) => Math.Abs(Math.Log((a + Eps) / (b + Eps)));

        // 같은 날짜 구간(없으면 가장 가까운 구간)에서 filter를 만족하는 템플릿 중, 골드/유지비 배수와 가공 마진이 오늘과 가까운 5개에서 하나.
        // 없으면 null.
        DayTemplate Pick(int day, long gold, QuoteBoard quote, Func<DayTemplate, bool> filter)
        {
            int bucket = ProfileBuilder.DayBucketOf(day);
            List<DayTemplate> pool = null;
            for (int offset = 0; offset < 3 && pool == null; offset++)
            {
                foreach (int b in new[] { bucket - offset, bucket + offset })
                {
                    if (b < 0 || b > 2) continue;
                    var found = profile.Templates.Where(x => x.DayBucket == b && (filter == null || filter(x))).ToList();
                    if (found.Count > 0) { pool = found; break; }
                }
            }
            if (pool == null) return null;

            double ratio = (double)gold / Math.Max(1, upkeepEstimate);
            var margins = new Dictionary<ItemId, double>();
            foreach (var material in ShopCatalog.CraftMaterials)
            {
                var recipe = recipes.OfMaterial(material);
                double cost = (double)recipe.InputCount * quote.RowOf(material).Price;
                margins[material] = cost > 0 ? quote.RowOf(recipe.Product).Price * (double)recipe.OutputCount / cost : 0;
            }

            double Distance(DayTemplate x)
            {
                double d = GoldWeight * LogDist(x.GoldUpkeep, ratio);
                foreach (var material in ShopCatalog.CraftMaterials)
                    d += LogDist(x.Margin.TryGetValue(material, out var mg) ? mg : 0, margins[material]);
                return d;
            }

            var nearest = pool.Select((x, i) => (x, i, d: Distance(x)))
                .OrderBy(e => e.d).ThenBy(e => e.i).Take(NearestK).ToList();
            return nearest[rng.Next(nearest.Count)].x;
        }

        // 수리: 창고가 손상된 아침에는 "손상된 아침" 템플릿 안에서만 뽑아 그 템플릿의 수리 여부를 따른다(없으면 수리하지 않는다).
        void Repair(GameSession session, QuoteBoard quote, long gold)
        {
            var repair = session.Upgrades.Repair;
            if (!repair.Damaged || !repair.CanAfford) return;
            // 손상된 아침 템플릿 중 "골드 ÷ 수리비"가 오늘과 가장 가까운 5개에서 하나(날짜 구간·마진은 보지 않는다 — 수리 여부는 여유 골드가 가른다).
            var pool = profile.Templates.Where(x => x.Damaged).ToList();
            if (pool.Count == 0) return;
            double ratio = (double)gold / Math.Max(1, repair.Cost);
            var nearest = pool.Select((x, i) => (x, i, d: LogDist(x.GoldRepair, ratio)))
                .OrderBy(e => e.d).ThenBy(e => e.i).Take(NearestK).ToList();
            if (nearest[rng.Next(nearest.Count)].x.Repaired) session.RepairWarehouse();
        }

        static void Research(GameSession session, DayTemplate t)
        {
            foreach (string code in t.Research)
            {
                foreach (var id in ResearchIds.All)
                    if (ResearchIds.Code(id) == code && session.CanResearch(id).Ok)
                        session.Research(id);
            }
        }

        static void Display(GameSession session, DayTemplate t)
        {
            var shop = session.Shop;
            var target = new Dictionary<ItemId, int>();
            bool changed = false;
            foreach (var product in ItemIds.Products)
            {
                var row = shop.ItemOf(product);
                int stock = row.InWarehouse + row.OnCounter;
                int want = (int)Math.Round(t.Display(product) * stock, MidpointRounding.AwayFromZero);
                target[product] = want;
                if (want != row.OnCounter) changed = true;
            }
            if (!changed) return;

            // 전부 0으로 비운 뒤 목표를 채운다 — 초안이 다른 줄의 몫에 걸려 잘리는 일이 없다(SmartBot과 같은 방식).
            foreach (var product in ItemIds.Products) session.SetDisplay(product, 0);
            foreach (var product in ItemIds.Products) session.SetDisplay(product, target[product]);
            if (!session.ConfirmDisplay().Ok) session.ClearDisplay();
        }

        // 기록된 매입 단계를 순서대로 재생한다: 그 순간 살 수 있는 최대치(공급·창고 빈 자리·골드 중 최소)의 fill 비율만큼.
        static void Buy(GameSession session, DayTemplate t)
        {
            foreach (var step in t.Buys)
            {
                var row = session.Quote.RowOf(step.Material);
                if (row.Price < 1) continue;
                var shop = session.Shop;
                long free = Math.Max(0, shop.Warehouse.EffectiveCapacity - shop.Warehouse.Used);
                long max = Math.Min(Math.Min(row.AvailableToBuy, free), shop.Gold / row.Price);
                long qty = (long)Math.Floor(step.Fill * max);
                if (qty <= 0) continue;

                session.SetBuy(step.Material, (int)qty);
                if (!session.ConfirmBuy().Ok) session.ClearBuy();
            }
        }

        void Craft(GameSession session, DayTemplate t)
        {
            int total = 0;
            foreach (var material in ShopCatalog.CraftMaterials)
            {
                int input = recipes.OfMaterial(material).InputCount;
                int stock = session.Shop.ItemOf(material).InWarehouse;
                int qty = (int)Math.Floor(t.Craft(material) * stock);
                qty -= qty % input;
                if (qty <= 0) continue;
                session.SetCraft(material, qty);
                total += qty;
            }

            if (total > 0)
            {
                if (!session.ConfirmCraft().Ok) session.ClearCraft();
            }
            else session.ClearCraft();
        }
    }
}
