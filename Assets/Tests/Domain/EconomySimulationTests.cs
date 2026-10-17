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

            // Supply_value = 30 × 250 = 7,500 → 총량 마석 5 / 고기 18 / 약초 26 / 철광석 7 / 가죽 7(내림), 쿼터 50% 내림 분리 (§5.1).
            Assert.AreEqual(3, sim.RemainingMarketSupplyOf(ItemId.ManaStone));
            Assert.AreEqual(9, sim.RemainingMarketSupplyOf(ItemId.Foodstuff));
            Assert.AreEqual(13, sim.RemainingMarketSupplyOf(ItemId.Herb));
            Assert.AreEqual(4, sim.RemainingMarketSupplyOf(ItemId.IronOre));
            Assert.AreEqual(4, sim.RemainingMarketSupplyOf(ItemId.Leather));
            Assert.AreEqual(0, sim.RemainingMarketSupplyOf(ItemId.Potion), "완제품은 시장 매물이 없다");
        }

        [Test]
        public void Initialize_Day1_GuildBuysItsQuotaAtBasePrices_AndDeliversTheMagic()
        {
            var sim = DomainTestFactory.Sim();

            // 길드 쿼터 마석 2 / 고기 9 / 약초 13 / 철광석 3 / 가죽 3 을 BasePrice로 산다.
            long spend = 2 * 200 + 9 * 100 + 13 * 100 + 3 * 150 + 3 * 100;
            Assert.AreEqual(3350, spend);
            Assert.AreEqual(10000 - spend + 400, sim.Guild.Gold, "마석 2개는 매입 직후 왕국에 200G씩 납품된다");
            Assert.AreEqual(30000 + spend, sim.Adventurers.Cash, "길드 매입 대금은 모험가 자금(초기 30,000)으로 들어간다");
            Assert.AreEqual(400, sim.MagicIssuedTotal);
            Assert.AreEqual(9, sim.Guild.RawStockOf(ItemId.Foodstuff));
            Assert.AreEqual(13, sim.Guild.RawStockOf(ItemId.Herb));
            Assert.AreEqual(3, sim.Guild.RawStockOf(ItemId.IronOre));
            Assert.AreEqual(3, sim.Guild.RawStockOf(ItemId.Leather));
            Assert.AreEqual(0, sim.Guild.RawStockOf(ItemId.ManaStone), "마석은 길드 재고에 남지 않는다");
            foreach (var raw in ItemIds.Materials) Assert.AreEqual(0, sim.Guild.BacklogOf(raw), raw.ToString());
        }

        [Test]
        public void Initialize_Day1_PricesAreBasePrices_WithNoDelta()
        {
            var sim = DomainTestFactory.Sim();
            var q = sim.CurrentQuote;

            Assert.AreEqual(1, q.Day);
            foreach (var raw in ItemIds.Materials)
            {
                Assert.AreEqual(P.BaseBuyPrice[(int)raw], q[raw].Price, raw.ToString());
                Assert.AreEqual(0, q[raw].Delta, raw.ToString());
            }
            foreach (var product in ItemIds.Products)
            {
                Assert.AreEqual(P.BaseValue[(int)product], q[product].Price, product.ToString());
                Assert.AreEqual(0, q[product].Delta, product.ToString());
                Assert.AreEqual(0, q[product].MarketStock, product.ToString());
            }
            Assert.AreEqual(3, q[ItemId.ManaStone].MarketStock);
            Assert.AreEqual(9, q[ItemId.Foodstuff].MarketStock);
        }

        [Test]
        public void Initialize_Day1_StartsInTradingWithNoPreviousNight()
        {
            var sim = DomainTestFactory.Sim();

            Assert.AreEqual(1, sim.Day);
            Assert.AreEqual(DayStage.Trading, sim.Stage);
            Assert.IsNull(sim.Dungeon.LastResult);
            Assert.IsNull(sim.Dungeon.LastProgress);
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
        public void Buy_AboveTodaysRemainingMarketSupply_IsQuotaExceeded()
        {
            var sim = DomainTestFactory.Sim();

            Assert.AreEqual(DomainError.QuotaExceeded, sim.CanBuy(ItemId.Herb, 14), "오늘 약초 시장 물량은 13");
            Assert.Throws<InvalidOperationException>(() => sim.Buy(ItemId.Herb, 14));

            sim.Buy(ItemId.Herb, 11);
            Assert.AreEqual(2, sim.RemainingMarketSupplyOf(ItemId.Herb));
            Assert.AreEqual(2, sim.CurrentQuote[ItemId.Herb].MarketStock, "시세표의 매물도 줄어든다");
            Assert.AreEqual(DomainError.QuotaExceeded, sim.CanBuy(ItemId.Herb, 3));
            Assert.AreEqual(DomainError.None, sim.CanBuy(ItemId.Herb, 2));
            sim.Buy(ItemId.Herb, 2);
            Assert.AreEqual(0, sim.RemainingMarketSupplyOf(ItemId.Herb));
            Assert.AreEqual(DomainError.QuotaExceeded, sim.CanBuy(ItemId.Herb, 1));
        }

        [Test]
        public void Buy_PaymentGoesFromThePlayerToTheAdventurers()
        {
            var sim = DomainTestFactory.Sim();
            long goldBefore = sim.Shop.Gold, cashBefore = sim.Adventurers.Cash;

            long cost = sim.Buy(ItemId.IronOre, 3);

            Assert.AreEqual(450, cost);
            Assert.AreEqual(goldBefore - 450, sim.Shop.Gold);
            Assert.AreEqual(cashBefore + 450, sim.Adventurers.Cash);
            Assert.AreEqual(3, sim.Shop.WarehouseOf(ItemId.IronOre));
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }

        [Test]
        public void Buy_RejectsBadInput_NotEnoughGold_AndFullWarehouse()
        {
            var sim = DomainTestFactory.Sim();

            Assert.AreEqual(DomainError.InvalidQuantity, sim.CanBuy(ItemId.Herb, 0));
            Assert.AreEqual(DomainError.NotAMaterial, sim.CanBuy(ItemId.Potion, 1));

            // 2000G로 고기 8(800) + 약초 6(600) + 철광석 3(450) = 1850을 사면 가죽 4(400)는 150G로 못 산다.
            sim.Buy(ItemId.Foodstuff, 8);
            sim.Buy(ItemId.Herb, 6);
            sim.Buy(ItemId.IronOre, 3);
            Assert.AreEqual(DomainError.NotEnoughGold, sim.CanBuy(ItemId.Leather, 4));
            Assert.AreEqual(DomainError.None, sim.CanBuy(ItemId.Leather, 1));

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
            Assert.AreEqual(1600, sim.Shop.Gold);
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
                Assert.AreEqual(20, result.Market.Demand[(int)product], product + " 수요는 N = 20 (맨몸 시작)");
            Assert.Greater(result.Market.Sold(ItemId.Rations), 0);
            Assert.GreaterOrEqual(result.Market.Sold(ItemId.Rations), result.Market.Sold(ItemId.Potion), "식량은 포션보다 가중치가 커 더 많이 충족된다(부드러운 가중 배분)");
            Assert.AreEqual(result.Market.Sold(ItemId.IronSword), sim.Adventurers.EquippedWeapons, "산 철검이 착용 장비가 된다");
            Assert.AreEqual(result.Market.Sold(ItemId.LeatherArmor), sim.Adventurers.EquippedArmors);
            Assert.AreEqual(result.Market.Sold(ItemId.Potion), sim.Adventurers.HeldPotion);
            Assert.AreEqual(cashBefore - result.Market.TotalRevenue, sim.Adventurers.Cash);
            Assert.GreaterOrEqual(sim.Adventurers.Cash, 0);
            Assert.AreEqual(0, result.Market.SoldPlayer[(int)ItemId.IronSword], "플레이어는 매대가 비어 있다");
            Assert.AreEqual(0, result.PlayerRevenue);
        }

        [Test]
        public void OpenBusiness_Day1_WithAmpleAdventurerCash_GuildStockCoversEveryoneFully()
        {
            // 길드 초기 재고가 20 → 16으로 줄어 20명 전원 수요(§4.3.2)에는 못 미친다. 예산이 넉넉하면 장비 재고 16(+당일 가공분은 아래에서 따로)이 전부 팔린다.
            var rich = new SimulationParameters { InitialMarketCash = 100000 };
            var sim = DomainTestFactory.Sim(1, rich);

            var result = sim.OpenBusiness();

            Assert.AreEqual(16, sim.Adventurers.EquippedWeapons);
            Assert.AreEqual(16, sim.Adventurers.EquippedArmors);
            Assert.AreEqual(16, sim.Adventurers.HeldPotion);
            foreach (var product in ItemIds.Products)
                Assert.AreEqual(16, result.Market.SoldGuild[(int)product], product.ToString());
            Assert.AreEqual(1.0, result.Market.ProductCR[(int)ItemId.IronSword], 1e-12, "공급이 전부 팔렸다");
        }

        [Test]
        public void OpenBusiness_GuildCraftsItsQuotaTheSameDay()
        {
            var sim = DomainTestFactory.Sim();

            var result = sim.OpenBusiness();

            // 길드 원재료: 철광석 3 → 철검 1, 가죽 3 → 갑옷 1, 약초 13 → 포션 26, 고기 9 → 식량 27 (§5.7-1).
            Assert.AreEqual(1, result.GuildCrafted[ItemId.IronSword]);
            Assert.AreEqual(1, result.GuildCrafted[ItemId.LeatherArmor]);
            Assert.AreEqual(26, result.GuildCrafted[ItemId.Potion]);
            Assert.AreEqual(27, result.GuildCrafted[ItemId.Rations]);
            foreach (var raw in ItemIds.Materials)
                Assert.AreEqual(raw == ItemId.IronOre ? 1 : 0, sim.Guild.RawStockOf(raw), raw + " (철광석 3개는 철검 1자루(2개)를 만들고 1개가 남는다)");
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
            Assert.AreEqual(night.Progress, sim.Dungeon.LastProgress.Value, 1e-12);
            Assert.AreEqual(250.0, night.DangerBefore);
            Assert.AreEqual(sim.Dungeon.Danger, night.DangerAfter, 1e-12);
            Assert.AreEqual(sim.LastBusiness.Day, 1);
        }

        [Test]
        public void EndDay_WithFullGearOnDay1_IsTheSpecBaselineSuccess()
        {
            // §5.8: 1일 차 기준선(장비·포션·식량 완비) = 목표 직전 성공.
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { InitialMarketCash = 100000 });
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
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { InitialMarketCash = 0, InitialGuildGold = 0 });
            sim.Buy(ItemId.Herb, 6);
            sim.OpenBusiness();
            Assert.AreEqual(0, sim.Adventurers.EquippedWeapons, "예산 0이라 아무것도 못 샀다");

            var night = sim.EndDay();

            Assert.AreEqual(OutcomeGrade.Fail, night.Grade);
            Assert.IsTrue(night.Raided);
            Assert.IsTrue(night.Raid.NewlyDamaged);
            Assert.IsTrue(sim.Shop.WarehouseDamaged);
            Assert.AreEqual(20.0, sim.Adventurers.Population, "실패면 인구 정체");
            Assert.AreEqual(0.0, night.PopulationDelta);
            Assert.AreEqual(250.0 + 10.0 + 15.0, night.DangerAfter, 1e-9, "250 + 회복 10 + 실패 15(10 + 5 · (1 - 0))");
        }

        [Test]
        public void EndDay_Day2Supply_UsesTheDangerBeforeTheUpdate()
        {
            // 판단(§5.1): Supply_value = α × D_t, D_t는 원정을 수행한 당일(갱신 전) 위험도.
            // α를 키우고 길드 금고를 넉넉히 줘서 이월(Backlog)이 끼지 않게 한 뒤, 2일 차 시장 물량을 식으로 재계산해 맞춘다.
            var p = new SimulationParameters { SupplyValueAlpha = 2000.0, InitialGuildGold = 2_000_000_000L };
            var sim = DomainTestFactory.Sim(1, p);
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.AreNotEqual(night.DangerBefore, night.DangerAfter, "갱신 전후 값이 달라야 이 테스트가 의미가 있다");
            double supply = p.SupplyValueAlpha * night.DangerBefore;
            foreach (var raw in ItemIds.Materials)
            {
                int total = (int)Math.Floor(supply * p.MaterialRatio[(int)raw] / p.BaseBuyPrice[(int)raw] + 1e-9);
                int quota = (int)Math.Floor(total * p.GuildQuotaRatio + 1e-9);
                Assert.AreEqual(total - quota, sim.RemainingMarketSupplyOf(raw), raw.ToString());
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
        public void EndDay_Day2Quote_FollowsTheTimeLagChain()
        {
            // §2.4: 완제품 시세(④)는 당일 원재료 시세(②)·전일 완제품 소화율·갱신 후 D·③ 이후의 MarketCash·갱신 후 N으로 계산한다.
            // 같은 입력으로 모델을 직접 불러 오케스트레이터가 낸 시세와 맞춘다. 아침 이후 Cash가 바뀐 것이 없으니 지금 Cash가 ④의 입력이다.
            var sim = DomainTestFactory.Sim();
            var business = sim.OpenBusiness();
            sim.EndDay();

            var rawPrice = new int[ItemIds.Count];
            foreach (var raw in ItemIds.Materials) rawPrice[(int)raw] = sim.CurrentQuote[raw].Price;
            var expected = ProductPriceModel.Compute(P, sim.Recipes, rawPrice, business.Market.ProductCR,
                sim.Dungeon.Danger, sim.Adventurers.Cash, sim.Adventurers.Population);

            foreach (var product in ItemIds.Products)
                Assert.AreEqual(expected[(int)product], sim.CurrentQuote[product].Price, product.ToString());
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

            Assert.AreEqual(equipped, rng.Draws, "철검·갑옷 각 1회. 습격 확률 1.0은 판정을 뽑지 않는다");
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
            Assert.AreEqual(1, rng.Draws, "장비 0개 → 파손 추첨 0회, 습격 판정 1회");
        }

        #endregion
    }
}
