using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    // 스냅샷 읽기. 읽을 때마다 새 불변 객체를 만든다(값은 복사본이고 Domain 객체를 품지 않는다) — 이전에 받은 스냅샷은
    // 뒤이은 명령·전이가 있어도 바뀌지 않는다. 8품목·몇 줄 규모라 캐시할 만큼 비싸지 않다.
    //
    // 스냅샷에 넣는 것은 기획서가 플레이어에게 보여 주기로 한 정보뿐이다(§4.2-5, §6). 그 밖의 값(위험도·모험가·경쟁 상점·확률)은
    // 이 파일의 어느 타입에도 없고 <see cref="Debug"/>에만 있다.
    public sealed partial class GameSession
    {
        /// <summary>아침 보고(2일차 아침부터 다음 밤이 끝날 때까지). 1일차에는 null.</summary>
        public MorningReport Morning => morning;

        /// <summary>오늘의 시세표. 밤 동안은 그날 영업에 쓰인 시세를 그대로 보여 준다.</summary>
        public QuoteBoard Quote => phase == GamePhase.Night ? frozenQuote : BuildQuote();

        /// <summary>시세표 기록(0 = 오늘, 1 = 어제, 2 = 그제; 최대 3일). 밤 동안은 밤이 오기 전 기록 그대로다.</summary>
        public QuoteHistory QuoteHistory => new QuoteHistory(Array.AsReadOnly(quoteHistory.ToArray()));

        /// <summary>소문 게시판(오래된 날 → 최근 날). 항상 있고 1일차에는 비어 있다. 밤 동안은 아직 공개되지 않은 날을 담지 않는다.</summary>
        public RumourBoard RumourBoard => BuildRumourBoard();

        /// <summary>플레이어 상점. 밤 동안은 밤이 오기 전 모습이다(습격 결과는 다음 아침에 공개).</summary>
        public ShopSnapshot Shop => phase == GamePhase.Night ? frozenShop : BuildShop();

        /// <summary>매입 초안 미리보기. ShopOps 단계에서만 있고 그 밖에는 null.</summary>
        public BuyPreview BuyDraft => phase == GamePhase.ShopOps ? BuildBuyPreview() : null;

        /// <summary>제작(작업장 투입) 초안 미리보기. ShopOps 단계에서만 있고 그 밖에는 null.</summary>
        public CraftPreview CraftDraft => phase == GamePhase.ShopOps ? BuildCraftPreview() : null;

        /// <summary>진열 초안 미리보기. ShopOps와 Settlement 단계에서만 있고 그 밖에는 null.</summary>
        public DisplayPreview DisplayDraft => InDisplayPhase ? BuildDisplayPreview() : null;

        /// <summary>영업 결과. 첫 영업 개시 뒤부터 다음 ShopOps 시작 전까지, 그 밖에는 null.</summary>
        public BusinessReport Business => business;

        /// <summary>일일 결산. Settlement 단계에서만 있고 그 밖에는 null.</summary>
        public SettlementReport Settlement => phase == GamePhase.Settlement ? BuildSettlementReport() : null;

        /// <summary>밤 전투 연출. Night 단계에서만 있고 그 밖에는 null.</summary>
        public NightReport Night => phase == GamePhase.Night ? night : null;

        /// <summary>업그레이드 보드. 밤 동안은 밤이 오기 전 모습이다.</summary>
        public UpgradeBoard Upgrades => phase == GamePhase.Night ? frozenUpgrades : BuildUpgrades();

        /// <summary>★ 개발·밸런싱 전용(<see cref="DebugSnapshot"/>). 출시 UI는 읽지 않는다.</summary>
        public DebugSnapshot Debug => BuildDebug();

        // ── 빌더 ─────────────────────────────────────────────────

        QuoteBoard BuildQuote()
        {
            var quote = sim.CurrentQuote;
            var rows = new QuoteRow[ItemIds.Materials.Length + ItemIds.Products.Length];
            int i = 0;
            foreach (var material in ItemIds.Materials)
                rows[i++] = new QuoteRow(material, true, quote[material].Price, quote[material].Delta, sim.RemainingQuotaOf(material));
            foreach (var product in ItemIds.Products)
                rows[i++] = new QuoteRow(product, false, quote[product].Price, quote[product].Delta, 0);
            return new QuoteBoard(quote.Day, Array.AsReadOnly(rows));
        }

        ShopSnapshot BuildShop()
        {
            var shop = sim.Shop;
            var warehouse = new WarehouseView(shop.WarehouseUsed, shop.EffectiveWarehouseCapacity, shop.WarehouseBaseCapacity,
                shop.WarehouseDamaged, shop.RepairScheduled, shop.RepairCost, shop.Overflow);

            var rows = new ShopItemRow[ItemIds.Materials.Length + ItemIds.Products.Length];
            int i = 0;
            foreach (var material in ItemIds.Materials)
                rows[i++] = new ShopItemRow(material, shop.WarehouseOf(material), 0, shop.WorkshopOf(material), AverageCostOf(material));
            foreach (var product in ItemIds.Products)
                rows[i++] = new ShopItemRow(product, shop.WarehouseOf(product), shop.CounterOf(product), 0, AverageCostOf(product));

            return new ShopSnapshot(shop.Gold, warehouse,
                new SpaceView(shop.CounterUsed, shop.CounterCapacity),
                new SpaceView(shop.WorkshopUsed, shop.CraftCapacity),
                Array.AsReadOnly(rows));
        }

        int AverageCostOf(ItemId item) => (int)Math.Round(averageCost[(int)item], MidpointRounding.AwayFromZero);

        RumourBoard BuildRumourBoard()
        {
            // 가장 최근 날의 소문만 IsNew다(저장은 원본 그대로 두고 읽을 때 표시를 붙인다).
            var days = new RumourDay[rumourDays.Count];
            for (int i = 0; i < days.Length; i++)
            {
                bool isNew = i == days.Length - 1;
                var rumours = new RumourView[rumourDays[i].Rumours.Count];
                for (int k = 0; k < rumours.Length; k++)
                {
                    var r = rumourDays[i].Rumours[k];
                    rumours[k] = new RumourView(r.Source, r.PhraseId, isNew);
                }
                days[i] = new RumourDay(rumourDays[i].Day, Array.AsReadOnly(rumours), rumourDays[i].RaidOccurred);
            }
            return new RumourBoard(Array.AsReadOnly(days));
        }

        BuyPreview BuildBuyPreview()
        {
            var shop = sim.Shop;
            var lines = new BuyLine[ItemIds.Materials.Length];
            long totalCost = 0;
            int totalUnits = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                var material = ItemIds.Materials[i];
                int price = PriceOf(material);
                int quantity = buyDraft[(int)material];
                long cost = (long)quantity * price;
                lines[i] = new BuyLine(material, price, sim.RemainingQuotaOf(material), quantity, BuyMax(material), cost,
                    purchaseQuantityByMaterial[(int)material]);
                totalCost += cost;
                totalUnits += quantity;
            }

            return new BuyPreview(Array.AsReadOnly(lines), totalCost, totalUnits,
                shop.WarehouseUsed + totalUnits, shop.EffectiveWarehouseCapacity, shop.Gold - totalCost, ValidateBuyDraft());
        }

        CraftPreview BuildCraftPreview()
        {
            var shop = sim.Shop;
            var lines = new List<CraftLine>();
            int draftTotal = 0;
            foreach (var material in ItemIds.Materials)
            {
                if (!sim.Recipes.HasRecipeFor(material)) continue;

                var recipe = sim.Recipes.OfMaterial(material);
                int quantity = craftDraft[(int)material];
                draftTotal += quantity / recipe.InputCount; // 작업장 자리는 가공 횟수 단위
                lines.Add(new CraftLine(material, recipe.Product, recipe.InputCount, shop.WarehouseOf(material), shop.WorkshopOf(material),
                    quantity, CraftMax(material), quantity / recipe.InputCount));
            }
            return new CraftPreview(lines.AsReadOnly(), shop.WorkshopUsed + draftTotal, shop.CraftCapacity, ValidateCraftDraft());
        }

        DisplayPreview BuildDisplayPreview()
        {
            var lines = new DisplayLine[ItemIds.Products.Length];
            int counterUsedAfter = 0;
            long revenue = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                var product = ItemIds.Products[i];
                int price = PriceOf(product);
                int target = displayDraft[(int)product];
                long expected = (long)target * price;
                lines[i] = new DisplayLine(product, price, sim.Shop.WarehouseOf(product), sim.Shop.CounterOf(product),
                    target, DisplayMax(product), expected, DisplayMin(product));
                counterUsedAfter += target;
                revenue += expected;
            }
            return new DisplayPreview(Array.AsReadOnly(lines), counterUsedAfter, sim.Shop.CounterCapacity, revenue, ValidateDisplayDraft());
        }

        BusinessReport BuildBusinessReport(BusinessResult result, DailyQuote quoteToday, int customerCount)
        {
            var rows = new SoldRow[ItemIds.Products.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                var product = ItemIds.Products[i];
                int quantity = result.Purchase.PlayerSold[product];
                rows[i] = new SoldRow(product, quantity, (long)quantity * quoteToday[product].Price);
            }
            return new BusinessReport(Array.AsReadOnly(rows), result.Purchase.PlayerRevenue, customerCount);
        }

        SettlementReport BuildSettlementReport()
        {
            var result = sim.LastBusiness;
            var crafted = new List<CraftedRow>();
            foreach (var product in ItemIds.Products)
            {
                int quantity = result.Craft.Crafted[product];
                if (quantity > 0) crafted.Add(new CraftedRow(product, quantity));
            }

            var purchases = new CostRow[ItemIds.Materials.Length];
            for (int i = 0; i < purchases.Length; i++)
            {
                var material = ItemIds.Materials[i];
                purchases[i] = new CostRow(material, purchaseQuantityByMaterial[(int)material], purchaseCostByMaterial[(int)material]);
            }

            long revenue = result.Purchase.PlayerRevenue;
            long purchaseCost = PurchaseCostToday;
            long netProfit = revenue - purchaseCost - result.UpkeepPaid - otherCostToday; // ★ 매입·유지비·연구/확장/수리비를 모두 뺀다.
            return new SettlementReport(sim.Day, revenue, purchaseCost, result.UpkeepPaid, result.UpkeepUnpaid, netProfit,
                sim.Shop.Gold, crafted.AsReadOnly(), sim.Shop.Overflow, business.PlayerSold, Array.AsReadOnly(purchases), otherCostToday);
        }

        NightReport BuildNightReport(NightResult result)
        {
            var log = result.Combat.Log.Rounds;
            var rounds = new CombatRoundView[log.Count];
            for (int i = 0; i < rounds.Length; i++)
            {
                var r = log[i];
                rounds[i] = new CombatRoundView(r.Round, r.AdventurerDamage, r.MonsterDamage, r.AdventurerHp, r.MonsterHp, r.PotionUsed);
            }
            return new NightReport(result.Day, result.Combat.Grade, Array.AsReadOnly(rounds));
        }

        // 밤이 끝난 직후(sim이 이미 다음 날 아침이다)에 만든다. 어제 소문은 지금 공개돼 있는 아침 보고에서 가져온다.
        MorningReport BuildMorningReport(NightResult result)
        {
            var previous = new List<RumourView>();
            if (morning != null)
                foreach (var rumour in morning.Rumours)
                    previous.Add(new RumourView(rumour.Source, rumour.PhraseId, false));

            var today = new List<RumourView>();
            foreach (var rumour in result.Rumours)
                today.Add(new RumourView(rumour.Source, rumour.PhraseId, true));

            var losses = new List<ItemAmount>();
            foreach (var material in ItemIds.Materials)
                if (result.Raid.Looted[material] > 0) losses.Add(new ItemAmount(material, result.Raid.Looted[material]));
            foreach (var product in ItemIds.Products)
                if (result.Raid.Looted[product] > 0) losses.Add(new ItemAmount(product, result.Raid.Looted[product]));
            var raid = new RaidReport(result.Combat.RaidTriggered, losses.AsReadOnly(), result.Raid.TotalLooted, result.Raid.NewlyDamaged);

            return new MorningReport(sim.Day, result.Combat.Grade, raid, today.AsReadOnly(), previous.AsReadOnly(),
                business != null ? business.TotalRevenue : 0);
        }

        UpgradeBoard BuildUpgrades()
        {
            var shop = sim.Shop;
            var zones = new List<ZoneUpgrade>();
            foreach (ExpansionZone zone in Enum.GetValues(typeof(ExpansionZone)))
            {
                int step = sim.Parameters.ExpansionCosts.StepOf(zone);
                long cost = sim.QuoteExpansion(zone, step);
                zones.Add(new ZoneUpgrade(zone, shop.CapacityOf(zone), step, cost, cost <= shop.Gold));
            }

            var research = new ResearchRow[ItemIds.Products.Length];
            for (int i = 0; i < research.Length; i++)
            {
                var product = ItemIds.Products[i];
                long cost = sim.Research.CostOfNext(product, sim.Parameters);
                research[i] = new ResearchRow(product, sim.Research.Level(product), cost, cost <= shop.Gold);
            }

            var repair = new RepairRow(shop.WarehouseDamaged, shop.RepairScheduled, shop.RepairCost, shop.RepairCost <= shop.Gold);
            return new UpgradeBoard(zones.AsReadOnly(), Array.AsReadOnly(research), repair);
        }

        DebugSnapshot BuildDebug()
        {
            var last = sim.LastNight;
            bool hasCombat = last != null;
            var combat = hasCombat ? last.Combat : default;
            return new DebugSnapshot(
                sim.Dungeon.Danger, sim.Adventurers.Population, sim.Adventurers.EquippedWeapons, sim.Adventurers.EquippedArmors,
                sim.Adventurers.Cash, sim.Competitor.Cash, sim.EquipmentBaselineCp,
                hasCombat, combat.FailChance, combat.SuccessChance, combat.GreatChance, combat.Ratio, combat.CpTotal,
                combat.EffectiveDanger, combat.RaidChance, combat.RaidTriggered,
                hasCombat ? last.FiredEventId : EventScheduler.NoEvent,
                sim.TotalGold, sim.ExpectedTotalGold);
        }
    }
}
