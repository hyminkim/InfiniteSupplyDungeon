using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §2.2 순서표 ①~⑪, §2.3 1일 차 특례를 오케스트레이터 수준에서 검증한다. 공식 자체는 Engine/* 테스트의 몫이다.
    [TestFixture]
    public class EconomySimulationTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        #region 1일 차 (§2.3)

        [Test]
        public void Initialize_Day1_MarketSupplyMatchesTheSpecNumbers()
        {
            var sim = DomainTestFactory.Sim();

            // Supply_value = 20 × 250 = 5,000 → 총량 마석 15 / 고기 7 / 약초 10 / 철광석 6 / 가죽 7(내림). 쿼터 폐지로 전량이 시장 물량이다.
            Assert.AreEqual(15, sim.RemainingMarketSupplyOf(ItemId.ManaStone));
            Assert.AreEqual(7, sim.RemainingMarketSupplyOf(ItemId.Foodstuff));
            Assert.AreEqual(10, sim.RemainingMarketSupplyOf(ItemId.Herb));
            Assert.AreEqual(6, sim.RemainingMarketSupplyOf(ItemId.IronOre));
            Assert.AreEqual(7, sim.RemainingMarketSupplyOf(ItemId.Leather));
            Assert.AreEqual(0, sim.RemainingMarketSupplyOf(ItemId.Potion), "완제품은 시장 매물이 없다");
        }

        [Test]
        public void Initialize_Day1_GuildHasNotBoughtAnythingYet()
        {
            var sim = DomainTestFactory.Sim();

            // 길드 매입은 영업 뒤(⑦-1)로 옮겨졌다 — 1일 차 아침에는 금고·재고·모험가 자금이 초기값 그대로다.
            Assert.AreEqual(10000, sim.Guild.Gold);
            Assert.AreEqual(30000, sim.Adventurers.Cash);
            Assert.AreEqual(0, sim.MagicIssuedTotal);
            foreach (var raw in ItemIds.Materials)
            {
                Assert.AreEqual(0, sim.Guild.RawStockOf(raw), raw.ToString());
                Assert.AreEqual(0, sim.Guild.BacklogOf(raw), raw.ToString());
            }
        }

        [Test]
        public void Initialize_PlayerWarehouseHoldsTheStartingStock()
        {
            var sim = DomainTestFactory.Sim(1, null, null, keepStartStock: true);

            Assert.AreEqual(8, sim.Shop.WarehouseOf(ItemId.Rations));
            Assert.AreEqual(4, sim.Shop.WarehouseOf(ItemId.Potion));
            Assert.AreEqual(4, sim.Shop.WarehouseOf(ItemId.IronSword));
            Assert.AreEqual(4, sim.Shop.WarehouseOf(ItemId.LeatherArmor));
            foreach (var raw in ItemIds.Materials) Assert.AreEqual(0, sim.Shop.WarehouseOf(raw), raw.ToString());
            Assert.AreEqual(sim.TotalGold, sim.InitialTotalGold, "물건만 있고 통화는 그대로");
        }

        [Test]
        public void OpenBusiness_GuildBuysWhatThePlayerLeft_AfterTheSales_AndDeliversTheMagic()
        {
            var sim = DomainTestFactory.Sim();
            var quote = sim.CurrentQuote;
            sim.Buy(ItemId.Herb, 4); // 약초 10 중 4를 플레이어가 먼저 산다
            long guildBefore = sim.Guild.Gold;

            var result = sim.OpenBusiness();

            // 길드는 남은 물량(시장 − 플레이어 매입) 중 필요한 만큼만 사고(안 산 건 이월), 마석은 남은 15개를 전량 시세로 사서 같은 값에 납품한다(금고 순변동 0).
            long mana = 15L * quote[ItemId.ManaStone].Price;
            Assert.AreEqual(mana, sim.MagicIssuedTotal, "마석 15개 × 오늘 마석 시세");
            Assert.AreEqual(0, sim.Guild.BacklogOf(ItemId.ManaStone));
            long recipeSpend = 0;
            foreach (var raw in ItemIds.Materials)
            {
                if (raw == ItemId.ManaStone) continue;
                int leftover = sim.TodayMining.Market[(int)raw] - (raw == ItemId.Herb ? 4 : 0);
                int bought = leftover - sim.Guild.BacklogOf(raw);
                Assert.GreaterOrEqual(bought, 0, raw.ToString());
                recipeSpend += bought * (long)quote[raw].Price;
            }
            Assert.AreEqual(guildBefore + result.Market.GuildRevenue - recipeSpend, sim.Guild.Gold);
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }

        [Test]
        public void OpenBusiness_GuildBudgetIsGoldMinusEscrow_UnboughtRawBecomesTomorrowsBacklog()
        {
            // 예산 0: 길드 금고가 비어 있고 완제품 판매 수입도 없다(모험가 자금 0).
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { InitialGuildGold = 0, InitialMarketCash = 0, CombatNoise = 0, RumourFalseRate = 0 });
            sim.Buy(ItemId.Herb, 4);

            sim.OpenBusiness();

            Assert.AreEqual(6, sim.Guild.BacklogOf(ItemId.Herb), "시장 10 − 플레이어 4 = 6을 못 사서 이월");
            Assert.AreEqual(6, sim.Guild.BacklogOf(ItemId.IronOre));
            Assert.AreEqual(0, sim.Guild.BacklogOf(ItemId.ManaStone), "마석은 예산과 무관하게 전량 산다(사는 값 그대로 납품받아 예산 중립)");
            Assert.AreEqual(15L * sim.CurrentQuote[ItemId.ManaStone].Price, sim.MagicIssuedTotal);

            sim.EndDay();
            Assert.AreEqual(sim.TodayMining.Total[(int)ItemId.Herb] + 6, sim.TodayMining.Market[(int)ItemId.Herb], "이월분이 내일 시장 물량에 다시 올라온다");
        }

        [Test]
        public void Initialize_Day1_PricesFollowTheDemandCurve_WithNoDelta()
        {
            var sim = DomainTestFactory.Sim();
            var q = sim.CurrentQuote;

            Assert.AreEqual(1, q.Day);
            // 상인 지수 = (12,000 / 20) / (0.25 × 2,100) = 8/7, N = 20. 필요 원료: 철 40 / 가죽 60 / 약초 10 / 고기 40/3, 시장: 6 / 7 / 10 / 7, 마석 15 vs 0.5 × 20.
            Assert.AreEqual(311, q[ItemId.IronOre].Price, "150 × 8/7 × exp(−0.7 × (6/40 − 1))");
            Assert.AreEqual(212, q[ItemId.Leather].Price);
            Assert.AreEqual(114, q[ItemId.Herb].Price, "시장 10 = 필요 10 → 배율 1");
            Assert.AreEqual(159, q[ItemId.Foodstuff].Price);
            Assert.AreEqual(141, q[ItemId.ManaStone].Price, "200 × exp(−0.7 × (15/10 − 1)) — 지수 없음");
            foreach (var raw in ItemIds.Materials) Assert.AreEqual(0, q[raw].Delta, raw.ToString());
            foreach (var product in ItemIds.Products)
            {
                Assert.AreEqual(0, q[product].Delta, product.ToString());
                Assert.AreEqual(0, q[product].MarketStock, product.ToString());
            }
            Assert.AreEqual(15, q[ItemId.ManaStone].MarketStock);
            Assert.AreEqual(7, q[ItemId.Foodstuff].MarketStock);
        }

        [Test]
        public void Initialize_Day1_StartsInTradingWithNoPreviousNight()
        {
            var sim = DomainTestFactory.Sim();

            Assert.AreEqual(1, sim.Day);
            Assert.AreEqual(DayStage.Trading, sim.Stage);
            Assert.IsNull(sim.Dungeon.LastResult);
            Assert.AreEqual(8000.0, sim.Dungeon.Hp, 1e-9, "첫 던전: 32 × 250");
            Assert.AreEqual(1, sim.Dungeon.DungeonNumber);
            Assert.IsFalse(sim.IsGameOver);
            Assert.IsNull(sim.LastBusiness);
            Assert.AreEqual(0, sim.LastNight.Day);
            Assert.AreEqual(0, sim.TodayRumourSpecs.Count, "사건 레이어가 없으면 공시도 없다");
            Assert.AreEqual(250.0, sim.Dungeon.Danger);
            Assert.AreEqual(sim.TotalGold, sim.InitialTotalGold + sim.MagicIssuedTotal);
        }

        [Test]
        public void Initialize_CalledTwice_Throws()
        {
            var sim = DomainTestFactory.Sim();

            Assert.Throws<InvalidOperationException>(() => sim.Initialize());
        }

        [Test]
        public void BeforeInitialize_CommandsAreRejected_AndQuoteThrows()
        {
            var sim = new EconomySimulation(P, new Random(1));

            Assert.AreEqual(DomainError.WrongStage, sim.CanBuy(ItemId.Herb, 1));
            Assert.AreEqual(DomainError.WrongStage, sim.CanOpenBusiness());
            Assert.AreEqual(DomainError.WrongStage, sim.CanEndDay());
            Assert.Throws<InvalidOperationException>(() => { var _ = sim.CurrentQuote; });
        }

        [Test]
        public void Constructor_RejectsNulls()
        {
            Assert.Throws<ArgumentNullException>(() => new EconomySimulation(null, new Random(1)));
            Assert.Throws<ArgumentNullException>(() => new EconomySimulation(P, null));
        }

        #endregion

        #region 단계 검사

        [Test]
        public void Stage_BeforeOpening_EndDayIsWrongStage()
        {
            var sim = DomainTestFactory.Sim();

            Assert.AreEqual(DomainError.WrongStage, sim.CanEndDay());
            Assert.Throws<InvalidOperationException>(() => sim.EndDay());
        }

        [Test]
        public void Stage_AfterOpening_TradingCommandsAreWrongStage()
        {
            var sim = DomainTestFactory.Sim();
            sim.Buy(ItemId.Herb, 2);
            sim.OpenBusiness();

            Assert.AreEqual(DayStage.Settlement, sim.Stage);
            Assert.AreEqual(DomainError.WrongStage, sim.CanBuy(ItemId.Herb, 1));
            Assert.AreEqual(DomainError.WrongStage, sim.CanLoadWorkshop(ItemId.Herb, 1));
            Assert.AreEqual(DomainError.WrongStage, sim.CanOpenBusiness());
            Assert.Throws<InvalidOperationException>(() => sim.Buy(ItemId.Herb, 1));
            Assert.Throws<InvalidOperationException>(() => sim.OpenBusiness());
            Assert.AreEqual(DomainError.None, sim.CanEndDay());
        }

        [Test]
        public void Stage_DiscardAndRepair_AreAllowedInBothStages()
        {
            var sim = DomainTestFactory.Sim();
            sim.Buy(ItemId.Herb, 3);

            Assert.AreEqual(DomainError.None, sim.CanDiscard(ItemId.Herb, 1), "Trading");
            sim.OpenBusiness();
            Assert.AreEqual(DomainError.None, sim.CanDiscard(ItemId.Herb, 1), "Settlement");
            sim.Discard(ItemId.Herb, 1);
            Assert.AreEqual(2, sim.Shop.WarehouseOf(ItemId.Herb));
            Assert.AreEqual(DomainError.NothingToRepair, sim.CanRepair(), "손상이 없으면 수리할 것이 없다");
        }

        [Test]
        public void Stage_SetCounterIsAllowedInSettlement_ForWarehouseClearance()
        {
            var sim = DomainTestFactory.Sim();
            sim.Buy(ItemId.Herb, 6);
            sim.LoadWorkshop(ItemId.Herb, 6);
            sim.OpenBusiness();

            Assert.AreEqual(12, sim.Shop.WarehouseOf(ItemId.Potion));
            Assert.AreEqual(DomainError.None, sim.CanSetCounter(ItemId.Potion, 12));
            sim.SetCounter(ItemId.Potion, 12);
            Assert.AreEqual(12, sim.Shop.CounterOf(ItemId.Potion));
        }

        #endregion

        #region 매입 한도 (§5.5-1)

        [Test]
        public void Buy_AboveTodaysRemainingMarketSupply_IsMarketSupplyExceeded()
        {
            var sim = DomainTestFactory.Sim();

            Assert.AreEqual(DomainError.MarketSupplyExceeded, sim.CanBuy(ItemId.Herb, 11), "오늘 약초 시장 물량은 10");
            Assert.Throws<InvalidOperationException>(() => sim.Buy(ItemId.Herb, 11));

            sim.Buy(ItemId.Herb, 8);
            Assert.AreEqual(2, sim.RemainingMarketSupplyOf(ItemId.Herb));
            Assert.AreEqual(2, sim.CurrentQuote[ItemId.Herb].MarketStock, "시세표의 매물도 줄어든다");
            Assert.AreEqual(DomainError.MarketSupplyExceeded, sim.CanBuy(ItemId.Herb, 3));
            Assert.AreEqual(DomainError.None, sim.CanBuy(ItemId.Herb, 2));
            sim.Buy(ItemId.Herb, 2);
            Assert.AreEqual(0, sim.RemainingMarketSupplyOf(ItemId.Herb));
            Assert.AreEqual(DomainError.MarketSupplyExceeded, sim.CanBuy(ItemId.Herb, 1));
        }

        [Test]
        public void Buy_PaymentGoesFromThePlayerToTheAdventurers()
        {
            var sim = DomainTestFactory.Sim();
            long goldBefore = sim.Shop.Gold, cashBefore = sim.Adventurers.Cash;

            long expected = 3L * sim.CurrentQuote[ItemId.IronOre].Price;
            long cost = sim.Buy(ItemId.IronOre, 3);

            Assert.AreEqual(expected, cost);
            Assert.AreEqual(933, cost, "철광석 시세 311 × 3");
            Assert.AreEqual(goldBefore - cost, sim.Shop.Gold);
            Assert.AreEqual(cashBefore + cost, sim.Adventurers.Cash);
            Assert.AreEqual(3, sim.Shop.WarehouseOf(ItemId.IronOre));
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }

        [Test]
        public void Buy_RejectsBadInput_NotEnoughGold_AndFullWarehouse()
        {
            var sim = DomainTestFactory.Sim();

            Assert.AreEqual(DomainError.InvalidQuantity, sim.CanBuy(ItemId.Herb, 0));
            Assert.AreEqual(DomainError.NotAMaterial, sim.CanBuy(ItemId.Potion, 1));

            // 2000G로 고기 7(159 × 7 = 1,113) + 약초 4(114 × 4 = 456)를 사면 431G가 남아 가죽(212)은 2개까지만 산다.
            sim.Buy(ItemId.Foodstuff, 7);
            sim.Buy(ItemId.Herb, 4);
            Assert.AreEqual(431, sim.Shop.Gold);
            Assert.AreEqual(DomainError.NotEnoughGold, sim.CanBuy(ItemId.Leather, 3));
            Assert.AreEqual(DomainError.None, sim.CanBuy(ItemId.Leather, 2));

            var tiny = DomainTestFactory.Sim(1, new SimulationParameters { InitialCapWarehouse = 5 });
            Assert.AreEqual(DomainError.WouldOverflow, tiny.CanBuy(ItemId.Foodstuff, 6), "창고 빈 자리 5를 넘는다");
            Assert.AreEqual(DomainError.None, tiny.CanBuy(ItemId.Foodstuff, 5));
        }

        [Test]
        public void Buy_ManaStoneIsBuyable()
        {
            var sim = DomainTestFactory.Sim();

            Assert.AreEqual(DomainError.None, sim.CanBuy(ItemId.ManaStone, 2));
            sim.Buy(ItemId.ManaStone, 2);

            Assert.AreEqual(2, sim.Shop.WarehouseOf(ItemId.ManaStone));
            Assert.AreEqual(2000 - 2 * 141, sim.Shop.Gold, "마석 시세 141 × 2");
        }

        #endregion

        #region 창고 과적 (§5.7-2)

        [Test]
        public void Overflow_BlocksOpenBusiness_UntilCleared()
        {
            var sim = DomainTestFactory.Sim();
            sim.Shop.AddToWarehouse(ItemId.Herb, 60); // 용량 50 초과 — 습격으로 용량이 줄어든 상황의 대용

            Assert.AreEqual(10, sim.Shop.Overflow);
            Assert.AreEqual(DomainError.OverflowNotCleared, sim.CanOpenBusiness());
            Assert.Throws<InvalidOperationException>(() => sim.OpenBusiness());

            sim.Discard(ItemId.Herb, 10);
            Assert.AreEqual(DomainError.None, sim.CanOpenBusiness());
        }

        [Test]
        public void Overflow_AfterCraftedGoodsArrive_BlocksEndDay_UntilCleared()
        {
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { InitialCapWarehouse = 10 });
            sim.Buy(ItemId.Herb, 6);
            sim.LoadWorkshop(ItemId.Herb, 6);

            sim.OpenBusiness(); // 약초 6 → 포션 12가 창고(용량 10)에 입고된다

            Assert.AreEqual(2, sim.Shop.Overflow);
            Assert.AreEqual(2, sim.LastBusiness.PlayerCrafted.OverflowAfter);
            Assert.AreEqual(DomainError.OverflowNotCleared, sim.CanEndDay());
            Assert.Throws<InvalidOperationException>(() => sim.EndDay());

            sim.Discard(ItemId.Potion, 2);
            Assert.AreEqual(DomainError.None, sim.CanEndDay());
            Assert.DoesNotThrow(() => sim.EndDay());
        }

        #endregion

        #region 영업 개시 (⑦~⑨)

        [Test]
        public void OpenBusiness_Day1_AdventurersBuyFromTheGuild_WithinTheirBudget()
        {
            var sim = DomainTestFactory.Sim();
            long cashBefore = sim.Adventurers.Cash;

            var result = sim.OpenBusiness();

            foreach (var product in ItemIds.Products)
                Assert.AreEqual(product == ItemId.Rations ? 40 : 20, result.Market.Demand[(int)product], product + " 수요(맨몸 시작, 식량은 N × 2일)");
            Assert.Greater(result.Market.Sold(ItemId.Rations), 0);
            Assert.AreEqual(result.Market.Sold(ItemId.IronSword), sim.Adventurers.EquippedWeapons, "산 철검이 착용 장비가 된다");
            Assert.AreEqual(result.Market.Sold(ItemId.LeatherArmor), sim.Adventurers.EquippedArmors);
            Assert.AreEqual(result.Market.Sold(ItemId.Potion), sim.Adventurers.HeldPotion);
            Assert.GreaterOrEqual(sim.Adventurers.Cash, cashBefore - result.Market.TotalRevenue, "길드의 영업 후 원재료 매입 대금이 다시 들어온다");
            Assert.AreEqual(result.Market.Sold(ItemId.Rations), sim.Adventurers.HeldRations, "산 식량은 보유 식량이 된다");
            Assert.AreEqual(0, result.Market.SoldPlayer[(int)ItemId.IronSword], "플레이어는 매대가 비어 있다");
            Assert.AreEqual(0, result.PlayerRevenue);
        }

        [Test]
        public void OpenBusiness_Day1_WithAmpleAdventurerCash_GuildStockCoversEveryoneFully()
        {
            // 길드 초기 재고는 장비·포션 12, 식량 8이라 20명 전원 수요에는 못 미친다. 예산이 넉넉하면 길드 재고가 전부 팔린다.
            var rich = new SimulationParameters { InitialMarketCash = 100000, CombatNoise = 0, RumourFalseRate = 0 };
            var sim = DomainTestFactory.Sim(1, rich);

            var result = sim.OpenBusiness();

            Assert.AreEqual(12, sim.Adventurers.EquippedWeapons);
            Assert.AreEqual(12, sim.Adventurers.EquippedArmors);
            Assert.AreEqual(12, sim.Adventurers.HeldPotion);
            Assert.AreEqual(8, sim.Adventurers.HeldRations);
            foreach (var product in ItemIds.Products)
                Assert.AreEqual(product == ItemId.Rations ? 8 : 12, result.Market.SoldGuild[(int)product], product.ToString());
            Assert.AreEqual(1.0, result.Market.ProductCR[(int)ItemId.IronSword], 1e-12, "공급이 전부 팔렸다");
        }

        [Test]
        public void OpenBusiness_GuildCraftsTowardsItsTargetStockTheSameDay_AndKeepsTheRawLeft()
        {
            var sim = DomainTestFactory.Sim();

            var result = sim.OpenBusiness();

            // 플레이어가 안 샀으니 시장 물량 철광석 6 / 가죽 7 / 약초 10 / 고기 7이 그대로 남는다. 목표 재고 = 오늘 수요 × 1.0(식량은 인구 20), 길드 재고는 전부 팔려 0이므로 필요량 = 목표.
            // 필요 원료는 철광석 20 / 가죽 21 / 약초 10 / 고기 7이라 시장 물량보다 많거나 같다 — 남은 물량을 전부 산다.
            // 철검 ⌊6/2⌋ = 3회, 갑옷 ⌊7/3⌋ = 2회(가죽 1개 남음), 포션 10회(약초 10개로 정확히), 식량 7회(고기 7개로 정확히).
            Assert.AreEqual(3, result.GuildCrafted[ItemId.IronSword]);
            Assert.AreEqual(2, result.GuildCrafted[ItemId.LeatherArmor]);
            Assert.AreEqual(20, result.GuildCrafted[ItemId.Potion]);
            Assert.AreEqual(21, result.GuildCrafted[ItemId.Rations]);
            Assert.AreEqual(1, sim.Guild.RawStockOf(ItemId.Leather), "가공하고 남은 가죽은 폐기하지 않고 길드 원재료 재고로 남는다");
            Assert.AreEqual(0, sim.Guild.RawStockOf(ItemId.IronOre));
            Assert.AreEqual(0, sim.Guild.RawStockOf(ItemId.Herb));
            Assert.AreEqual(0, sim.Guild.RawStockOf(ItemId.Foodstuff));
        }

        [Test]
        public void OpenBusiness_PlayerCraftedGoodsArriveInTheWarehouse()
        {
            var sim = DomainTestFactory.Sim();
            sim.Buy(ItemId.IronOre, 3);
            sim.LoadWorkshop(ItemId.IronOre, 1);

            var result = sim.OpenBusiness();

            Assert.AreEqual(1, result.PlayerCrafted.Crafted[ItemId.IronSword]);
            Assert.AreEqual(1, sim.Shop.WarehouseOf(ItemId.IronSword));
            Assert.AreEqual(1, sim.Shop.WarehouseOf(ItemId.IronOre), "작업장에 올리지 않은 철광석 1개는 창고에 남는다");
        }

        [Test]
        public void OpenBusiness_PlayerSalesLandInShopGold_ExactlyAsReported()
        {
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { InitialMarketCash = 1_000_000 }); // 부유한 모험가: 습격 없는 성공 1일 차
            sim.Buy(ItemId.Herb, 6);
            sim.LoadWorkshop(ItemId.Herb, 6);
            sim.OpenBusiness();
            sim.EndDay();
            int stocked = sim.Shop.WarehouseOf(ItemId.Potion); // 성공한 밤이라 습격이 없다 → 12개
            Assert.Greater(stocked, 0);
            sim.SetCounter(ItemId.Potion, stocked);
            long goldBefore = sim.Shop.Gold;
            int price = sim.CurrentQuote[ItemId.Potion].Price;

            var result = sim.OpenBusiness();

            int sold = result.Market.SoldPlayer[(int)ItemId.Potion];
            Assert.Greater(sold, 0, "수요가 남아 있어 매대 물량이 일부 팔린다");
            Assert.AreEqual(sold * (long)price, result.Market.PlayerRevenue);
            Assert.AreEqual(goldBefore + result.PlayerRevenue, sim.Shop.Gold);
            Assert.AreEqual(stocked - sold, sim.Shop.CounterOf(ItemId.Potion));
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }

        [Test]
        public void OpenBusiness_StoresTodaysConsumptionRate_ForTomorrowsPrices()
        {
            // ⑨: 소화율과 완제품 시세가 전일 값으로 저장되고, 시세표는 오늘 값 그대로다.
            var sim = DomainTestFactory.Sim();
            var before = sim.CurrentQuote;

            sim.OpenBusiness();

            foreach (var product in ItemIds.Products)
                Assert.AreEqual(before[product].Price, sim.CurrentQuote[product].Price, "영업 중 시세는 고정");
        }

        [Test]
        public void OpenBusiness_UpkeepIsPaidAndCountedAsDestroyedMoney()
        {
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { MaintBase = 30 });

            var result = sim.OpenBusiness();

            Assert.AreEqual(30, result.MaintPaid);
            Assert.AreEqual(0, result.MaintUnpaid);
            Assert.AreEqual(30, sim.MaintPaidTotal);
            Assert.AreEqual(1970, sim.Shop.Gold);
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }

        [Test]
        public void OpenBusiness_UpkeepBeyondGold_PaysWhatThereIs()
        {
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { MaintBase = 5000 });

            var result = sim.OpenBusiness();

            Assert.AreEqual(2000, result.MaintPaid);
            Assert.AreEqual(3000, result.MaintUnpaid);
            Assert.AreEqual(0, sim.Shop.Gold);
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }

        #endregion

        #region 하루 종료 (⑩~⑪ → 다음 날 아침)

        [Test]
        public void EndDay_AdvancesToDay2_InTradingStage_WithTheNightRecorded()
        {
            var sim = DomainTestFactory.Sim();
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.AreEqual(2, sim.Day);
            Assert.AreEqual(DayStage.Trading, sim.Stage);
            Assert.AreEqual(2, sim.CurrentQuote.Day);
            Assert.AreEqual(1, night.Day);
            Assert.AreEqual(night.Day, sim.LastNight.Day);
            Assert.AreEqual(night.Grade, sim.Dungeon.LastResult);
            Assert.AreEqual(sim.Dungeon.Hp, night.HpAfter, 1e-9, "공략하지 못했으면 남은 체력이 그대로 이어진다");
            Assert.AreEqual(250.0, night.DangerBefore);
            Assert.AreEqual(sim.Dungeon.Danger, night.DangerAfter, 1e-12);
            Assert.AreEqual(sim.LastBusiness.Day, 1);
        }

        [Test]
        public void EndDay_WithFullGearOnDay1_IsTheSpecBaselineSuccess()
        {
            // §5.8: 1일 차 기준선(장비·포션·식량 완비) = 목표 직전 성공.
            // 경제 개편으로 시작 재고가 줄었으므로(길드 12/12/12/식량 8) 기준선 상황은 길드 시작 재고를 옛 값 16으로 올려 만든다.
            var full = new SimulationParameters
            {
                InitialMarketCash = 100000, CombatNoise = 0, RumourFalseRate = 0,
                InitialGuildProductStock = Arr.Ints((ItemId.IronSword, 16), (ItemId.LeatherArmor, 16), (ItemId.Potion, 16), (ItemId.Rations, 16)),
            };
            var sim = DomainTestFactory.Sim(1, full);
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.AreEqual(OutcomeGrade.Success, night.Grade);
            Assert.AreEqual(2.0, night.PopulationDelta, "성공이면 인구 +2");
            Assert.AreEqual(22.0, sim.Adventurers.Population);
            Assert.IsFalse(night.Raided);
            Assert.IsFalse(sim.Shop.WarehouseDamaged);
        }

        [Test]
        public void EndDay_WithNoGear_FailsAndTheWarehouseIsRaided()
        {
            // 수리비(10 × 50 = 500)를 못 내도록 소지금을 빠듯하게 둔다(499G).
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { InitialMarketCash = 0, InitialGuildGold = 0, InitialPlayerGold = 499, CombatNoise = 0, RumourFalseRate = 0 });
            sim.OpenBusiness();
            Assert.AreEqual(0, sim.Adventurers.EquippedWeapons, "예산 0이라 아무것도 못 샀다");

            var night = sim.EndDay();

            Assert.AreEqual(OutcomeGrade.Fail, night.Grade);
            Assert.IsTrue(night.Raided);
            Assert.IsTrue(night.Raid.NewlyDamaged);
            Assert.IsTrue(sim.Shop.WarehouseDamaged, "수리비를 못 내 손상된 채 남는다");
            Assert.IsTrue(night.Defeated);
            Assert.IsTrue(sim.IsDefeated);
            Assert.AreEqual(0, night.RepairPaid);
            Assert.AreEqual(20.0, sim.Adventurers.Population, "실패면 인구 정체");
            Assert.AreEqual(0.0, night.PopulationDelta);
            Assert.AreEqual(250.0, night.DangerAfter, "위험도는 던전을 공략할 때만 바뀐다");
            Assert.AreEqual(1, sim.Dungeon.FailsThisDungeon);
            Assert.AreEqual(2, sim.Dungeon.DayInDungeon);
            Assert.IsTrue(sim.IsDefeated);
            Assert.AreEqual(DefeatReason.RepairUnpaid, sim.Defeat, "수리비 패배는 기본 설정에서 게임 오버");
        }

        [Test]
        public void EndDay_Day2Supply_UsesTheDungeonDanger()
        {
            // 판단(§5.1): Supply_value = α × D_t. 위험도는 던전 안에서 안 바뀌므로 2일 차도 같은 D다(공략 못 한 밤).
            // α를 키우고 길드 금고를 넉넉히 줘서 이월(Backlog)이 끼지 않게 한 뒤, 2일 차 시장 물량을 식으로 재계산해 맞춘다.
            var p = new SimulationParameters { SupplyValueAlpha = 2000.0, InitialGuildGold = 2_000_000_000L };
            var sim = DomainTestFactory.Sim(1, p);
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.IsFalse(night.Cleared);
            Assert.AreEqual(night.DangerBefore, night.DangerAfter, "공략 전엔 위험도가 같다");
            double supply = p.SupplyValueAlpha * night.DangerBefore;
            foreach (var raw in ItemIds.Materials)
            {
                int total = (int)Math.Floor(supply * p.MaterialRatio[(int)raw] / p.BaseBuyPrice[(int)raw] + 1e-9);
                Assert.AreEqual(total, sim.TodayMining.Total[(int)raw], raw + ": 채굴량이 D로 정해진다");
                Assert.GreaterOrEqual(sim.RemainingMarketSupplyOf(raw), total, raw + ": 시장 물량 = 채굴량 + 이월분");
            }
        }

        [Test]
        public void EndDay_Day2Quote_ComparesWithYesterdaysPrices()
        {
            var sim = DomainTestFactory.Sim();
            var day1 = sim.CurrentQuote;
            sim.OpenBusiness();
            sim.EndDay();
            var day2 = sim.CurrentQuote;

            foreach (var id in new[] { ItemId.IronOre, ItemId.Leather, ItemId.Herb, ItemId.Foodstuff, ItemId.ManaStone,
                                       ItemId.IronSword, ItemId.LeatherArmor, ItemId.Potion, ItemId.Rations })
            {
                Assert.AreEqual(day2[id].Price - day1[id].Price, day2[id].Delta, id.ToString());
                Assert.GreaterOrEqual(day2[id].Price, 1, id.ToString());
            }
            Assert.AreNotEqual(0, day2[ItemId.IronOre].Delta, "일차가 바뀌면 원재료 시세가 움직인다");
        }

        [Test]
        public void Initialize_Day1Quote_FollowsTheDemandCurve_WithT0FromTheStartingBalances()
        {
            // 기본 파라미터 + 시작 재고 유지: T0 = (30,000 + 10,000 + 2,000) / 20 = 2,100.
            var sim = DomainTestFactory.Sim(1, new SimulationParameters(), keepStartStock: true);

            Assert.AreEqual(2100.0, sim.PurchasingPowerBase, 1e-9);
            Assert.AreEqual(493, sim.CurrentQuote[ItemId.IronSword].Price);
            Assert.AreEqual(493, sim.CurrentQuote[ItemId.LeatherArmor].Price);
            Assert.AreEqual(82, sim.CurrentQuote[ItemId.Potion].Price);
            Assert.AreEqual(72, sim.CurrentQuote[ItemId.Rations].Price);
        }

        [Test]
        public void EndDay_Day2Quote_IsTheDemandCurveOfTheMorningBalances()
        {
            // ④ 시세는 ① 채굴·③-1 만기 뒤의 잔고와 오늘 수요·공급으로 매긴다. 아침 이후 바뀐 것이 없으니 지금 상태가 곧 ④의 입력이다.
            var sim = DomainTestFactory.Sim();
            sim.OpenBusiness();
            sim.EndDay();
            var p = sim.Parameters;

            var need = MarketClearing.Demands(sim.Adventurers.Population, sim.Adventurers.EquippedWeapons, sim.Adventurers.EquippedArmors,
                sim.Adventurers.HeldPotion, sim.Adventurers.HeldRations, p.RationStockDays);
            double iAdv = (sim.Adventurers.Cash / 20.0) / (p.AdventurerMoneyShare * sim.PurchasingPowerBase);
            double iMerchant = ((sim.Guild.Gold + sim.Shop.Gold) / 20.0) / ((1 - p.AdventurerMoneyShare) * sim.PurchasingPowerBase);
            Assert.AreEqual(20.0, sim.Adventurers.Population, "N이 20이 아니면 위 20.0을 고쳐야 한다(성공 원정은 인구를 늘린다)");

            foreach (var product in ItemIds.Products)
            {
                int j = (int)product;
                double stock = sim.Guild.ProductStockOf(product) + sim.Shop.WarehouseOf(product) + sim.Shop.CounterOf(product);
                double curve = Math.Exp(-p.PriceCurveK * (stock / Math.Max(1, need[j]) - 1));
                Assert.AreEqual((int)Math.Floor(sim.BaseValueToday(product) * iAdv * curve + 0.5), sim.CurrentQuote[product].Price, product.ToString());
            }
            foreach (var raw in ItemIds.Materials)
            {
                double market = sim.TodayMining.Market[(int)raw];
                double expected;
                if (raw == ItemId.ManaStone)
                {
                    expected = p.MagicPegValue * Math.Exp(-p.PriceCurveK * (market / (p.ManaStonePerCapita * 20) - 1));
                }
                else
                {
                    var r = sim.Recipes.OfMaterial(raw);
                    double rNeed = Math.Max(1, need[(int)r.Product]) * (double)r.InputCount / r.OutputCount;
                    expected = p.BaseBuyPrice[(int)raw] * iMerchant * Math.Exp(-p.PriceCurveK * (market / Math.Max(1, rNeed) - 1));
                }
                Assert.AreEqual(Math.Max(1, (int)Math.Floor(expected + 0.5)), sim.CurrentQuote[raw].Price, raw.ToString());
            }
        }

        #endregion

        #region 난수 규율

        [Test]
        public void Rng_CommandsAndOpenBusinessNeverDraw_EndDayDrawsOnePerEquippedItem()
        {
            var rng = new DrawCountingRandom(5);
            var sim = new EconomySimulation(P, rng);
            sim.Initialize();
            sim.Buy(ItemId.Herb, 3);
            sim.Discard(ItemId.Herb, 1);
            sim.LoadWorkshop(ItemId.Herb, 2);
            sim.OpenBusiness();
            Assert.AreEqual(0, rng.Draws, "Initialize와 명령과 영업 개시는 난수를 쓰지 않는다");

            int equipped = sim.Adventurers.EquippedWeapons + sim.Adventurers.EquippedArmors;
            Assert.Greater(equipped, 0);
            sim.EndDay();

            Assert.AreEqual(equipped + 1, rng.Draws, "전투 노이즈 ε 1회 + 철검·갑옷 각 1회. 습격 확률 1.0은 판정을 뽑지 않는다");
        }

        [Test]
        public void Rng_FirstDrawOfTheNightIsTheCombatNoise_AppliedToTheTargetDepth()
        {
            // ScriptedRandom은 마지막 값을 반복한다: 0.0 → ε = −CombatNoise, 1.0 → ε = +CombatNoise.
            var p = new SimulationParameters { CombatNoise = 0.25, RumourFalseRate = 0 };
            var low = new EconomySimulation(p, new ScriptedRandom(0.0));
            low.Initialize();
            low.OpenBusiness();
            var high = new EconomySimulation(p, new ScriptedRandom(1.0));
            high.Initialize();
            high.OpenBusiness();

            Assert.AreEqual(8000 * 0.75, low.EndDay().TargetDepth, 1e-9, "D_target(첫 던전 체력 32 × 250) × (1 − 0.25)");
            Assert.AreEqual(8000 * 1.25, high.EndDay().TargetDepth, 1e-9, "D_target × (1 + 0.25)");
        }

        [Test]
        public void Rng_NoiseIsDrawnEvenWhenCombatNoiseIsZero()
        {
            var rng = new DrawCountingRandom(5);
            var sim = new EconomySimulation(new SimulationParameters { CombatNoise = 0 }, rng);
            sim.Initialize();
            sim.OpenBusiness();
            int gear = sim.Adventurers.EquippedWeapons + sim.Adventurers.EquippedArmors;

            var night = sim.EndDay();

            Assert.AreEqual(gear + 1, rng.Draws, "ε는 CombatNoise가 0이어도 뽑는다(난수 소비 수가 설정과 무관하게 같다)");
            Assert.AreEqual(8000.0, night.TargetDepth, 1e-9, "목표 심도 = 남은 던전 체력");
        }

        [Test]
        public void Rng_RaidRollIsDrawnAfterTheBreakageDraws_WhenTheChanceIsFractional()
        {
            var p = new SimulationParameters { RaidChanceOnFail = 0.5, InitialMarketCash = 0, InitialGuildGold = 0 };
            var rng = new DrawCountingRandom(5);
            var sim = new EconomySimulation(p, rng);
            sim.Initialize();
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.AreEqual(OutcomeGrade.Fail, night.Grade);
            Assert.AreEqual(2, rng.Draws, "ε 1회 + 장비 0개 → 파손 추첨 0회 + 습격 판정 1회");
        }

        #endregion
    }
}
