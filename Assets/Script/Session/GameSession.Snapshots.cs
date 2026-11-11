using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    // 스냅샷 읽기. 읽을 때마다 새 불변 객체를 만든다(값은 복사본이고 Domain 객체를 품지 않는다) — 이전에 받은 스냅샷은
    // 뒤이은 명령·전이가 있어도 바뀌지 않는다. 8품목·몇 줄 규모라 캐시할 만큼 비싸지 않다.
    //
    // 스냅샷에 넣는 것은 기획서가 플레이어에게 보여 주기로 한 정보뿐이다(§4.2-5, §6). 그 밖의 값(위험도·인구·모험가 자금·길드 상태·쿼터·이월 물량·확률)은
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

        /// <summary>연구소 보드(R&amp;D 기획서 §3.2): 보유 마석, 연구 8종의 현재→다음 값과 비용·가능 여부. ShopOps 밖에서는 모든 행이 WrongStage다.</summary>
        public ResearchBoard ResearchBoard => BuildResearchBoard();

        /// <summary>★ 개발·밸런싱 전용(<see cref="DebugSnapshot"/>). 출시 UI는 읽지 않는다.</summary>
        public DebugSnapshot Debug => BuildDebug();

        // ── 빌더 ─────────────────────────────────────────────────

        QuoteBoard BuildQuote()
        {
            var quote = sim.CurrentQuote;
            var rows = new QuoteRow[ItemIds.Materials.Length + ItemIds.Products.Length];
            int i = 0;
            foreach (var material in ItemIds.Materials)
                rows[i++] = new QuoteRow(material, true, quote[material].Price, quote[material].Delta, sim.RemainingMarketSupplyOf(material));
            foreach (var product in ItemIds.Products)
                rows[i++] = new QuoteRow(product, false, quote[product].Price, quote[product].Delta, 0);
            return new QuoteBoard(quote.Day, Array.AsReadOnly(rows));
        }

        ShopSnapshot BuildShop()
        {
            var shop = sim.Shop;
            var warehouse = new WarehouseView(shop.WarehouseUsed, shop.EffectiveWarehouseCapacity, shop.WarehouseBaseCapacity,
                shop.WarehouseDamaged, shop.RepairCost, shop.Overflow);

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
                    rumours[k] = new RumourView(r.Id, r.Text, isNew);
                }
                days[i] = new RumourDay(rumourDays[i].Day, Array.AsReadOnly(rumours), rumourDays[i].RaidOccurred);
            }
            return new RumourBoard(Array.AsReadOnly(days));
        }

        BuyPreview BuildBuyPreview()
        {
            var shop = sim.Shop;
            // 줄은 거래 탭에 보이는 4종뿐이지만 합계는 초안 전체(프로그램적으로 마석을 담았다면 그것까지)를 센다.
            var lines = new BuyLine[ShopCatalog.TradeMaterials.Count];
            long totalCost = 0;
            int totalUnits = 0;
            foreach (var material in ItemIds.Materials)
            {
                int quantity = buyDraft[(int)material];
                totalCost += (long)quantity * PriceOf(material);
                totalUnits += quantity;
            }
            for (int i = 0; i < lines.Length; i++)
            {
                var material = ShopCatalog.TradeMaterials[i];
                int price = PriceOf(material);
                int quantity = buyDraft[(int)material];
                lines[i] = new BuyLine(material, price, sim.RemainingMarketSupplyOf(material), quantity, BuyMax(material), (long)quantity * price,
                    purchaseQuantityByMaterial[(int)material]);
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
                    quantity, CraftMax(material), quantity / recipe.InputCount * recipe.OutputCount, recipe.OutputCount));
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
                int quantity = result.Market.SoldPlayer[(int)product];
                rows[i] = new SoldRow(product, quantity, (long)quantity * quoteToday[product].Price);
            }
            return new BusinessReport(Array.AsReadOnly(rows), result.Market.PlayerRevenue, customerCount);
        }

        SettlementReport BuildSettlementReport()
        {
            var result = sim.LastBusiness;
            var crafted = new List<CraftedRow>();
            foreach (var product in ItemIds.Products)
            {
                int quantity = result.PlayerCrafted.Crafted[product];
                if (quantity > 0) crafted.Add(new CraftedRow(product, quantity));
            }

            var purchases = new CostRow[ShopCatalog.TradeMaterials.Count];
            for (int i = 0; i < purchases.Length; i++)
            {
                var material = ShopCatalog.TradeMaterials[i];
                purchases[i] = new CostRow(material, purchaseQuantityByMaterial[(int)material], purchaseCostByMaterial[(int)material]);
            }

            long revenue = result.Market.PlayerRevenue;
            long purchaseCost = PurchaseCostToday;
            long netProfit = revenue - purchaseCost - result.MaintPaid - otherCostToday; // ★ 매입·유지비·수리비를 모두 뺀다.
            return new SettlementReport(sim.Day, revenue, purchaseCost, result.MaintPaid, result.MaintUnpaid, netProfit,
                sim.Shop.Gold, crafted.AsReadOnly(), sim.Shop.Overflow, business.PlayerSold, Array.AsReadOnly(purchases), otherCostToday);
        }

        // 턴 기록(ExpeditionResult.TurnLog)을 연출용 0..1 게이지 값으로 바꾼다. 연출 전용이라 float로 충분하다.
        NightReport BuildNightReport(NightResult result)
        {
            var views = new List<CombatTurnView>();
            if (result.TurnLog != null)
            {
                foreach (var t in result.TurnLog)
                    views.Add(new CombatTurnView(t.Turn, Ratio01(t.Stamina, result.MaxStamina), Ratio01(t.Depth, result.TargetDepth), t.PotionUsed));
            }
            return new NightReport(result.Day, result.Grade, Ratio01(result.StartStamina, result.MaxStamina), views.AsReadOnly());
        }

        // value / max를 0..1로 자른다. max ≤ 0이면 0.
        static float Ratio01(double value, double max)
        {
            if (max <= 0) return 0f;
            double r = value / max;
            return (float)(r < 0 ? 0 : r > 1 ? 1 : r);
        }

        // 밤이 끝난 직후(sim이 이미 다음 날 아침이다)에 만든다. 어제 소문은 지금 공개돼 있는 게시판의 가장 최근 날에서 가져온다.
        // 오늘 아침 공시된 소문을 플레이어용 뷰로 바꾼다: 번호와 이름이 채워진 글만 남기고 사건과의 연결은 버린다.
        IReadOnlyList<RumourView> BuildTodayRumours()
        {
            var specs = sim.TodayRumourSpecs;
            var views = new RumourView[specs.Count];
            for (int i = 0; i < views.Length; i++)
                views[i] = new RumourView(specs[i].Id, RumourTextFormatter.Format(specs[i].Text, villageName, shopName), true);
            return Array.AsReadOnly(views);
        }

        MorningReport BuildMorningReport(NightResult result)
        {
            // 어제 소문 = 지금 게시판에 공개된 가장 최근 날(1일차의 환영 소문 포함).
            var previous = new List<RumourView>();
            if (rumourDays.Count > 0)
                foreach (var rumour in rumourDays[rumourDays.Count - 1].Rumours)
                    previous.Add(new RumourView(rumour.Id, rumour.Text, false));

            var today = BuildTodayRumours();

            var losses = new List<ItemAmount>();
            foreach (var material in ItemIds.Materials)
                if (result.Raid.Looted[material] > 0) losses.Add(new ItemAmount(material, result.Raid.Looted[material]));
            foreach (var product in ItemIds.Products)
                if (result.Raid.Looted[product] > 0) losses.Add(new ItemAmount(product, result.Raid.Looted[product]));
            var raid = new RaidReport(result.Raided, losses.AsReadOnly(), result.Raid.TotalLooted, result.Raid.NewlyDamaged);

            return new MorningReport(sim.Day, result.Grade, raid, today, previous.AsReadOnly(),
                business != null ? business.TotalRevenue : 0);
        }

        UpgradeBoard BuildUpgrades()
        {
            var shop = sim.Shop;
            return new UpgradeBoard(new RepairRow(shop.WarehouseDamaged, shop.RepairCost, shop.RepairCost <= shop.Gold));
        }

        ResearchBoard BuildResearchBoard()
        {
            var p = sim.Parameters;
            var research = sim.Research;
            var rows = new ResearchRow[ResearchIds.Count];
            for (int i = 0; i < rows.Length; i++)
            {
                var id = ResearchIds.All[i];
                int level = research.LevelOf(id);
                bool repeatable = ResearchModel.IsRepeatable(id);
                bool completed = !repeatable && level >= 1;
                var prerequisite = ResearchModel.Prerequisite(id);
                bool locked = prerequisite.HasValue && research.LevelOf(prerequisite.Value) < 1;
                var reason = CanResearch(id);
                rows[i] = new ResearchRow(id, ResearchIds.Code(id), ResearchModel.TabOf(id), level, repeatable, completed,
                    completed ? 0 : ResearchModel.Cost(id, level, p),
                    ResearchModel.Value(id, level, p), ResearchModel.Value(id, level + 1, p),
                    locked, reason.Ok, reason.Error);
            }
            return new ResearchBoard(sim.Shop.WarehouseOf(ItemId.ManaStone), research.IsFuturesUnlocked,
                ResearchModel.FuturesMaxLeverage(research, p), Array.AsReadOnly(rows));
        }

        DebugSnapshot BuildDebug()
        {
            var last = sim.LastNight;
            bool hasNight = last.Day > 0;
            var guild = sim.Guild;
            var adventurers = sim.Adventurers;
            return new DebugSnapshot(
                sim.Dungeon.Danger, adventurers.Population, adventurers.Cash,
                adventurers.EquippedWeapons, adventurers.EquippedArmors, adventurers.HeldPotion,
                guild.Gold, ToArray(guild.ProductStock), ToArray(guild.RawStock), ToArray(guild.Backlog),
                ToArray(sim.PrevRawCR), ToArray(sim.PrevProductCR),
                hasNight, last.Grade, last.Progress, last.Depth, last.Turns, last.PotionsUsed,
                last.WeaponsBroken, last.ArmorsBroken, last.Raided, last.PopulationDelta, last.DangerBefore, last.DangerAfter,
                sim.InitialTotalGold, sim.MagicIssuedTotal, sim.RepairSpentTotal, sim.MaintPaidTotal,
                sim.TotalGold, sim.ExpectedTotalGold,
                ResearchLevels(), sim.ManaStoneResearchTotal);
        }

        int[] ResearchLevels()
        {
            var levels = new int[ResearchIds.Count];
            for (int i = 0; i < levels.Length; i++) levels[i] = sim.Research.LevelOf(ResearchIds.All[i]);
            return levels;
        }

        static T[] ToArray<T>(IReadOnlyList<T> source)
        {
            var copy = new T[source.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
            return copy;
        }
    }
}
