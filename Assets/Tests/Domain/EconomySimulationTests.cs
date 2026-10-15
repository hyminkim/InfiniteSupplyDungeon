using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class EconomySimulationTests
    {
        static readonly ItemId[] AllItems = (ItemId[])Enum.GetValues(typeof(ItemId));
        static readonly ExpansionZone[] Zones = { ExpansionZone.Warehouse, ExpansionZone.Counter, ExpansionZone.Workshop };

        // 이벤트·소문 경로까지 도는 스크립트 실행용(결정성/보존 테스트가 공유한다).
        static readonly EventDefinitionData[] Events =
        {
            new EventDefinitionData(0, ShockVariable.Supply, ItemId.IronOre, -50, 3, new[] { 0 }, new[] { 1 }),
            new EventDefinitionData(1, ShockVariable.Demand, ItemId.Potion, 50, 2, new[] { 2 }),
            new EventDefinitionData(2, ShockVariable.Risk, ItemId.IronOre, 30, 2, new[] { 3 }),
        };

        static readonly NewsPhraseEntry[] Phrases =
        {
            new NewsPhraseEntry(10, RumourSource.GuildInformant, NewsTopic.SupplyUp | NewsTopic.SupplyDown | NewsTopic.SupplySteady),
            new NewsPhraseEntry(11, RumourSource.Tavern, NewsTopic.CashRich | NewsTopic.CashPoor),
        };

        // 모험가 전력이 바닥이고 던전이 강해서 거의 매일 지고 자주 습격당한다(R ≈ 0.005).
        static SimulationParameters Hostile() => new SimulationParameters { InitialWeapons = 0, InitialArmors = 0, InitialDanger = 100000 };

        static EconomySimulation NewSim(int seed = 1, SimulationParameters p = null,
            NewsPhraseEntry[] phrases = null, EventDefinitionData[] events = null)
        {
            var sim = new EconomySimulation(p ?? SimulationParameters.Default, new Random(seed), null, phrases, events);
            sim.Initialize();
            return sim;
        }

        // 창고 과적이 풀릴 때까지 아무 품목이나 버린다(정확히 필요한 만큼만).
        static void ClearOverflow(EconomySimulation sim)
        {
            foreach (var item in AllItems)
            {
                int over = sim.Shop.Overflow;
                if (over <= 0) break;
                int n = Math.Min(over, sim.Shop.WarehouseOf(item));
                if (n > 0) sim.Discard(item, n);
            }
            Assert.AreEqual(0, sim.Shop.Overflow);
        }

        static NightResult PlayDay(EconomySimulation sim, Action<EconomySimulation> trading = null)
        {
            trading?.Invoke(sim);
            ClearOverflow(sim);
            sim.OpenBusiness();
            ClearOverflow(sim);
            return sim.EndDay();
        }

        // 사고·진열·확장·연구·수리·폐기를 전부 건드리는 결정적 플레이어(상태에만 의존한다).
        static void ScriptedTrading(EconomySimulation sim)
        {
            int day = sim.Day;
            var shop = sim.Shop;

            if (sim.CanScheduleRepair() == DomainError.None) sim.ScheduleRepair();

            if (day % 37 == 5)
            {
                var product = ItemIds.Products[(day / 37) % ItemIds.Products.Length];
                if (sim.CanResearchProduct(product) == DomainError.None) sim.ResearchProduct(product);
            }

            if (day % 23 == 3)
            {
                var zone = Zones[(day / 23) % Zones.Length];
                int amount = sim.Parameters.ExpansionCosts.StepOf(zone);
                if (sim.CanExpand(zone, amount) == DomainError.None) sim.Expand(zone, amount);
            }

            int cap = 8 + day % 13;
            foreach (var material in ItemIds.Materials)
            {
                int qty = Math.Min(sim.RemainingQuotaOf(material), cap);
                if (qty > 0 && sim.CanBuy(material, qty) == DomainError.None) sim.Buy(material, qty);
            }

            if (day % 3 == 0)
            {
                foreach (var item in AllItems)
                {
                    if (sim.CanDiscard(item, 1) != DomainError.None) continue;
                    sim.Discard(item, 1);
                    break;
                }
            }

            foreach (var product in ItemIds.Products)
            {
                int move = Math.Min(shop.FreeCounterSpace, shop.WarehouseOf(product));
                if (move > 0 && sim.CanSetCounter(product, shop.CounterOf(product) + move) == DomainError.None)
                    sim.SetCounter(product, shop.CounterOf(product) + move);
            }
        }

        static void AssertConserved(EconomySimulation sim, string when)
        {
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold, $"골드 보존이 깨졌다: {when}");
        }

        // 상태 전체를 한 줄로. 실패한 명령이 아무것도 바꾸지 않았는지 비교한다.
        static string Fingerprint(EconomySimulation sim)
        {
            var sb = new StringBuilder();
            sb.Append(sim.Day).Append('|').Append(sim.Stage).Append('|')
              .Append(sim.Shop.Gold).Append('|').Append(sim.Adventurers.Cash).Append('|').Append(sim.Competitor.Cash).Append('|')
              .Append(sim.Shop.WarehouseUsed).Append('|').Append(sim.Shop.CounterUsed).Append('|').Append(sim.Shop.WorkshopUsed).Append('|')
              .Append(sim.Shop.CraftCapacity).Append('|').Append(sim.Shop.CounterCapacity).Append('|').Append(sim.Shop.WarehouseBaseCapacity).Append('|')
              .Append(sim.Dungeon.Danger).Append('|').Append(sim.Adventurers.Population).Append('|')
              .Append(sim.ExpectedTotalGold).Append('|').Append(sim.TotalGold).Append('|');
            foreach (var m in ItemIds.Materials) sb.Append(sim.RemainingQuotaOf(m)).Append(',');
            foreach (var product in ItemIds.Products) sb.Append(sim.Research.Level(product)).Append(sim.Shop.CounterOf(product)).Append(',');
            return sb.ToString();
        }

        // 하루가 끝난 시점의 관측값 전부(등급·위험도·인구·골드·현금·모든 시세·소문).
        static string DaySnapshot(EconomySimulation sim)
        {
            var sb = new StringBuilder();
            sb.Append("day=").Append(sim.Day)
              .Append(" grade=").Append(sim.LastNight.Combat.Grade)
              .Append(" danger=").Append(sim.Dungeon.Danger)
              .Append(" N=").Append(sim.Adventurers.Population)
              .Append(" playerGold=").Append(sim.Shop.Gold)
              .Append(" cash=").Append(sim.Adventurers.Cash)
              .Append(" comp=").Append(sim.Competitor.Cash)
              .Append(" prices=");
            foreach (var item in AllItems) sb.Append(sim.CurrentQuote[item].Price).Append(',');
            sb.Append(" rumours=");
            foreach (var r in sim.TodayRumours) sb.Append(r.Source).Append(':').Append(r.PhraseId).Append(',');
            return sb.ToString();
        }

        #region 생성 · 초기화

        [Test]
        public void Constructor_ValidatesParameters()
        {
            Assert.Throws<ArgumentException>(() => new EconomySimulation(new SimulationParameters { PriceFloor = 0 }, new Random(1)));
            Assert.Throws<ArgumentNullException>(() => new EconomySimulation(null, new Random(1)));
            Assert.Throws<ArgumentNullException>(() => new EconomySimulation(SimulationParameters.Default, null));
        }

        [Test]
        public void Initialize_StartsDayOneInTradingWithQuotaAndBaseQuote()
        {
            var sim = NewSim();

            Assert.AreEqual(1, sim.Day);
            Assert.AreEqual(DayStage.Trading, sim.Stage);
            Assert.IsNull(sim.LastBusiness);
            Assert.IsNull(sim.LastNight);
            Assert.IsEmpty(sim.TodayRumours);

            foreach (var m in ItemIds.Materials)
            {
                Assert.AreEqual(sim.Parameters.BaseBuyPriceOf(m), sim.CurrentQuote[m].Price, "1일차 재료 시세는 기준 매입가");
                Assert.AreEqual(sim.CurrentQuote[m].MarketStock, sim.RemainingQuotaOf(m), "시세표의 MarketStock이 플레이어 잔여 할당이다");
            }
            foreach (var product in ItemIds.Products)
                Assert.AreEqual(sim.Parameters.BaseValueOf(product), sim.CurrentQuote[product].Price);

            Assert.Greater(sim.Competitor.WorkshopOf(ItemId.IronOre) + sim.Competitor.WorkshopOf(ItemId.Leather)
                         + sim.Competitor.WorkshopOf(ItemId.Herb) + sim.Competitor.WorkshopOf(ItemId.Foodstuff), 0, "경쟁 상점이 아침에 샀다");
            AssertConserved(sim, "Initialize");
        }

        [Test]
        public void Initialize_Twice_Throws()
        {
            var sim = NewSim();

            Assert.Throws<InvalidOperationException>(() => sim.Initialize());
        }

        [Test]
        public void BeforeInitialize_EveryCommandIsWrongStage()
        {
            var sim = new EconomySimulation(SimulationParameters.Default, new Random(1));

            Assert.AreEqual(DomainError.WrongStage, sim.CanBuy(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.WrongStage, sim.CanSetCounter(ItemId.IronSword, 0));
            Assert.AreEqual(DomainError.WrongStage, sim.CanDiscard(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.WrongStage, sim.CanExpand(ExpansionZone.Counter, 5));
            Assert.AreEqual(DomainError.WrongStage, sim.CanResearchProduct(ItemId.IronSword));
            Assert.AreEqual(DomainError.WrongStage, sim.CanScheduleRepair());
            Assert.AreEqual(DomainError.WrongStage, sim.CanOpenBusiness());
            Assert.AreEqual(DomainError.WrongStage, sim.CanEndDay());
            Assert.Throws<InvalidOperationException>(() => sim.OpenBusiness());
            Assert.Throws<InvalidOperationException>(() => sim.EndDay());
        }

        #endregion

        #region 단계 검사

        [Test]
        public void TradingOnlyCommands_InSettlement_AreWrongStageAndChangeNothing()
        {
            var sim = NewSim();
            sim.OpenBusiness();
            string before = Fingerprint(sim);

            Assert.AreEqual(DomainError.WrongStage, sim.CanBuy(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.WrongStage, sim.CanLoadWorkshop(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.WrongStage, sim.CanExpand(ExpansionZone.Counter, 5));
            Assert.AreEqual(DomainError.WrongStage, sim.CanResearchProduct(ItemId.IronSword));
            Assert.AreEqual(DomainError.WrongStage, sim.CanOpenBusiness());
            Assert.Throws<InvalidOperationException>(() => sim.Buy(ItemId.IronOre, 1));
            Assert.Throws<InvalidOperationException>(() => sim.LoadWorkshop(ItemId.IronOre, 1));
            Assert.Throws<InvalidOperationException>(() => sim.Expand(ExpansionZone.Counter, 5));
            Assert.Throws<InvalidOperationException>(() => sim.ResearchProduct(ItemId.IronSword));
            Assert.Throws<InvalidOperationException>(() => sim.OpenBusiness());

            Assert.AreEqual(before, Fingerprint(sim));
        }

        [Test]
        public void EndDay_InTrading_IsWrongStageAndChangesNothing()
        {
            var sim = NewSim();
            string before = Fingerprint(sim);

            Assert.AreEqual(DomainError.WrongStage, sim.CanEndDay());
            Assert.Throws<InvalidOperationException>(() => sim.EndDay());

            Assert.AreEqual(before, Fingerprint(sim));
        }

        [Test]
        public void DiscardAndRepair_AreAllowedInBothStages_ExpandOnlyInTrading()
        {
            var sim = NewSim(p: Hostile());
            sim.Shop.AddToWarehouse(ItemId.IronOre, 10);

            Assert.AreEqual(DomainError.None, sim.CanDiscard(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.None, sim.CanExpand(ExpansionZone.Counter, 5));
            Assert.AreEqual(DomainError.NothingToRepair, sim.CanScheduleRepair(), "단계가 아니라 수리할 게 없어서 거절된다");

            sim.OpenBusiness();

            Assert.AreEqual(DomainError.None, sim.CanDiscard(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.WrongStage, sim.CanExpand(ExpansionZone.Counter, 5), "정산 중 확장은 막힌다");
            Assert.AreEqual(DomainError.WrongStage, sim.CanExpand(ExpansionZone.Warehouse, 10));
            Assert.AreEqual(DomainError.NothingToRepair, sim.CanScheduleRepair());
        }

        [Test]
        public void SetCounter_IsAllowedInBothStages()
        {
            var sim = NewSim();
            sim.Shop.AddToWarehouse(ItemId.Potion, 10);
            sim.SetCounter(ItemId.Potion, 4);
            sim.OpenBusiness();

            Assert.AreEqual(DayStage.Settlement, sim.Stage);
            int potions = sim.Shop.CounterOf(ItemId.Potion) + sim.Shop.WarehouseOf(ItemId.Potion);
            Assert.AreEqual(DomainError.None, sim.CanSetCounter(ItemId.Potion, 0));
            sim.SetCounter(ItemId.Potion, 0);
            Assert.AreEqual(0, sim.Shop.CounterOf(ItemId.Potion));
            Assert.AreEqual(potions, sim.Shop.WarehouseOf(ItemId.Potion), "내린 물건은 창고로");
            AssertConserved(sim, "SetCounter in Settlement");
        }

        [Test]
        public void LoadWorkshop_IsTradingOnly_AndMovesWarehouseStockWithoutTouchingGold()
        {
            var sim = NewSim();
            sim.Shop.AddToWarehouse(ItemId.IronOre, 10);
            long gold = sim.Shop.Gold;

            Assert.AreEqual(DomainError.NotEnoughStock, sim.CanLoadWorkshop(ItemId.IronOre, 11));
            sim.LoadWorkshop(ItemId.IronOre, 5); // 5회 = 철광석 10개
            Assert.AreEqual(10, sim.Shop.WorkshopOf(ItemId.IronOre));
            Assert.AreEqual(0, sim.Shop.WarehouseOf(ItemId.IronOre));
            Assert.AreEqual(gold, sim.Shop.Gold);

            sim.OpenBusiness();
            Assert.AreEqual(5, sim.LastBusiness.Craft.Crafted[ItemId.IronSword]);
            Assert.AreEqual(DomainError.WrongStage, sim.CanLoadWorkshop(ItemId.IronOre, 1));
        }

        [Test]
        public void Buy_BeyondTheFreeWarehouseSpace_IsWouldOverflow()
        {
            var p = new SimulationParameters { InitialWarehouseCapacity = 10 };
            var sim = NewSim(p: p);
            int quota = sim.RemainingQuotaOf(ItemId.Herb);
            Assert.Greater(quota, 10, "이 시드의 할당은 창고 10칸보다 많다");
            string before = Fingerprint(sim);

            Assert.AreEqual(DomainError.WouldOverflow, sim.CanBuy(ItemId.Herb, 11));
            Assert.Throws<InvalidOperationException>(() => sim.Buy(ItemId.Herb, 11));
            Assert.AreEqual(before, Fingerprint(sim));

            Assert.AreEqual(DomainError.None, sim.CanBuy(ItemId.Herb, 10));
            sim.Buy(ItemId.Herb, 10);
            Assert.AreEqual(0, sim.Shop.Overflow);
            Assert.AreEqual(DomainError.WouldOverflow, sim.CanBuy(ItemId.Herb, 1));
        }

        #endregion

        #region 길드 할당 · 매입

        [Test]
        public void Buy_MoreThanRemainingQuota_IsQuotaExceeded()
        {
            var sim = NewSim();
            int quota = sim.RemainingQuotaOf(ItemId.IronOre);
            string before = Fingerprint(sim);

            Assert.AreEqual(DomainError.QuotaExceeded, sim.CanBuy(ItemId.IronOre, quota + 1));
            Assert.Throws<InvalidOperationException>(() => sim.Buy(ItemId.IronOre, quota + 1));
            Assert.AreEqual(before, Fingerprint(sim));
        }

        [Test]
        public void Buy_ChecksArgumentsBeforeQuota()
        {
            var sim = NewSim();

            Assert.AreEqual(DomainError.InvalidQuantity, sim.CanBuy(ItemId.IronOre, 0));
            Assert.AreEqual(DomainError.NotAMaterial, sim.CanBuy(ItemId.IronSword, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => sim.Buy(ItemId.IronOre, 0));
            Assert.Throws<ArgumentException>(() => sim.RemainingQuotaOf(ItemId.IronSword));
        }

        [Test]
        public void Buy_PaysTheAdventurersAndDrawsDownTheQuota()
        {
            var sim = NewSim();
            int quota = sim.RemainingQuotaOf(ItemId.Herb);
            int qty = Math.Min(10, quota);
            int price = sim.CurrentQuote[ItemId.Herb].Price;
            long gold = sim.Shop.Gold, cash = sim.Adventurers.Cash, total = sim.TotalGold;

            long paid = sim.Buy(ItemId.Herb, qty);

            Assert.AreEqual((long)qty * price, paid);
            Assert.AreEqual(gold - paid, sim.Shop.Gold);
            Assert.AreEqual(cash + paid, sim.Adventurers.Cash, "낸 돈은 모험가에게 간다(폐쇄계)");
            Assert.AreEqual(total, sim.TotalGold, "이동일 뿐 총량은 그대로");
            Assert.AreEqual(quota - qty, sim.RemainingQuotaOf(ItemId.Herb));
            Assert.AreEqual(qty, sim.Shop.WarehouseOf(ItemId.Herb), "산 재료는 전부 창고로");
            Assert.AreEqual(0, sim.Shop.WorkshopOf(ItemId.Herb));
            AssertConserved(sim, "Buy");
        }

        [Test]
        public void Buy_UnaffordableIsNotEnoughGold_AfterQuotaPasses()
        {
            var p = new SimulationParameters { InitialPlayerGold = 5 };
            var sim = NewSim(p: p);

            Assert.AreEqual(DomainError.NotEnoughGold, sim.CanBuy(ItemId.IronOre, 1));
        }

        [Test]
        public void UnboughtQuota_VanishesAtNightAndTheNewQuotaMatchesTheNewQuote()
        {
            var sim = NewSim();
            sim.Buy(ItemId.IronOre, Math.Min(5, sim.RemainingQuotaOf(ItemId.IronOre)));

            PlayDay(sim);

            foreach (var m in ItemIds.Materials)
                Assert.AreEqual(sim.CurrentQuote[m].MarketStock, sim.RemainingQuotaOf(m), "잔여 할당은 새 시세표의 MarketStock으로 다시 시작한다");
        }

        #endregion

        #region 과적

        [Test]
        public void Overflow_BlocksOpenBusinessUntilDiscarded()
        {
            var sim = NewSim();
            sim.Shop.AddToWarehouse(ItemId.IronOre, 150); // 창고 100 → 과적 50
            Assert.AreEqual(50, sim.Shop.Overflow);
            string before = Fingerprint(sim);

            Assert.AreEqual(DomainError.OverflowNotCleared, sim.CanOpenBusiness());
            Assert.Throws<InvalidOperationException>(() => sim.OpenBusiness());
            Assert.AreEqual(before, Fingerprint(sim));

            sim.Discard(ItemId.IronOre, 50);

            Assert.AreEqual(DomainError.None, sim.CanOpenBusiness());
            Assert.DoesNotThrow(() => sim.OpenBusiness());
        }

        [Test]
        public void Overflow_BlocksOpenBusinessUntilTheWarehouseIsExpanded()
        {
            var sim = NewSim();
            sim.Shop.AddToWarehouse(ItemId.IronOre, 150);
            long gold = sim.Shop.Gold;
            long expectedCost = sim.QuoteExpansion(ExpansionZone.Warehouse, 50);

            Assert.AreEqual(DomainError.OverflowNotCleared, sim.CanOpenBusiness());
            long cost = sim.Expand(ExpansionZone.Warehouse, 50);

            Assert.AreEqual(expectedCost, cost);
            Assert.AreEqual(gold - cost, sim.Shop.Gold);
            Assert.AreEqual(cost, sim.ExpansionSpentTotal);
            Assert.AreEqual(0, sim.Shop.Overflow);
            Assert.AreEqual(DomainError.None, sim.CanOpenBusiness());
            AssertConserved(sim, "Expand");
        }

        [Test]
        public void Overflow_BlocksEndDayUntilCleared()
        {
            var sim = NewSim();
            sim.OpenBusiness();
            sim.Shop.AddToWarehouse(ItemId.Leather, 150);
            string before = Fingerprint(sim);

            Assert.AreEqual(DomainError.OverflowNotCleared, sim.CanEndDay());
            Assert.Throws<InvalidOperationException>(() => sim.EndDay());
            Assert.AreEqual(before, Fingerprint(sim));

            ClearOverflow(sim);

            Assert.AreEqual(DomainError.None, sim.CanEndDay());
            Assert.DoesNotThrow(() => sim.EndDay());
        }

        [Test]
        public void Expand_WithoutGold_IsNotEnoughGoldAndCostsNothing()
        {
            var sim = NewSim(p: new SimulationParameters { InitialPlayerGold = 10 });

            Assert.AreEqual(DomainError.NotEnoughGold, sim.CanExpand(ExpansionZone.Workshop, 1));
            Assert.AreEqual(DomainError.InvalidQuantity, sim.CanExpand(ExpansionZone.Workshop, 0));
            Assert.Throws<InvalidOperationException>(() => sim.Expand(ExpansionZone.Workshop, 1));
            Assert.AreEqual(0, sim.ExpansionSpentTotal);
        }

        #endregion

        #region 영업 개시

        [Test]
        public void OpenBusiness_SellsFromTheCounterAndCrafts()
        {
            // CompetitorInitialShelf의 기본값은 Step 4에서 식량 100이 됐다 — 진열대가 빈 기획서 값을 명시적으로 고정한다
            // (아니면 경쟁 상점이 식량 수요를 나눠 가져 "플레이어가 20개 다 판다"가 성립하지 않는다).
            var sim = NewSim(p: new SimulationParameters { CompetitorInitialShelf = new int[ItemIds.Count] });
            sim.Shop.AddToWarehouse(ItemId.Rations, 20);
            sim.SetCounter(ItemId.Rations, 20);
            int herbQty = Math.Min(10, sim.RemainingQuotaOf(ItemId.Herb));
            Assert.Greater(herbQty, 0);
            sim.Buy(ItemId.Herb, herbQty);
            sim.LoadWorkshop(ItemId.Herb, herbQty);
            int rationPrice = sim.CurrentQuote[ItemId.Rations].Price;
            long goldBefore = sim.Shop.Gold;

            var result = sim.OpenBusiness();

            Assert.AreEqual(DayStage.Settlement, sim.Stage);
            Assert.AreSame(result, sim.LastBusiness);
            Assert.AreEqual(20, result.Purchase.PlayerSold[ItemId.Rations], "모험가는 식량부터 산다");
            Assert.AreEqual((long)20 * rationPrice, result.Purchase.PlayerRevenue);
            Assert.AreEqual(20, sim.Adventurers.RationsToday);
            Assert.AreEqual(0, sim.Shop.CounterOf(ItemId.Rations));
            Assert.AreEqual(70, result.UpkeepPaid, "BaseUpkeep 20 + 창고 100 · 0.5");
            Assert.AreEqual(0, result.UpkeepUnpaid);
            Assert.AreEqual(goldBefore + result.Purchase.PlayerRevenue - result.UpkeepPaid, sim.Shop.Gold);

            Assert.AreEqual(herbQty, result.Craft.Crafted[ItemId.Potion], "약초 1개 → 포션 1개");
            Assert.AreEqual(0, result.Purchase.PlayerSold[ItemId.Potion], "오늘 만든 건 오늘 팔리지 않는다");
            Assert.AreEqual(herbQty, sim.Shop.WarehouseOf(ItemId.Potion), "제작된 완제품은 창고로 들어온다");
            Assert.AreEqual(0, sim.Shop.CounterOf(ItemId.Potion));
            Assert.Greater(result.CompetitorCrafted.Total, 0, "경쟁 상점도 정산에서 만든다");
            AssertConserved(sim, "OpenBusiness");
        }

        [Test]
        public void OpenBusiness_UnpaidUpkeepIsReportedNotDebt()
        {
            var sim = NewSim(p: new SimulationParameters { InitialPlayerGold = 30 });

            var result = sim.OpenBusiness();

            Assert.AreEqual(30, result.UpkeepPaid);
            Assert.AreEqual(40, result.UpkeepUnpaid);
            Assert.AreEqual(0, sim.Shop.Gold);
            AssertConserved(sim, "unpaid upkeep");
        }

        #endregion

        #region 하루 종료

        [Test]
        public void EndDay_AdvancesTheDayAndPostsANewQuote()
        {
            var sim = NewSim();
            var p = sim.Parameters;
            long danger = sim.Dungeon.Danger;
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.AreEqual(2, sim.Day);
            Assert.AreEqual(2, sim.CurrentQuote.Day);
            Assert.AreEqual(DayStage.Trading, sim.Stage);
            Assert.AreSame(night, sim.LastNight);
            Assert.AreEqual(1, night.Day, "Day는 끝난 날");
            Assert.AreEqual(danger, night.DangerBefore);
            Assert.AreEqual(sim.Dungeon.Danger, night.DangerAfter);
            long reduced = danger - (long)Math.Floor(danger * p.DangerReductionOf(night.Combat.Grade));
            Assert.AreEqual(reduced + DungeonState.Regen(1, p), night.DangerAfter, "감소 다음에 Regen(끝난 날)");
            Assert.AreEqual(-1, night.FiredEventId);
            Assert.IsEmpty(night.Rumours);

            foreach (var m in ItemIds.Materials)
            {
                int price = sim.CurrentQuote[m].Price;
                int basePrice = p.BaseBuyPriceOf(m);
                Assert.GreaterOrEqual(price, (int)Math.Ceiling(basePrice * p.PriceFloor));
                Assert.LessOrEqual(price, (int)Math.Floor(basePrice * p.PriceCeiling));
                Assert.AreEqual(price - p.BaseBuyPriceOf(m), sim.CurrentQuote[m].Delta, "Delta는 어제 시세 대비");
            }
            AssertConserved(sim, "EndDay");
        }

        [Test]
        public void EndDay_ManaGoldAndLivingCostFollowTheGrade()
        {
            var sim = NewSim();
            var p = sim.Parameters;
            long danger = sim.Dungeon.Danger;
            long cashBefore = sim.Adventurers.Cash;
            long compBefore = sim.Competitor.Cash;
            int n = sim.Adventurers.Population;
            sim.OpenBusiness();
            long cashAfterBusiness = sim.Adventurers.Cash;
            long compAfterBusiness = sim.Competitor.Cash;
            var night = sim.EndDay();

            Assert.AreEqual(AdventurerMarket.ManaGold(night.Combat.Grade, danger, p), night.ManaGold, "감소 전 위험도로 계산");
            if (night.Combat.Grade == OutcomeGrade.Fail)
                Assert.AreEqual(0, night.ManaGold);
            Assert.AreEqual(night.ManaGold, sim.ManaGoldTotal);
            Assert.AreEqual(night.LivingCost, sim.LivingCostTotal);
            Assert.AreEqual(Math.Min(cashAfterBusiness + night.ManaGold, (long)n * p.LivingCostPerCapita), night.LivingCost);
            Assert.GreaterOrEqual(cashBefore, 0);
            Assert.GreaterOrEqual(compBefore, 0);
            Assert.GreaterOrEqual(compAfterBusiness, 0);
        }

        [Test]
        public void RngDraws_AreFixedPerPhase()
        {
            var rng = new DrawCountingRandom(7);
            var sim = new EconomySimulation(SimulationParameters.Default, rng);

            sim.Initialize();
            Assert.AreEqual(4, rng.Draws, "Initialize: 공급 비율 4회");

            sim.Buy(ItemId.IronOre, Math.Min(3, sim.RemainingQuotaOf(ItemId.IronOre)));
            sim.Shop.AddToWarehouse(ItemId.Rations, 5);
            sim.SetCounter(ItemId.Rations, 5);
            sim.Expand(ExpansionZone.Counter, 5);
            sim.ResearchProduct(ItemId.IronSword);
            sim.OpenBusiness();
            Assert.AreEqual(4, rng.Draws, "명령과 OpenBusiness는 뽑지 않는다");

            sim.EndDay();
            Assert.AreEqual(4 + 3 + 4, rng.Draws, "EndDay: 전투 3 + 이벤트 0 + 공급 4 + 소문 0(문구 없음)");
        }

        #endregion

        #region 습격 · 수리

        // 습격이 나올 때까지 하루씩 돌린다. 매일 창고에 철광석을 채워 손실이 0이 아니게 한다.
        static NightResult PlayUntilRaid(EconomySimulation sim, out int oreBeforeNight)
        {
            for (int day = 0; day < 120; day++)
            {
                sim.Shop.AddToWarehouse(ItemId.IronOre, 40);
                ClearOverflow(sim);
                sim.OpenBusiness();
                ClearOverflow(sim);
                oreBeforeNight = sim.Shop.WarehouseOf(ItemId.IronOre);
                var night = sim.EndDay();
                if (night.Combat.RaidTriggered) return night;
            }
            Assert.Fail("120일 안에 습격이 나오지 않았다");
            oreBeforeNight = 0;
            return null;
        }

        [Test]
        public void Raid_LeavesTheWarehouseDamagedAndLootsThirtyPercent()
        {
            var sim = NewSim(seed: 3, p: Hostile());
            Assert.IsFalse(sim.Shop.WarehouseDamaged);

            var night = PlayUntilRaid(sim, out int oreBefore);

            Assert.IsTrue(night.Raid.NewlyDamaged);
            Assert.IsTrue(sim.Shop.WarehouseDamaged);
            int looted = night.Raid.Looted[ItemId.IronOre];
            Assert.AreEqual((int)Math.Floor(oreBefore * 0.30), looted);
            Assert.Greater(looted, 0);
            Assert.AreEqual(oreBefore - looted, sim.Shop.WarehouseOf(ItemId.IronOre));
            Assert.AreEqual(OutcomeGrade.Fail, night.Combat.Grade, "습격은 실패한 밤에만");
            AssertConserved(sim, "Raid");
        }

        [Test]
        public void NoRaid_MeansADefaultRaidLoss()
        {
            var sim = NewSim(seed: 5);
            sim.OpenBusiness();

            var night = sim.EndDay();

            if (!night.Combat.RaidTriggered)
            {
                Assert.IsTrue(night.Raid.IsQuiet);
                Assert.AreEqual(0, night.Raid.TotalLooted);
            }
        }

        [Test]
        public void ScheduledRepair_IsPaidNowAndAppliedTheNextMorning()
        {
            var sim = NewSim(seed: 3, p: Hostile());
            PlayUntilRaid(sim, out _);
            long repairCost = sim.Shop.RepairCost;
            long gold = sim.Shop.Gold;
            Assert.GreaterOrEqual(gold, repairCost, "테스트 전제: 수리비는 있다");

            Assert.AreEqual(DomainError.None, sim.CanScheduleRepair());
            long paid = sim.ScheduleRepair();

            Assert.AreEqual(repairCost, paid);
            Assert.AreEqual(gold - paid, sim.Shop.Gold);
            Assert.AreEqual(paid, sim.RepairSpentTotal);
            Assert.IsTrue(sim.Shop.RepairScheduled);
            Assert.IsTrue(sim.Shop.WarehouseDamaged, "복구는 다음 날 아침이다");
            Assert.AreEqual(DomainError.AlreadyScheduled, sim.CanScheduleRepair());
            AssertConserved(sim, "ScheduleRepair");

            PlayDay(sim);

            Assert.IsFalse(sim.Shop.WarehouseDamaged, "다음 날 아침에 복구됐다(같은 밤 습격이 있어도 그 뒤에 반영된다)");
            Assert.IsFalse(sim.Shop.RepairScheduled);
            AssertConserved(sim, "repair applied");
        }

        #endregion

        #region 결정성 · 보존 · 안정성

        static List<string> RunScripted(int seed, int days)
        {
            var sim = NewSim(seed, phrases: Phrases, events: Events);
            var log = new List<string>();
            for (int i = 0; i < days; i++)
            {
                PlayDay(sim, ScriptedTrading);
                log.Add(DaySnapshot(sim));
            }
            return log;
        }

        [Test]
        public void SameSeedAndScript_ProduceIdenticalRuns()
        {
            var a = RunScripted(20260911, 200);
            var b = RunScripted(20260911, 200);

            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
                Assert.AreEqual(a[i], b[i], $"{i + 1}일차 다음 아침에서 갈라졌다");
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentRuns()
        {
            var a = RunScripted(1, 30);
            var b = RunScripted(2, 30);

            CollectionAssert.AreNotEqual(a, b);
        }

        [Test]
        public void PlayerActions_DoNotShiftTheRandomStream()
        {
            // 전투력이 달라지므로 두 세계의 등급 열까지 같을 수는 없다. 하지만 난수 소비 횟수만은 행동과 무관하다.
            var idleRng = new DrawCountingRandom(11);
            var busyRng = new DrawCountingRandom(11);
            var idle = new EconomySimulation(SimulationParameters.Default, idleRng);
            var busy = new EconomySimulation(SimulationParameters.Default, busyRng);
            idle.Initialize();
            busy.Initialize();

            for (int i = 0; i < 40; i++)
            {
                PlayDay(idle);
                PlayDay(busy, ScriptedTrading);
                Assert.AreEqual(idleRng.Draws, busyRng.Draws, $"{i + 1}일차: 행동이 rng 소비 수를 바꿨다");
            }
        }

        [TestCase(300, 1, false)]
        [TestCase(300, 2, true)]
        public void ScriptedPlayer_KeepsGoldConservedEveryDay(int days, int seed, bool hostile)
        {
            var sim = NewSim(seed, hostile ? Hostile() : null, Phrases, Events);
            bool anyEvent = false;

            for (int i = 0; i < days; i++)
            {
                ScriptedTrading(sim);
                AssertConserved(sim, $"day {sim.Day} trading");
                ClearOverflow(sim);
                sim.OpenBusiness();
                AssertConserved(sim, $"day {sim.Day} business");
                ClearOverflow(sim);
                var night = sim.EndDay();
                AssertConserved(sim, $"day {night.Day} night");
                anyEvent |= night.FiredEventId >= 0;
            }

            Assert.Greater(sim.ExpansionSpentTotal, 0, "스크립트가 확장을 했어야 한다");
            Assert.Greater(sim.ResearchSpentTotal, 0, "스크립트가 연구를 했어야 한다");
            Assert.Greater(sim.UpkeepPaidTotal, 0);
            Assert.Greater(sim.LivingCostTotal, 0);
            Assert.IsTrue(anyEvent, "이벤트 경로가 한 번은 돌았어야 한다");
            if (hostile) Assert.Greater(sim.RepairSpentTotal, 0, "습격이 잦은 설정에서는 수리도 했어야 한다");
            else Assert.Greater(sim.ManaGoldTotal, 0);
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }

        [Test]
        public void IdleRunOfAThousandDays_NeverThrowsAndNeverGoesNegativeOrNaN()
        {
            var sim = NewSim(9, phrases: Phrases, events: Events);

            for (int i = 0; i < 1000; i++)
            {
                NightResult night = null;
                Assert.DoesNotThrow(() => night = PlayDay(sim), $"{i + 1}일차");

                Assert.GreaterOrEqual(sim.Dungeon.Danger, 0, "Danger");
                Assert.GreaterOrEqual(sim.Adventurers.Population, 0, "N");
                Assert.GreaterOrEqual(sim.Adventurers.Cash, 0, "adventurer cash");
                Assert.GreaterOrEqual(sim.Competitor.Cash, 0, "competitor cash");
                Assert.GreaterOrEqual(sim.Shop.Gold, 0, "player gold");
                Assert.IsFalse(double.IsNaN(night.Combat.Ratio) || double.IsInfinity(night.Combat.Ratio), "ratio");
                Assert.IsFalse(double.IsNaN(night.Combat.CpTotal), "cpTotal");
                foreach (var item in AllItems)
                {
                    Assert.GreaterOrEqual(sim.CurrentQuote[item].Price, 1, $"{item} price");
                }
                AssertConserved(sim, $"idle day {i + 1}");
            }
        }

        #endregion
    }
}
