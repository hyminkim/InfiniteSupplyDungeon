using System;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace Sim.Runner.Bots
{
    /// <summary>
    /// "잘 하는 사람"을 흉내 내는 봇. GameSession의 스냅샷과 명령만 쓴다(플레이어에게 보이는 정보뿐).
    /// 거래 단계 순서: 과적 비우기 → 수리 → 진열 → 매입 → 연구 → 확장(매대·작업장) → 과적 비우기.
    ///
    /// - 수리: 창고가 손상됐고 골드 ≥ 수리비 2배.
    /// - 진열(티어 순서): 식량 → 철검/갑옷을 한 개씩 번갈아 → 포션, 창고 재고로 매대를 채운다. 이미 매대에 있는 것도 우선순위대로 다시 정한다.
    ///   ★ 매입보다 먼저 한다 — 매입은 창고 여유를 끝까지 쓰므로, 뒤로 미루면 매대 → 창고로 내리는 진열 변경이 창고가 가득 차서 거절된다.
    /// - 매입: 식재료 → 철광석·가죽 → 약초 순. 완제품 시세 ≥ 1.1 · 투입량 · 재료 시세일 때만, 유지비 3일치를 남기고,
    ///   작업장 빈 자리 + 창고 여유를 넘기지 않게(과적을 만들지 않게). 한 줄씩 확정한다(적용 순서가 작업장/창고 배분을 바꾼다).
    /// - 연구: 철검·갑옷을 번갈아, 골드 ≥ 다음 비용 3배 + 유지비 3일치일 때.
    /// - 확장: 진열 뒤에도 매대가 가득이고 골드 ≥ 비용 4배면 매대 한 단계, 매입 뒤에도 작업장이 가득이고 골드 ≥ 비용 4배면 작업장 한 단계.
    /// - 정산 단계: 과적이 있으면 시세가 낮은 것부터 버린다. 유지비는 어제 정산 보고서에서 읽는다(처음에는 추정치).
    /// </summary>
    public sealed class SmartBot : IBot
    {
        const int RepairGoldFactor = 2;
        const double MarginThreshold = 1.1;
        const int ReserveDays = 3;
        const int ResearchGoldFactor = 3;
        const int ExpandGoldFactor = 4;
        const long InitialUpkeepEstimate = 100;

        static readonly ItemId[] BuyPriority = { ItemId.Foodstuff, ItemId.IronOre, ItemId.Leather, ItemId.Herb };
        static readonly ItemId[] ResearchCycle = { ItemId.IronSword, ItemId.LeatherArmor };

        readonly RecipeBook recipes = RecipeBook.Default;
        long upkeepEstimate = InitialUpkeepEstimate;
        int researchTurn;

        public string Name => "smart";

        public void Trade(GameSession session)
        {
            BotUtil.ClearOverflow(session);
            Repair(session);
            bool counterFull = Display(session);
            bool workshopFull = Buy(session);
            Research(session);

            if (counterFull && ExpandIfRich(session, ExpansionZone.Counter))
                Display(session); // 새로 생긴 매대 자리를 바로 채운다.
            if (workshopFull) ExpandIfRich(session, ExpansionZone.Workshop);

            BotUtil.ClearOverflow(session);
        }

        public void Settle(GameSession session)
        {
            var settlement = session.Settlement;
            if (settlement != null && settlement.UpkeepPaid + settlement.UpkeepUnpaid > 0)
                upkeepEstimate = settlement.UpkeepPaid + settlement.UpkeepUnpaid;
            BotUtil.ClearOverflow(session);
        }

        long Reserve => ReserveDays * upkeepEstimate;

        void Repair(GameSession session)
        {
            var repair = session.Upgrades.Repair;
            if (!repair.Damaged || repair.Scheduled || !repair.CanAfford) return;
            if (session.Shop.Gold >= RepairGoldFactor * repair.Cost)
                session.RepairWarehouse();
        }

        // 매입. 반환: 작업장이 (사고 난 뒤에도) 가득 찼는가.
        bool Buy(GameSession session)
        {
            var quote = session.Quote;
            foreach (var material in BuyPriority)
            {
                var recipe = recipes.OfMaterial(material);
                var row = quote.RowOf(material);
                if (row.Price < 1) continue;
                if (quote.RowOf(recipe.Product).Price < MarginThreshold * recipe.InputCount * row.Price) continue;

                var shop = session.Shop;
                int freeWarehouse = Math.Max(0, shop.Warehouse.EffectiveCapacity - shop.Warehouse.Used);
                long fit = (long)shop.Workshop.Free + freeWarehouse;
                long affordable = Math.Max(0L, shop.Gold - Reserve) / row.Price;
                int qty = (int)Math.Min(Math.Min(row.AvailableToBuy, fit), affordable);
                if (qty <= 0) continue;

                session.SetBuy(material, qty);
                if (!session.ConfirmBuy().Ok) session.ClearBuy();
            }
            return session.Shop.Workshop.Free == 0;
        }

        // 진열. 반환: 진열 뒤에도 매대가 가득 찼는가.
        bool Display(GameSession session)
        {
            var shop = session.Shop;
            var target = new int[ItemIds.Count];
            var stock = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products)
            {
                var item = shop.ItemOf(product);
                stock[(int)product] = item.OnCounter + item.InWarehouse;
            }

            int free = shop.Counter.Capacity;
            Take(ItemId.Rations, target, stock, ref free, int.MaxValue);

            // 철검·갑옷은 한 개씩 번갈아(라운드 로빈).
            while (free > 0 && (target[(int)ItemId.IronSword] < stock[(int)ItemId.IronSword] || target[(int)ItemId.LeatherArmor] < stock[(int)ItemId.LeatherArmor]))
            {
                Take(ItemId.IronSword, target, stock, ref free, 1);
                Take(ItemId.LeatherArmor, target, stock, ref free, 1);
            }

            Take(ItemId.Potion, target, stock, ref free, int.MaxValue);

            bool changed = false;
            foreach (var product in ItemIds.Products)
                if (target[(int)product] != shop.ItemOf(product).OnCounter) changed = true;

            if (changed)
            {
                // 전부 0으로 비운 뒤 목표를 채운다 — 초안이 다른 줄의 몫에 걸려 잘리는 일이 없다.
                foreach (var product in ItemIds.Products) session.SetDisplay(product, 0);
                foreach (var product in ItemIds.Products) session.SetDisplay(product, target[(int)product]);
                if (!session.ConfirmDisplay().Ok) session.ClearDisplay();
            }

            return session.Shop.Counter.Free == 0;
        }

        static void Take(ItemId product, int[] target, int[] stock, ref int free, int limit)
        {
            int n = Math.Min(Math.Min(limit, free), stock[(int)product] - target[(int)product]);
            if (n <= 0) return;
            target[(int)product] += n;
            free -= n;
        }

        void Research(GameSession session)
        {
            for (int guard = 0; guard < 8; guard++)
            {
                var product = ResearchCycle[researchTurn % ResearchCycle.Length];
                var row = session.Upgrades.ResearchOf(product);
                if (!row.CanAfford || session.Shop.Gold < ResearchGoldFactor * row.NextCost + Reserve) return;
                if (!session.Research(product).Ok) return;
                researchTurn++;
            }
        }

        bool ExpandIfRich(GameSession session, ExpansionZone zone)
        {
            var upgrade = session.Upgrades.ZoneOf(zone);
            if (!upgrade.CanAfford || session.Shop.Gold < ExpandGoldFactor * upgrade.NextCost) return false;
            return session.Expand(zone).Ok;
        }
    }
}
