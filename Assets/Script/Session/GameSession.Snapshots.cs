using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    // 스냅샷 읽기. 읽을 때마다 새 불변 객체를 만든다(값은 복사본이고 Domain 객체를 품지 않는다) — 이전에 받은 스냅샷은
    // 뒤이은 명령·전이가 있어도 바뀌지 않는다. 8품목·몇 줄 규모라 캐시할 만큼 비싸지 않다.
    //
    // 스냅샷에 넣는 것은 기획서가 플레이어에게 보여 주기로 한 정보뿐이다(§4.2-5, §6). 그 밖의 값(위험도·인구·모험가 자금·길드 상태·이월 물량·확률)은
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

        /// <summary>
        /// 선물 거래 보드(해금 여부, 배율·만기 범위, 8품목 초안 줄). 초안 수량은 읽는 시점의 QMax로 붙잡힌 값이다. 밤 동안은 밤이 오기 전 모습이다.
        /// </summary>
        public FuturesBoard FuturesBoard => phase == GamePhase.Night ? frozenFuturesBoard : BuildFuturesBoard();

        /// <summary>정보 메뉴 "계약" 탭: 진행 중인 계약(만기 빠른 순). 밤 동안은 밤이 오기 전 모습이다.</summary>
        public FuturesContractsBoard FuturesContracts => phase == GamePhase.Night ? frozenFuturesContracts : BuildFuturesContractsBoard();

        /// <summary>선택을 기다리는 레버리지 계약(선물 거래 §6-1) — 지금 이 순간의 목록. 비어 있지 않으면 매입·제작·연구·영업 개시·새 계약이 막혀 있다.</summary>
        public IReadOnlyList<FuturesChoiceView> FuturesPendingChoices => phase == GamePhase.Night ? new FuturesChoiceView[0] : BuildPendingChoices();

        /// <summary>던전 체력 비율·기한·번호(던전 노르마). 밤 동안은 밤이 오기 전 모습이다.</summary>
        public DungeonView Dungeon => phase == GamePhase.Night ? frozenDungeon : BuildDungeon();

        /// <summary>모험가 보급률(무기·방어구·포션·식량). 밤 동안은 EndDay 전(오늘 밤 출정하는 모험가) 값이다.</summary>
        public AdventurerSupplyView AdventurerSupply => phase == GamePhase.Night ? frozenSupply : BuildAdventurerSupply();

        /// <summary>지금 도전 중인 던전의 원정 기록(오래된 날 → 최근). 던전을 공략한 밤이 끝나면 비워진다. 밤 동안은 오늘 밤을 뺀 값이다.</summary>
        public IReadOnlyList<ExpeditionLogRow> ExpeditionLog => expeditionLog.ToArray();

        /// <summary>이 판에서 가장 많이 가졌던 소지금(확정 명령마다 갱신).</summary>
        public long MaxGold => maxGold;

        /// <summary>게임이 끝난 날(밤에 끝났으면 그 밤의 날, 아니면 지금 날). 끝 화면의 '버틴 일수'.</summary>
        public int DaysSurvived => endedOnDay > 0 ? endedOnDay : Day;

        /// <summary>습격 뒤 수리비를 못 내 패배했는가(플래그). 게임이 끝났는지는 <see cref="IsGameOver"/>가 가린다.</summary>
        public bool IsDefeated => sim.IsDefeated;

        /// <summary>게임이 끝났는가(마을 멸망 또는 수리비 미납 패배). 끝나면 모든 명령이 <see cref="DomainError.GameOver"/>로 거절된다.</summary>
        public bool IsGameOver => sim.IsGameOver;

        /// <summary>게임 오버 사유. 진행 중이면 None. 밤 동안에도 이미 정해져 있지만 UI는 아침 보고(<see cref="MorningReport.Defeat"/>)에서 공개한다.</summary>
        public DefeatReason Defeat => sim.Defeat;

        /// <summary>★ 개발·밸런싱 전용(<see cref="DebugSnapshot"/>). 출시 UI는 읽지 않는다.</summary>
        public DebugSnapshot Debug => BuildDebug();

        // ── 빌더 ─────────────────────────────────────────────────

        QuoteBoard BuildQuote()
        {
            var quote = sim.CurrentQuote;
            var rows = new QuoteRow[ItemIds.Materials.Length + ItemIds.Products.Length];
            int i = 0;
            foreach (var material in ItemIds.Materials)
                rows[i++] = new QuoteRow(material, true, quote[material].Price, quote[material].Delta, sim.RemainingMarketSupplyOf(material), sim.IsEventAffectedToday(material));
            foreach (var product in ItemIds.Products)
                rows[i++] = new QuoteRow(product, false, quote[product].Price, quote[product].Delta, 0, sim.IsEventAffectedToday(product));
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
            var futures = BuildFuturesReceipt();
            long goldNow = sim.Shop.Gold;
            long netProfit = goldNow - dayStartGold; // ★ 정의: 오늘 소지금 변화. = 매출 − 지출 + 선물 거래 합계(SettlementReport.FuturesMoney).

            var extras = BuildSettlementExtras(result, crafted);
            return new SettlementReport(sim.Day, revenue, purchaseCost, result.MaintPaid, result.MaintUnpaid, netProfit,
                goldNow, crafted.AsReadOnly(), sim.Shop.Overflow, business.PlayerSold, Array.AsReadOnly(purchases), otherCostToday, futures, extras);
        }

        SettlementExtras BuildSettlementExtras(BusinessResult result, List<CraftedRow> crafted)
        {
            // 오늘 맺은 계약
            var opened = new List<FuturesOpenedRow>();
            foreach (var c in sim.Futures.Contracts)
                if (c.StartDay == sim.Day) opened.Add(new FuturesOpenedRow(c.Id, c.Type, c.ItemId, c.MaturityDay, c.Margin, c.Fee));

            // 오늘 만료 처리된 계약: 아침(선매입 만기) + 선택 결과 + 영업 개시 때(선매도 만기)의 기록. 선택 대기 알림은 최종 결과가 아니라 뺀다.
            var expired = new List<FuturesExpiredRow>();
            foreach (var s in sim.Futures.Settlements)
            {
                if (s.Outcome == FuturesOutcome.AwaitingChoice) continue;
                var c = sim.Futures.Find(s.ContractId);
                int held = 0;
                reverseHeldAtExpiry.TryGetValue(s.ContractId, out held);
                expired.Add(new FuturesExpiredRow(s.ContractId, s.Type, s.ItemId, s.Outcome, s.QuantityDelivered, c != null ? c.Quantity : 0, held,
                    s.GoldPaid, s.GoldReceived, s.MarginReturned, s.MarginForfeited));
            }

            // 평가 손익: 판 품목(판매가 − 평단가) + 오늘 인도된 선매도(판매가 = 계약 단가)
            var profits = new List<SaleProfitRow>();
            foreach (var row in business.PlayerSold)
            {
                if (row.Quantity <= 0) continue;
                profits.Add(MakeProfitRow(row.Product, row.Quantity, (int)(row.Revenue / row.Quantity), row.Revenue, false));
            }
            foreach (var e in expired)
            {
                if (e.Type != FuturesType.Reverse || e.Outcome != FuturesOutcome.Delivered || e.QuantityDelivered <= 0) continue;
                var c = sim.Futures.Find(e.ContractId);
                profits.Add(MakeProfitRow(e.Item, e.QuantityDelivered, c.ContractPrice, e.GoldReceived, true));
            }

            // 공방 가공 결과
            var details = new List<CraftedDetailRow>();
            foreach (var row in crafted)
            {
                var material = sim.Recipes.MaterialOf(row.Product);
                var recipe = sim.Recipes.OfMaterial(material);
                int batches = row.Quantity / Math.Max(1, recipe.OutputCount);
                double unitCost = averageCost[(int)material] * recipe.InputCount / recipe.OutputCount;
                details.Add(new CraftedDetailRow(row.Product, row.Quantity, material, batches * recipe.InputCount,
                    (int)Math.Round(unitCost, MidpointRounding.AwayFromZero)));
            }

            return new SettlementExtras(dayStartGold, raidRepairToday, profits.AsReadOnly(), details.AsReadOnly(),
                workshopUsedToday, workshopCapacityToday, opened.AsReadOnly(), expired.AsReadOnly());
        }

        SaleProfitRow MakeProfitRow(ItemId product, int quantity, int unitPrice, long revenue, bool futuresSale)
        {
            double avg = saleAverageCost[(int)product];
            long cost = (long)Math.Round(avg * quantity, MidpointRounding.AwayFromZero);
            return new SaleProfitRow(product, quantity, unitPrice, revenue, (int)Math.Round(avg, MidpointRounding.AwayFromZero), revenue - cost, futuresSale);
        }

        // 성공인데 게이지가 텅 비어 보이면 "기력이 다 닳았는데 이겼다"로 읽힌다. 연출 전용 값.
        const float SuccessMinBlue = 0.04f;

        // 턴 기록(ExpeditionResult.TurnLog)을 연출용 0..1 게이지 값으로 바꾼다. 연출 전용이라 float로 충분하다.
        NightReport BuildNightReport(NightResult result, AdventurerSupplyView supply)
        {
            var views = new List<CombatTurnView>();
            float startRed = Ratio01(result.HpBefore, result.MaxHp);
            if (result.TurnLog != null && result.TurnLog.Count > 0)
            {
                // 빨강 = 밤 시작 체력에서 이 밤의 피해를 심도 비율만큼 나눠 깎은 값. 마지막 턴이 (HpBefore − HpDamage) / MaxHp(대성공이면 0)에 닿는다.
                double depthLast = result.TurnLog[result.TurnLog.Count - 1].Depth;
                foreach (var t in result.TurnLog)
                {
                    float red = startRed;
                    if (depthLast > 0)
                    {
                        double hp = Math.Max(0.0, result.HpBefore - result.HpDamage * (t.Depth / depthLast));
                        red = Ratio01(hp, result.MaxHp);
                    }
                    views.Add(new CombatTurnView(t.Turn, Ratio01(t.Stamina, result.MaxStamina), Ratio01(t.Depth, result.TargetDepth), t.PotionUsed, red));
                }
            }
            if (result.Grade == OutcomeGrade.Success && views.Count > 0 && views[views.Count - 1].Blue < SuccessMinBlue)
            {
                var last = views[views.Count - 1];
                views[views.Count - 1] = new CombatTurnView(last.Turn, SuccessMinBlue, last.Advance, last.PotionUsed, last.Red);
            }
            return new NightReport(result.Day, result.Grade, Ratio01(result.StartStamina, result.MaxStamina), startRed, views.AsReadOnly(), supply, result.Cleared, result.DungeonNumber);
        }

        // 모험가 보급률. 최대치는 MarketClearing.Demands와 같다(장비·포션 = n, 식량 = n × max(1, RationStockDays)). 인구 자체는 내보내지 않는다.
        AdventurerSupplyView BuildAdventurerSupply()
        {
            var a = sim.Adventurers;
            int n = a.Count;
            int rationMax = n * Math.Max(1, sim.Parameters.RationStockDays);
            var r = sim.Research;
            return new AdventurerSupplyView(
                new AdventurerSupplyRow(ItemId.IronSword, r.LevelOf(ResearchId.Weapon), AdventurerSupplyView.RatioOf(a.EquippedWeapons, n)),
                new AdventurerSupplyRow(ItemId.LeatherArmor, r.LevelOf(ResearchId.Armor), AdventurerSupplyView.RatioOf(a.EquippedArmors, n)),
                new AdventurerSupplyRow(ItemId.Potion, r.LevelOf(ResearchId.Potion), AdventurerSupplyView.RatioOf(a.HeldPotion, n)),
                new AdventurerSupplyRow(ItemId.Rations, -1, AdventurerSupplyView.RatioOf(a.HeldRations, rationMax)));
        }

        DungeonView BuildDungeon()
        {
            var d = sim.Dungeon;
            return new DungeonView(Ratio01(d.Hp, d.MaxHp), d.DaysLeft, d.DungeonNumber, sim.Parameters.DungeonDeadlineDays, d.DayInDungeon);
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
            var raid = new RaidReport(result.Raided, losses.AsReadOnly(), result.Raid.TotalLooted, result.Raid.NewlyDamaged,
                result.RepairPaid, result.Defeated);

            return new MorningReport(sim.Day, result.Grade, raid, today, previous.AsReadOnly(),
                business != null ? business.TotalRevenue : 0, BuildFuturesMorningNotice(),
                result.Cleared, sim.Dungeon.DungeonNumber, sim.Dungeon.DaysLeft, result.Defeat,
                result.WeaponsBroken, result.ArmorsBroken);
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

        FuturesBoard BuildFuturesBoard()
        {
            var p = sim.Parameters;
            bool unlocked = sim.Research.IsFuturesUnlocked;
            var rows = new List<FuturesRow>();
            foreach (var item in FuturesItems)
            {
                TryFuturesType(item, out var type);
                int leverage10 = FuturesLeverageOf(item);
                int term = FuturesTermOf(item);
                int qMax = FuturesQMaxOf(item);
                int quantity = FuturesQuantityOf(item);
                int price = sim.FuturesContractPrice(type, item);
                long margin = quantity > 0 ? FuturesModel.Margin(price, quantity, leverage10) : 0;
                long fee = quantity > 0 ? FuturesModel.Fee(price, quantity, p.FuturesFeeRate) : 0;
                var reason = phase == GamePhase.ShopOps ? sim.CanOpenFutures(type, item, leverage10, term, quantity) : DomainError.WrongStage;
                rows.Add(new FuturesRow(item, type, price, leverage10, term, quantity, qMax, margin, fee, (long)price * quantity,
                    sim.Futures.ActiveOf(item) != null, reason == DomainError.None, reason));
            }
            return new FuturesBoard(unlocked, sim.FuturesMinLeverage10, sim.FuturesMaxLeverage10, p.FuturesMinTerm, p.FuturesMaxTerm, rows.AsReadOnly());
        }

        FuturesContractsBoard BuildFuturesContractsBoard()
        {
            var active = new List<FuturesContract>();
            foreach (var c in sim.Futures.Contracts)
                if (c.IsActive) active.Add(c);
            active.Sort((a, b) => a.MaturityDay != b.MaturityDay ? a.MaturityDay.CompareTo(b.MaturityDay) : a.Id.CompareTo(b.Id));

            long gold = sim.Shop.Gold;
            var entries = new List<FuturesContractView>();
            foreach (var c in active)
            {
                int today = sim.FuturesContractPrice(c.Type, c.ItemId);
                bool waiting = c.Status != FuturesStatus.Open;
                int daysLeft = waiting ? 0 : Math.Max(0, c.MaturityDay - sim.Day);
                bool leverage = c.Type == FuturesType.Leverage;
                long pnl = leverage ? (long)(today - c.ContractPrice) * c.Quantity : (long)(c.ContractPrice - today) * c.Quantity;
                int held = leverage ? 0 : sim.Shop.WarehouseOf(c.ItemId) + sim.Shop.CounterOf(c.ItemId);
                long requiredGold = leverage ? c.Remainder : 0;
                bool meets = leverage ? gold >= requiredGold : held >= c.Quantity;
                entries.Add(new FuturesContractView(c.Id, c.Type, c.ItemId, c.Quantity, c.ContractPrice, today, c.Leverage10, c.Margin,
                    c.MaturityDay, daysLeft, c.Status, pnl, requiredGold, gold, leverage ? 0 : c.Quantity, held, meets));
            }
            return new FuturesContractsBoard(sim.Research.IsFuturesUnlocked, entries.AsReadOnly());
        }

        IReadOnlyList<FuturesChoiceView> BuildPendingChoices()
        {
            var list = new List<FuturesChoiceView>();
            long gold = sim.Shop.Gold;
            foreach (var c in sim.Futures.Contracts)
            {
                if (c.Status != FuturesStatus.AwaitingChoice) continue;
                int collected = sim.Futures.ReserveOf(c.ItemId); // 이 계약 하나의 모인 수량만 내보낸다(상단 전체 적립은 아니다).
                long pay = collected > 0 ? FuturesModel.PartialPayment(c.ContractPrice, collected, c.Margin, c.Quantity) : 0;
                long forfeited = collected > 0 ? c.Margin - FuturesModel.PartialMarginCredit(c.Margin, collected, c.Quantity) : c.Margin;
                list.Add(new FuturesChoiceView(c.Id, c.ItemId, c.Quantity, collected, pay, forfeited, gold));
            }
            return list.AsReadOnly();
        }

        // 오늘(sim.Day) 아침에 기록된 만기 처리 줄. 밤이 끝난 직후 아침 알림에는 레버리지만 있고(리버스 ⑦-0은 영업 때 기록된다),
        // 결산 영수증에는 오늘 아침 레버리지 + 영업 중 리버스가 같이 있다(기록은 다음 날 ③에서 비워진다).
        List<FuturesSettlementView> TodaySettlementViews(bool includeNotices)
        {
            var list = new List<FuturesSettlementView>();
            foreach (var s in sim.Futures.Settlements)
            {
                bool notice = s.Outcome == FuturesOutcome.Extended || s.Outcome == FuturesOutcome.AwaitingChoice;
                if (notice && !includeNotices) continue;
                list.Add(new FuturesSettlementView(s.ContractId, s.Type, s.ItemId, s.Outcome, s.QuantityDelivered, s.GoldPaid, s.GoldReceived,
                    s.MarginReturned, s.MarginForfeited));
            }
            return list;
        }

        FuturesMorningNotice BuildFuturesMorningNotice()
        {
            var due = new List<FuturesReverseDue>();
            foreach (var c in sim.Futures.Contracts)
            {
                if (c.Type != FuturesType.Reverse || c.Status != FuturesStatus.Open || c.MaturityDay != sim.Day) continue;
                due.Add(new FuturesReverseDue(c.Id, c.ItemId, c.Quantity, sim.Shop.WarehouseOf(c.ItemId) + sim.Shop.CounterOf(c.ItemId)));
            }
            return new FuturesMorningNotice(TodaySettlementViews(true).AsReadOnly(), due.AsReadOnly(), BuildPendingChoices());
        }

        // 결산 영수증의 선물 줄. 순수익에는 실현 손익만 넣는다: 증거금 납입·반환은 예치금의 이동이라 제외하고(매입비가 "산 값"만 세는 것과 같은 결),
        // 리버스 대금은 매출처럼 더하고, 레버리지로 받은 원재료는 매입비처럼 F × 인도 수량만큼 빼며, 몰수 증거금과 수수료는 손실로 뺀다.
        FuturesReceipt BuildFuturesReceipt()
        {
            var lines = new List<FuturesSettlementView>();
            long received = 0, goodsCost = 0, returned = 0, forfeited = 0;
            foreach (var s in sim.Futures.Settlements)
            {
                if (s.Outcome == FuturesOutcome.Extended || s.Outcome == FuturesOutcome.AwaitingChoice) continue;
                lines.Add(new FuturesSettlementView(s.ContractId, s.Type, s.ItemId, s.Outcome, s.QuantityDelivered, s.GoldPaid, s.GoldReceived,
                    s.MarginReturned, s.MarginForfeited));
                received += s.GoldReceived;
                returned += s.MarginReturned;
                forfeited += s.MarginForfeited;
                if (s.Type == FuturesType.Leverage && s.QuantityDelivered > 0)
                {
                    var c = sim.Futures.Find(s.ContractId);
                    goodsCost += (long)c.ContractPrice * s.QuantityDelivered; // 낸 잔금 + 증거금 충당분
                }
            }

            long fee = 0, deposited = 0;
            foreach (var c in sim.Futures.Contracts)
            {
                if (c.StartDay != sim.Day) continue;
                fee += c.Fee;
                deposited += c.Margin;
            }
            return new FuturesReceipt(lines.AsReadOnly(), received, goodsCost, returned, forfeited, fee, deposited);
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
