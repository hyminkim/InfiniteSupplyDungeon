using System;
using System.Linq;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 선물 거래 시스템: 계약 거절 사유, 증거금 보관, 레버리지 적립·만기(인도/취소/선택), 리버스 만기·예치, 원장 불변식.
    // 1일 차 시세(수요곡선, 기본 파라미터): 철광석 311, 철검 493. 위험도 D0 = 250 → 철광석 만기 2일 상한 9개.
    // 길드 원재료 매입은 영업 뒤(플레이어가 사고 남은 물량)이므로 레버리지 적립은 계약한 날 영업 뒤부터 쌓인다.
    [TestFixture]
    public class FuturesTests
    {
        const ItemId Ore = ItemId.IronOre;
        const ItemId Sword = ItemId.IronSword;

        // 선물 거래를 해금한 1일 차 시뮬레이션. leverageLevels만큼 배율 확장도 연구한다(최대 배율 = 2.0 + 레벨 × 1.0).
        static EconomySimulation Unlocked(SimulationParameters p = null, int seed = 1, int leverageLevels = 0)
        {
            var sim = DomainTestFactory.Sim(seed, p);
            sim.Shop.AddToWarehouse(ItemId.ManaStone, 60);
            sim.PerformResearch(ResearchId.FuturesUnlock);
            for (int i = 0; i < leverageLevels; i++) sim.PerformResearch(ResearchId.FuturesLeverage);
            sim.Discard(ItemId.ManaStone, sim.Shop.WarehouseOf(ItemId.ManaStone));
            return sim;
        }

        static void AssertLedger(EconomySimulation sim, string where = "")
        {
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold,
                $"{where}: Day {sim.Day} Stage {sim.Stage} total={sim.TotalGold} expected={sim.ExpectedTotalGold} margin={sim.Futures.MarginHeld} fee={sim.Futures.FeeTotal}");
        }

        static void IdleDay(EconomySimulation sim) => SimBots.IdleDay(sim, () => AssertLedger(sim, "idle day"));

        // 영업 전에 불러 그날 길드의 원재료 매입 예산을 keep(기본 0)으로 만든다: 길드 금고(예치금 제외, keep만 남김)를 모험가 자금으로 옮기고,
        // 길드 완제품 재고를 비워 판매 수입이 생기지 않게 한다. 통화 총량은 그대로다.
        static void DrainGuild(EconomySimulation sim, long keep = 0)
        {
            long amount = sim.Guild.Gold - sim.Futures.Escrow - keep;
            if (amount > 0)
            {
                sim.Guild.Spend(amount);
                sim.Adventurers.Earn(amount);
            }
            foreach (var product in ItemIds.Products)
            {
                int stock = sim.Guild.ProductStockOf(product);
                if (stock > 0) sim.Guild.SellProduct(product, stock);
            }
        }

        // 철광석 선매입 Q=5, 만기 2일 계약을 맺고 길드가 첫날 영업 뒤 일부(0 < r < 5)만 모은 뒤, 둘째 날은 예산이 없어 더 못 모아 3일 차 아침 만기에 선택 대기가 되는 상황.
        // 장비가 없어 매 밤 습격이 나므로(수리비 500G) 플레이어에게 넉넉한 소지금(기본 5,000G)을 준다. 안 그러면 만기 아침의 잔금을 못 내 계약이 취소된다.
        static EconomySimulation AwaitingScenario(out FuturesContract contract, SimulationParameters p = null)
        {
            var sim = Unlocked(p ?? new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialPlayerGold = 5000 });
            contract = sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 5);
            DrainGuild(sim, 2000);              // 1일 차: 길드 예산 2000 → 시장 철광석 8 중 일부만 산다
            IdleDay(sim);                       // 영업 뒤 적립 시작
            int reserved = sim.Futures.ReserveOf(Ore);
            Assert.Greater(reserved, 0, "첫날 영업 뒤 적립이 시작돼야 한다");
            Assert.Less(reserved, 5, "이 시나리오는 Q보다 적게 모인 상태가 필요하다");

            DrainGuild(sim);                    // 2일 차: 길드 예산 0 → 더 못 산다
            AssertLedger(sim, "drain");
            IdleDay(sim);                       // 3일 차 아침 만기
            AssertLedger(sim, "maturity morning");
            return sim;
        }

        #region 거절 사유

        [Test]
        public void Open_IsRejectedWhileLocked()
        {
            var sim = DomainTestFactory.Sim();
            Assert.AreEqual(DomainError.FuturesLocked, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 2, 1));
            Assert.Throws<InvalidOperationException>(() => sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 1));
            Assert.AreEqual(0, sim.FuturesQMax(FuturesType.Leverage, Ore, 20, 2));
            Assert.AreEqual(0, sim.FuturesMaxLeverage10);
        }

        [Test]
        public void Open_RejectsItemsOfTheWrongKind_AndManaStone()
        {
            var sim = Unlocked();
            Assert.AreEqual(DomainError.FuturesInvalidItem, sim.CanOpenFutures(FuturesType.Leverage, ItemId.ManaStone, 20, 2, 1));
            Assert.AreEqual(DomainError.FuturesInvalidItem, sim.CanOpenFutures(FuturesType.Leverage, Sword, 20, 2, 1), "완제품 선매입은 없다");
            Assert.AreEqual(DomainError.FuturesInvalidItem, sim.CanOpenFutures(FuturesType.Reverse, Ore, 20, 2, 1), "원재료 선매도는 없다");
            Assert.AreEqual(DomainError.FuturesInvalidItem, sim.CanOpenFutures(FuturesType.Reverse, ItemId.ManaStone, 20, 2, 1));
            foreach (var raw in new[] { ItemId.IronOre, ItemId.Leather, ItemId.Herb, ItemId.Foodstuff })
                Assert.AreEqual(DomainError.None, sim.CanOpenFutures(FuturesType.Leverage, raw, 20, 2, 1), raw.ToString());
            foreach (var product in ItemIds.Products)
                Assert.AreEqual(DomainError.None, sim.CanOpenFutures(FuturesType.Reverse, product, 20, 2, 1), product.ToString());
        }

        [Test]
        public void Open_RejectsLeverageOutsideTheSelectableRange()
        {
            var sim = Unlocked();
            Assert.AreEqual(20, sim.FuturesMinLeverage10);
            Assert.AreEqual(20, sim.FuturesMaxLeverage10);
            Assert.AreEqual(DomainError.FuturesLeverageOutOfRange, sim.CanOpenFutures(FuturesType.Leverage, Ore, 19, 2, 1));
            Assert.AreEqual(DomainError.FuturesLeverageOutOfRange, sim.CanOpenFutures(FuturesType.Leverage, Ore, 21, 2, 1));

            var extended = Unlocked(leverageLevels: 2);
            Assert.AreEqual(40, extended.FuturesMaxLeverage10);
            Assert.AreEqual(DomainError.None, extended.CanOpenFutures(FuturesType.Leverage, Ore, 37, 2, 1));
            Assert.AreEqual(DomainError.FuturesLeverageOutOfRange, extended.CanOpenFutures(FuturesType.Leverage, Ore, 41, 2, 1));
        }

        [Test]
        public void Open_RejectsTermOutsideTheRange()
        {
            var sim = Unlocked();
            Assert.AreEqual(DomainError.FuturesTermOutOfRange, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 1, 1));
            Assert.AreEqual(DomainError.FuturesTermOutOfRange, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 6, 1));
            Assert.AreEqual(DomainError.None, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 2, 1));
            Assert.AreEqual(DomainError.None, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 5, 1));
        }

        [Test]
        public void Open_RejectsQuantityAboveQMax_AndBelowOne()
        {
            var sim = Unlocked();
            Assert.AreEqual(9, sim.FuturesQMax(FuturesType.Leverage, Ore, 20, 2), "만기 2일 철광석 상한");
            Assert.AreEqual(DomainError.InvalidQuantity, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 2, 0));
            Assert.AreEqual(DomainError.InvalidQuantity, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 2, -1));
            Assert.AreEqual(DomainError.None, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 2, 9));
            Assert.AreEqual(DomainError.FuturesExceedsLimit, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 2, 10));

            // 상한 = ⌊(GuildGold − 0) × 0.3 / 오늘 철검 시세⌋.
            int reverseMax = sim.FuturesQMax(FuturesType.Reverse, Sword, 20, 2);
            Assert.AreEqual((int)Math.Floor(sim.Guild.Gold * 0.3 / sim.CurrentQuote[Sword].Price), reverseMax);
            Assert.Greater(reverseMax, 0);
            Assert.AreEqual(DomainError.None, sim.CanOpenFutures(FuturesType.Reverse, Sword, 20, 2, reverseMax));
            Assert.AreEqual(DomainError.FuturesExceedsLimit, sim.CanOpenFutures(FuturesType.Reverse, Sword, 20, 2, reverseMax + 1));
        }

        [Test]
        public void Open_RejectsWhenMarginPlusFeeExceedsGold()
        {
            var sim = Unlocked(new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialPlayerGold = 50 });
            Assert.AreEqual(DomainError.NotEnoughGold, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 2, 1), "증거금 75G > 50G");
            Assert.AreEqual(0, sim.FuturesQMax(FuturesType.Leverage, Ore, 20, 2));

            // 증거금만으로는 되지만 수수료까지 더하면 모자란다.
            var fee = Unlocked(new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialPlayerGold = 76, FuturesFeeRate = 0.1 });
            Assert.AreEqual(DomainError.NotEnoughGold, fee.CanOpenFutures(FuturesType.Leverage, Ore, 20, 2, 1), "M 75 + fee 15 > 76");
        }

        [Test]
        public void Open_RejectsASecondContractOnTheSameItem_ButAllowsOtherItems()
        {
            var sim = Unlocked();
            sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 1);
            Assert.AreEqual(DomainError.FuturesDuplicateItem, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 3, 1));
            Assert.AreEqual(DomainError.None, sim.CanOpenFutures(FuturesType.Leverage, ItemId.Leather, 20, 2, 1));
            Assert.AreEqual(DomainError.None, sim.CanOpenFutures(FuturesType.Reverse, Sword, 20, 2, 1), "철광석 선매입과 철검 선매도는 동시에 된다");
        }

        [Test]
        public void Open_IsRejectedOutsideTrading()
        {
            var sim = Unlocked();
            sim.OpenBusiness();
            Assert.AreEqual(DomainError.WrongStage, sim.CanOpenFutures(FuturesType.Leverage, Ore, 20, 2, 1));
        }

        [Test]
        public void ChooseShortfall_RejectsUnknownAndNonWaitingContracts()
        {
            var sim = Unlocked();
            var c = sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 1);
            Assert.AreEqual(DomainError.FuturesNoSuchContract, sim.CanChooseFuturesShortfall(99, FuturesShortfallChoice.Extend));
            Assert.AreEqual(DomainError.FuturesNotAwaitingChoice, sim.CanChooseFuturesShortfall(c.Id, FuturesShortfallChoice.Extend));
            Assert.Throws<InvalidOperationException>(() => sim.ChooseFuturesShortfall(c.Id, FuturesShortfallChoice.Extend));
        }

        #endregion

        #region 계약 체결

        [Test]
        public void OpenLeverage_HoldsTheMarginOutOfGold_AndKeepsTheLedgerBalanced()
        {
            var sim = Unlocked(leverageLevels: 1);
            long gold = sim.Shop.Gold;
            long guild = sim.Guild.Gold;

            var c = sim.OpenFutures(FuturesType.Leverage, Ore, 23, 3, 4);

            Assert.AreEqual(FuturesType.Leverage, c.Type);
            Assert.AreEqual(Ore, c.ItemId);
            Assert.AreEqual(4, c.Quantity);
            Assert.AreEqual(311, c.ContractPrice, "계약가는 오늘 시세");
            Assert.AreEqual(541, c.Margin, "1,244 − ⌊1,244 × 13 / 23⌋ = 1,244 − 703");
            Assert.AreEqual(703, c.Remainder);
            Assert.AreEqual(0, c.Fee);
            Assert.AreEqual(23, c.Leverage10);
            Assert.AreEqual(1, c.StartDay);
            Assert.AreEqual(4, c.MaturityDay);
            Assert.AreEqual(FuturesStatus.Open, c.Status);
            Assert.AreEqual(gold - 541, sim.Shop.Gold);
            Assert.AreEqual(541, sim.Futures.MarginHeld);
            Assert.AreEqual(guild, sim.Guild.Gold, "선매입은 길드 금고를 건드리지 않는다");
            Assert.AreEqual(0, sim.Futures.Escrow);
            Assert.AreSame(c, sim.Futures.Contracts.Single());
            AssertLedger(sim, "open");
        }

        [Test]
        public void OpenReverse_EscrowsTheNotionalInsideTheGuildVault_WithoutMovingGold()
        {
            var sim = Unlocked();
            long gold = sim.Shop.Gold;
            long guild = sim.Guild.Gold;

            var c = sim.OpenFutures(FuturesType.Reverse, Sword, 20, 2, 4);

            Assert.AreEqual(493, c.ContractPrice);
            Assert.AreEqual(986, c.Margin, "1,972 / 2배");
            Assert.AreEqual(gold - 986, sim.Shop.Gold);
            Assert.AreEqual(1972, sim.Futures.Escrow);
            Assert.AreEqual(guild, sim.Guild.Gold, "예치금은 금고 안의 예약액이라 골드가 움직이지 않는다");
            AssertLedger(sim, "open reverse");
        }

        [Test]
        public void Open_ChargesTheFee_AndTheFeeLeavesTheLedgerAsDestroyedCurrency()
        {
            var sim = Unlocked(new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, FuturesFeeRate = 0.01 });
            long gold = sim.Shop.Gold;
            long expectedBefore = sim.ExpectedTotalGold;

            var c = sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 2);

            Assert.AreEqual(7, c.Fee, "622 × 1% = 6.22 → 올림 7");
            Assert.AreEqual(311, c.Margin);
            Assert.AreEqual(gold - 311 - 7, sim.Shop.Gold);
            Assert.AreEqual(7, sim.Futures.FeeTotal);
            Assert.AreEqual(expectedBefore - 7, sim.ExpectedTotalGold);
            Assert.AreEqual(311, sim.Futures.MarginHeld, "수수료는 증거금 보관액에 들어가지 않는다");
            AssertLedger(sim, "open with fee");
        }

        [Test]
        public void QMax_ShrinksWhenTheFeeRateIsPositive()
        {
            // 철광석 305G(소지금 1700G 세계의 1일 차 시세), 2배, 만기 5일: 현금 한도 11개(증거금 1,678G). 수수료 5%면 11개는 1,678 + 168 > 1700이라 줄어든다.
            var plain = Unlocked(new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialPlayerGold = 1700, FuturesLevCapRatio = 1.0 });
            var fee = Unlocked(new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialPlayerGold = 1700, FuturesLevCapRatio = 1.0, FuturesFeeRate = 0.05 });
            Assert.AreEqual(11, plain.FuturesQMax(FuturesType.Leverage, Ore, 20, 5));
            Assert.AreEqual(10, fee.FuturesQMax(FuturesType.Leverage, Ore, 20, 5));
        }

        #endregion

        #region 레버리지: 적립

        [Test]
        public void Reserve_StartsTheMorningAfterTheContract_AndNeverExceedsQ()
        {
            var sim = Unlocked();
            var control = Unlocked();
            sim.OpenFutures(FuturesType.Leverage, Ore, 20, 3, 1);
            Assert.AreEqual(0, sim.Futures.ReserveOf(Ore), "계약 직후(영업 전)에는 아직 적립이 없다");

            sim.OpenBusiness();
            control.OpenBusiness();

            Assert.AreEqual(1, sim.Futures.ReserveOf(Ore), "길드 매입이 ⑥ 뒤로 옮겨져 계약한 날 영업 뒤부터 적립된다. Q = 1이라 한 개만");
            // 나머지 매입분은 가공 대상이다: 통제군(계약 없음)이 가공한 철광석 = 계약군이 가공한 철광석 + 적립 1.
            int input = sim.Recipes.InputCountOf(Ore);
            Assert.AreEqual(control.LastBusiness.GuildCrafted[Sword] * input, sim.LastBusiness.GuildCrafted[Sword] * input + 2,
                "철광석 6개 → 3회(철검 3), 적립 1을 빼면 5개 → 2회(철검 2): 가공 철광석이 6 → 4로 준다");
            Assert.AreEqual(1, sim.Guild.RawStockOf(Ore), "쓰고 남은 철광석 1개는 폐기하지 않고 길드 재고로 남는다");
            AssertLedger(sim, "business");
        }

        [Test]
        public void Reserve_IsNotCraftedByTheGuild()
        {
            var sim = Unlocked();
            var control = Unlocked();
            sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 5);
            int reserved;

            sim.OpenBusiness();
            control.OpenBusiness();
            reserved = sim.Futures.ReserveOf(Ore);
            Assert.Greater(reserved, 0);

            Assert.AreEqual(5, reserved, "시장 철광석 6 중 Q = 5가 적립된다");
            Assert.AreEqual(reserved, sim.Futures.ReserveOf(Ore), "⑧ 가공이 적립분을 건드리지 않는다");
            int input = sim.Recipes.InputCountOf(Ore);
            Assert.GreaterOrEqual(reserved, input, "이 비교는 적립분이 한 번 가공할 양 이상일 때만 의미가 있다");
            Assert.Greater(control.LastBusiness.GuildCrafted[Sword], sim.LastBusiness.GuildCrafted[Sword], "적립분만큼 상단 철검 공급이 줄어든다");
        }

        #endregion

        #region 레버리지: 만기

        [Test]
        public void LeverageMaturity_Delivered_PaysTheRemainderAndHandsOverTheOre()
        {
            var sim = Unlocked();
            int f = sim.CurrentQuote[Ore].Price;            // 계약가(1일 차 시세)
            var c = sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 2);
            IdleDay(sim);                                   // 2일 차 아침: 적립 완료
            Assert.AreEqual(2, sim.Futures.ReserveOf(Ore));
            Assert.AreEqual(FuturesStatus.Open, c.Status);
            long gold = sim.Shop.Gold;

            IdleDay(sim);                                   // 3일 차 아침 ③-1

            Assert.AreEqual(FuturesStatus.Settled, c.Status);
            Assert.AreEqual(gold - f, sim.Shop.Gold, "잔금 = 계약가 × 2 / 2 = F (영업·매입이 없으니 다른 변동 없음)");
            Assert.AreEqual(2, sim.Shop.WarehouseOf(Ore));
            Assert.AreEqual(0, sim.Futures.ReserveOf(Ore));
            Assert.AreEqual(0, sim.Futures.MarginHeld);
            var record = sim.Futures.Settlements.Single();
            Assert.AreEqual(FuturesOutcome.Delivered, record.Outcome);
            Assert.AreEqual(c.Id, record.ContractId);
            Assert.AreEqual(2, record.QuantityDelivered);
            Assert.AreEqual(f, record.GoldPaid);
            Assert.AreEqual(3, record.Day);
            AssertLedger(sim, "delivered");
        }

        [Test]
        public void LeverageMaturity_Delivered_IsAllowedEvenIfTheWarehouseOverflows()
        {
            var sim = Unlocked();
            sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 2);
            IdleDay(sim);
            sim.Shop.AddToWarehouse(ItemId.Herb, sim.Shop.EffectiveWarehouseCapacity - 1); // 창고를 가득 채운다(1칸 여유)
            sim.OpenBusiness();
            sim.EndDay();

            Assert.AreEqual(FuturesStatus.Settled, sim.Futures.Contracts.Single().Status);
            Assert.Greater(sim.Shop.Overflow, 0, "일단 인도하고 과적은 정리 규칙으로 푼다");
            AssertLedger(sim, "overflow delivery");
        }

        [Test]
        public void LeverageMaturity_CancelledNoCash_ForfeitsTheMarginAndReturnsTheReserveToTheGuild()
        {
            // 소지금 300G: Q=2 증거금(= 계약가 F, 이 세계에선 278G)을 내면 22G가 남아 잔금 F를 못 낸다.
            var sim = Unlocked(new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialPlayerGold = 300 });
            var c = sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 2);
            long margin = c.Margin;
            long leftGold = sim.Shop.Gold;
            IdleDay(sim);
            Assert.AreEqual(2, sim.Futures.ReserveOf(Ore));
            int guildRawBefore = sim.Guild.RawStockOf(Ore);
            long guildGoldBefore = sim.Guild.Gold;

            sim.OpenBusiness();
            sim.EndDay();                                   // 3일 차 아침 ③-1

            Assert.AreEqual(FuturesStatus.Cancelled, c.Status);
            Assert.AreEqual(0, sim.Futures.MarginHeld);
            Assert.AreEqual(0, sim.Futures.ReserveOf(Ore));
            Assert.AreEqual(0, sim.Shop.WarehouseOf(Ore));
            var record = sim.Futures.Settlements.Single();
            Assert.AreEqual(FuturesOutcome.CancelledNoCash, record.Outcome);
            Assert.AreEqual(margin, record.MarginForfeited);
            Assert.AreEqual(leftGold, sim.Shop.Gold, "증거금만 잃고 남은 돈은 그대로");
            Assert.AreNotEqual(guildGoldBefore, sim.Guild.Gold);
            Assert.GreaterOrEqual(guildRawBefore, 0);
            AssertLedger(sim, "cancelled no cash");
        }

        [Test]
        public void LeverageMaturity_ShortReserve_WaitsForTheChoice_AndBlocksSetupCommands()
        {
            var sim = AwaitingScenario(out var c);

            Assert.AreEqual(FuturesStatus.AwaitingChoice, c.Status);
            Assert.AreEqual(FuturesOutcome.AwaitingChoice, sim.Futures.Settlements.Single().Outcome);
            Assert.IsTrue(sim.Futures.HasAwaitingChoice);
            Assert.AreEqual(DomainError.FuturesChoicePending, sim.CanBuy(Ore, 1));
            Assert.AreEqual(DomainError.FuturesChoicePending, sim.CanLoadWorkshop(Ore, 1));
            Assert.AreEqual(DomainError.FuturesChoicePending, sim.CanOpenBusiness());
            Assert.AreEqual(DomainError.FuturesChoicePending, sim.CanResearch(ResearchId.Warehouse));
            Assert.AreEqual(DomainError.FuturesChoicePending, sim.CanOpenFutures(FuturesType.Leverage, ItemId.Leather, 20, 2, 1));
            Assert.Throws<InvalidOperationException>(() => sim.OpenBusiness());
            AssertLedger(sim, "awaiting");

            sim.ChooseFuturesShortfall(c.Id, FuturesShortfallChoice.Extend);
            Assert.AreEqual(DomainError.None, sim.CanOpenBusiness(), "선택이 끝나면 풀린다");
        }

        [Test]
        public void ShortfallChoice_DeliverPartial_PaysProportionally_AndForfeitsTheRestOfTheMargin()
        {
            var sim = AwaitingScenario(out var c);
            int partial = sim.Futures.ReserveOf(Ore);
            long gold = sim.Shop.Gold;
            long expectedPay = FuturesModel.PartialPayment(c.ContractPrice, partial, c.Margin, c.Quantity);
            long credited = FuturesModel.PartialMarginCredit(c.Margin, partial, c.Quantity);

            sim.ChooseFuturesShortfall(c.Id, FuturesShortfallChoice.DeliverPartial);

            Assert.AreEqual(FuturesStatus.Settled, c.Status);
            Assert.AreEqual(gold - expectedPay, sim.Shop.Gold);
            Assert.AreEqual(partial, sim.Shop.WarehouseOf(Ore));
            Assert.AreEqual(0, sim.Futures.ReserveOf(Ore));
            Assert.AreEqual(0, sim.Futures.MarginHeld, "증거금 전액이 길드로 간다");
            var record = sim.Futures.Settlements.Last();
            Assert.AreEqual(FuturesOutcome.PartialDelivered, record.Outcome);
            Assert.AreEqual(partial, record.QuantityDelivered);
            Assert.AreEqual(expectedPay, record.GoldPaid);
            Assert.AreEqual(c.Margin - credited, record.MarginForfeited);
            Assert.AreNotEqual(DomainError.FuturesChoicePending, sim.CanBuy(Ore, 1), "선택을 마쳤으니 영업 준비 명령이 풀린다");
            AssertLedger(sim, "partial");
        }

        [Test]
        public void ShortfallChoice_DeliverPartial_CancelsWhenThePlayerCannotPay()
        {
            var sim = AwaitingScenario(out var c, new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialPlayerGold = 800 });
            Assert.Less(sim.Shop.Gold, FuturesModel.PartialPayment(c.ContractPrice, sim.Futures.ReserveOf(Ore), c.Margin, c.Quantity));

            sim.ChooseFuturesShortfall(c.Id, FuturesShortfallChoice.DeliverPartial);

            Assert.AreEqual(FuturesStatus.Cancelled, c.Status);
            Assert.AreEqual(FuturesOutcome.CancelledNoCash, sim.Futures.Settlements.Last().Outcome);
            Assert.AreEqual(0, sim.Futures.MarginHeld);
            Assert.AreEqual(0, sim.Futures.ReserveOf(Ore), "적립분은 길드 원재료 재고로 돌아간다");
            Assert.AreEqual(0, sim.Shop.WarehouseOf(Ore));
            AssertLedger(sim, "partial no cash");
        }

        [Test]
        public void ShortfallChoice_DeliverPartial_WithNothingReserved_JustForfeitsTheMargin()
        {
            var sim = Unlocked();
            var c = sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 5);
            DrainGuild(sim);
            sim.OpenBusiness();                             // 1일 차: 길드 예산 0 → 적립 0
            sim.EndDay();
            DrainGuild(sim);
            sim.OpenBusiness();                             // 2일 차: 길드 예산 0 → 적립 0
            sim.EndDay();                                   // 3일 차 아침: 만기, 여전히 0
            Assert.AreEqual(FuturesStatus.AwaitingChoice, c.Status);
            Assert.AreEqual(0, sim.Futures.ReserveOf(Ore));

            sim.ChooseFuturesShortfall(c.Id, FuturesShortfallChoice.DeliverPartial);

            Assert.AreEqual(FuturesStatus.Cancelled, c.Status);
            Assert.AreEqual(FuturesOutcome.CancelledShortStock, sim.Futures.Settlements.Last().Outcome);
            Assert.AreEqual(c.Margin, sim.Futures.Settlements.Last().MarginForfeited);
            AssertLedger(sim, "partial of nothing");
        }

        [Test]
        public void ShortfallChoice_Extend_RechecksEveryMorning_AndDeliversOnceFull()
        {
            var sim = AwaitingScenario(out var c);
            sim.ChooseFuturesShortfall(c.Id, FuturesShortfallChoice.Extend);
            Assert.AreEqual(FuturesStatus.Extended, c.Status);
            Assert.AreEqual(FuturesOutcome.Extended, sim.Futures.Settlements.Last().Outcome);

            // 시나리오에서 비워 둔 길드 금고를 채워 준다(통화 총량 그대로): 예산이 있어야 길드가 다시 사들인다.
            sim.Adventurers.Spend(5000);
            sim.Guild.Earn(5000);
            for (int guard = 0; guard < 6 && c.Status == FuturesStatus.Extended; guard++) IdleDay(sim);

            Assert.AreEqual(FuturesStatus.Settled, c.Status, "길드가 다시 사들이면 다 모인 아침에 인도된다");
            Assert.AreEqual(5, sim.Shop.WarehouseOf(Ore));
            Assert.AreEqual(0, sim.Futures.MarginHeld);
            Assert.AreEqual(FuturesOutcome.Delivered, sim.Futures.Settlements.Single().Outcome);
            AssertLedger(sim, "extended delivered");
        }

        [Test]
        public void Extended_KeepsReportingExtended_WhileStillShort()
        {
            var sim = AwaitingScenario(out var c);
            sim.ChooseFuturesShortfall(c.Id, FuturesShortfallChoice.Extend);
            DrainGuild(sim);
            sim.OpenBusiness();                             // 3일 차: 길드 예산 0
            sim.EndDay();                                   // 4일 차 아침: 길드가 또 못 샀다

            Assert.AreEqual(FuturesStatus.Extended, c.Status);
            Assert.AreEqual(FuturesOutcome.Extended, sim.Futures.Settlements.Single().Outcome);
            Assert.IsFalse(sim.Futures.HasAwaitingChoice, "연장 중에는 다시 묻지 않는다");
            Assert.AreEqual(DomainError.None, sim.CanOpenBusiness());
            AssertLedger(sim, "extended short");
        }

        #endregion

        #region 리버스

        // 1일 차에 철검 선매도 Q=4, 만기 2일을 맺고 3일 차 영업 준비까지 보낸다.
        static EconomySimulation ReverseScenario(out FuturesContract c, SimulationParameters p = null)
        {
            var sim = Unlocked(p);
            c = sim.OpenFutures(FuturesType.Reverse, Sword, 20, 2, 4);
            IdleDay(sim);
            IdleDay(sim);
            Assert.AreEqual(3, sim.Day);
            Assert.AreEqual(FuturesStatus.Open, c.Status);
            return sim;
        }

        [Test]
        public void ReverseMaturity_Delivered_TakesFromWarehouseFirst_ThenCounter_AndPaysTheNotionalPlusMargin()
        {
            var sim = ReverseScenario(out var c);
            sim.Shop.AddToWarehouse(Sword, 6);
            sim.SetCounter(Sword, 3);                       // 창고 3, 매대 3
            long gold = sim.Shop.Gold;
            long guildGold = sim.Guild.Gold;

            sim.OpenBusiness();

            Assert.AreEqual(FuturesStatus.Settled, c.Status);
            Assert.AreEqual(0, sim.Shop.WarehouseOf(Sword), "창고 3개를 먼저 다 넘긴다");
            Assert.AreEqual(2, sim.Shop.CounterOf(Sword) + sim.LastBusiness.Market.SoldPlayer[(int)Sword], "나머지 1개는 매대에서 — 매대엔 2개가 남아 오늘 팔린다");
            Assert.AreEqual(gold + 1972 + 986 + sim.LastBusiness.PlayerRevenue, sim.Shop.Gold, "대금 1972 + 증거금 반환 986 + 남은 매대의 일반 판매");
            Assert.AreEqual(0, sim.Futures.Escrow);
            Assert.AreEqual(0, sim.Futures.MarginHeld);
            var record = sim.Futures.Settlements.Single();
            Assert.AreEqual(FuturesOutcome.Delivered, record.Outcome);
            Assert.AreEqual(4, record.QuantityDelivered);
            Assert.AreEqual(1972, record.GoldReceived);
            Assert.AreEqual(986, record.MarginReturned);
            Assert.AreEqual(3, record.Day);
            Assert.Less(sim.Guild.Gold, guildGold + sim.LastBusiness.Market.GuildRevenue + 1, "길드 금고에서 대금이 나갔다");
            AssertLedger(sim, "reverse delivered");
        }

        [Test]
        public void ReverseMaturity_InboundIsNotSoldTheSameDay_AndJoinsTheGuildStockAtCrafting()
        {
            var sim = ReverseScenario(out _);
            sim.Shop.AddToWarehouse(Sword, 4);
            int stockBefore = sim.Guild.ProductStockOf(Sword);

            sim.OpenBusiness();

            int sold = sim.LastBusiness.Market.SoldGuild[(int)Sword];
            int crafted = sim.LastBusiness.GuildCrafted[Sword];
            Assert.LessOrEqual(sold, stockBefore, "오늘 시장에는 인도 전 재고만 풀린다");
            Assert.AreEqual(0, sim.Futures.InboundOf(Sword), "⑧에서 합쳐진 뒤 0으로 비운다");
            Assert.AreEqual(stockBefore - sold + crafted + 4, sim.Guild.ProductStockOf(Sword), "다음 날부터 팔릴 상단 재고에 들어 있다");
            AssertLedger(sim, "inbound");
        }

        [Test]
        public void ReverseMaturity_ShortStock_ForfeitsTheMarginAndReleasesTheEscrow()
        {
            var sim = ReverseScenario(out var c);
            sim.Shop.AddToWarehouse(Sword, 2);
            sim.Shop.AddToWarehouse(Sword, 1);
            sim.SetCounter(Sword, 1);                       // 창고 2 + 매대 1 = 3 < 4
            long playerGold = sim.Shop.Gold;

            sim.OpenBusiness();

            Assert.AreEqual(FuturesStatus.Cancelled, c.Status);
            Assert.AreEqual(2, sim.Shop.WarehouseOf(Sword), "일부 인도 없음 — 재고는 그대로");
            Assert.AreEqual(0, sim.Futures.Escrow);
            Assert.AreEqual(0, sim.Futures.MarginHeld);
            Assert.AreEqual(0, sim.Futures.InboundOf(Sword));
            var record = sim.Futures.Settlements.Single();
            Assert.AreEqual(FuturesOutcome.CancelledShortStock, record.Outcome);
            Assert.AreEqual(986, record.MarginForfeited);
            Assert.AreEqual(0, record.QuantityDelivered);
            Assert.AreEqual(playerGold + sim.LastBusiness.PlayerRevenue, sim.Shop.Gold, "몰수된 증거금은 플레이어에게 돌아오지 않는다(원장은 아래에서 확인)");
            AssertLedger(sim, "reverse short");
        }

        [Test]
        public void Escrow_ReducesTheGuildPurchaseBudget_SoTheVaultNeverDropsBelowTheEscrow()
        {
            var sim = Unlocked();
            var c = sim.OpenFutures(FuturesType.Reverse, Sword, 20, 5, 4);
            DrainGuild(sim);                                // 금고 = 예치금(1972)만, 길드 완제품 재고 0(판매 수입 없음)
            Assert.AreEqual(1972, sim.Guild.Gold);
            long cash = sim.Adventurers.Cash;
            long manaPayment = 15L * sim.CurrentQuote[ItemId.ManaStone].Price;

            sim.OpenBusiness();                             // 영업 뒤 길드 매입: 레시피 원재료 예산 max(0, 1972 − 1972) = 0, 마석만 예산과 무관하게 산다

            Assert.AreEqual(1972, sim.Guild.Gold, "예치금은 원재료 매입에 쓰이지 않는다(마석은 사는 값 그대로 납품받아 금고가 변하지 않는다)");
            Assert.AreEqual(cash + manaPayment, sim.Adventurers.Cash, "레시피 원재료 대금은 모험가에게 흘러가지 않았다(마석 대금만 왕국 발행분으로 돈다)");
            Assert.AreEqual(1972, sim.Futures.Escrow);
            Assert.AreEqual(FuturesStatus.Open, c.Status);
            AssertLedger(sim, "escrow budget");
        }

        [Test]
        public void Escrow_LeavesRoomOnlyForTheFreeVault_InTheNextReverseLimit()
        {
            var sim = Unlocked();
            int before = sim.FuturesQMax(FuturesType.Reverse, ItemId.LeatherArmor, 20, 2);
            sim.OpenFutures(FuturesType.Reverse, Sword, 20, 2, Math.Min(4, sim.FuturesQMax(FuturesType.Reverse, Sword, 20, 2)));
            int after = sim.FuturesQMax(FuturesType.Reverse, ItemId.LeatherArmor, 20, 2);
            Assert.Less(after, before, "예치금만큼 상단 가용 금고가 줄어 다음 리버스 한도도 줄어든다");
        }

        #endregion

        #region 같은 날 만기 · 원장

        [Test]
        public void SameMaturityDay_LeverageRunsInTheMorning_ReverseAtSettlement()
        {
            var sim = Unlocked();
            var lev = sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 2);
            var rev = sim.OpenFutures(FuturesType.Reverse, Sword, 20, 2, 2);
            IdleDay(sim);
            IdleDay(sim);                                   // 3일 차 아침: 레버리지 인도

            Assert.AreEqual(FuturesStatus.Settled, lev.Status);
            Assert.AreEqual(FuturesStatus.Open, rev.Status, "리버스는 아직");
            Assert.AreEqual(lev.Id, sim.Futures.Settlements.Single().ContractId);
            Assert.AreEqual(2, sim.Shop.WarehouseOf(Ore));

            sim.Shop.AddToWarehouse(Sword, 2);
            sim.OpenBusiness();

            Assert.AreEqual(FuturesStatus.Settled, rev.Status);
            Assert.AreEqual(new[] { lev.Id, rev.Id }, sim.Futures.Settlements.Select(s => s.ContractId).ToArray(), "레버리지 기록이 먼저, 리버스가 나중");
            Assert.AreEqual(new[] { FuturesType.Leverage, FuturesType.Reverse }, sim.Futures.Settlements.Select(s => s.Type).ToArray());
            AssertLedger(sim, "same day");
        }

        [Test]
        public void SameMaturityDay_DeliveredRawCannotCoverTheReverse()
        {
            var sim = Unlocked();
            sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 2);
            var rev = sim.OpenFutures(FuturesType.Reverse, Sword, 20, 2, 2);
            IdleDay(sim);
            IdleDay(sim);                                   // 철광석 2개가 막 창고에 들어왔고 철검은 없다
            sim.OpenBusiness();

            Assert.AreEqual(FuturesStatus.Cancelled, rev.Status);
            AssertLedger(sim, "same day short");
        }

        [Test]
        public void Settlements_AreClearedAtTheNextMorning()
        {
            var sim = Unlocked();
            sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 2);
            IdleDay(sim);
            IdleDay(sim);
            Assert.AreEqual(1, sim.Futures.Settlements.Count);
            IdleDay(sim);
            Assert.AreEqual(0, sim.Futures.Settlements.Count);
        }

        [Test]
        public void Ledger_HoldsAtEveryStep_WithAFee()
        {
            var sim = Unlocked(new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, FuturesFeeRate = 0.01 });
            AssertLedger(sim, "start");
            sim.OpenFutures(FuturesType.Leverage, Ore, 20, 2, 2);
            AssertLedger(sim, "open lev");
            sim.OpenFutures(FuturesType.Reverse, Sword, 20, 2, 2);
            AssertLedger(sim, "open rev");
            Assert.AreEqual(7 + 10, sim.Futures.FeeTotal, "철광석 622 × 1% = 6.22 → 7, 철검 986 × 1% = 9.86 → 10");
            Assert.AreEqual(sim.InitialTotalGold + sim.MagicIssuedTotal - 17, sim.ExpectedTotalGold, "발행 − 소멸(수수료)이 기대 총량");

            IdleDay(sim);
            IdleDay(sim);
            sim.Shop.AddToWarehouse(Sword, 2);
            AssertLedger(sim, "restock");
            sim.OpenBusiness();
            AssertLedger(sim, "open business");
            sim.EndDay();
            AssertLedger(sim, "end day");
            Assert.AreEqual(17, sim.Futures.FeeTotal, "수수료는 만기에 돌려받지 않는다");
        }

        [Test]
        public void Ledger_HoldsOverManyDays_WithABotOpeningAndResolvingContracts()
        {
            foreach (int seed in new[] { 1, 2, 3 })
            {
                var sim = Unlocked(new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, FuturesFeeRate = 0.02, InitialPlayerGold = 6000 }, seed, leverageLevels: 2);
                int outcomes = 0;
                for (int day = 0; day < 40; day++)
                {
                    foreach (var c in sim.Futures.Contracts.Where(x => x.Status == FuturesStatus.AwaitingChoice).ToArray())
                    {
                        sim.ChooseFuturesShortfall(c.Id, (c.Id % 2 == 0) ? FuturesShortfallChoice.Extend : FuturesShortfallChoice.DeliverPartial);
                        AssertLedger(sim, "choose");
                    }

                    foreach (var raw in new[] { ItemId.IronOre, ItemId.Leather, ItemId.Herb, ItemId.Foodstuff })
                        TryOpen(sim, FuturesType.Leverage, raw, 20 + (day % 5) * 4, 2 + day % 4, 3);
                    foreach (var product in ItemIds.Products)
                        TryOpen(sim, FuturesType.Reverse, product, 20 + (day % 3) * 5, 2 + day % 3, 2);

                    SimBots.BuyCraftDisplayDay(sim, () => AssertLedger(sim, "bot command"));
                    outcomes += sim.Futures.Settlements.Count;
                }
                Assert.Greater(sim.Futures.Contracts.Count, 20, "봇이 실제로 계약을 맺어야 한다");
                Assert.Greater(outcomes, 0, "만기 처리 경로가 실제로 굴러야 한다");
                Assert.Greater(sim.Futures.FeeTotal, 0);
                AssertLedger(sim, "end");
            }
        }

        static void TryOpen(EconomySimulation sim, FuturesType type, ItemId item, int leverage10, int term, int wantedQuantity)
        {
            leverage10 = Math.Min(leverage10, sim.FuturesMaxLeverage10);
            term = Math.Min(term, sim.Parameters.FuturesMaxTerm);
            int q = Math.Min(wantedQuantity, sim.FuturesQMax(type, item, leverage10, term));
            if (q < 1 || sim.CanOpenFutures(type, item, leverage10, term, q) != DomainError.None) return;
            sim.OpenFutures(type, item, leverage10, term, q);
            AssertLedger(sim, "bot open");
        }

        [Test]
        public void NoRandomness_SameSeedAndCommandsGiveTheSameFuturesOutcome()
        {
            string Run()
            {
                var sim = Unlocked(seed: 7);
                sim.OpenFutures(FuturesType.Leverage, Ore, 20, 3, 4);
                sim.OpenFutures(FuturesType.Reverse, Sword, 20, 2, 3);
                for (int i = 0; i < 6; i++)
                {
                    foreach (var c in sim.Futures.Contracts.Where(x => x.Status == FuturesStatus.AwaitingChoice).ToArray())
                        sim.ChooseFuturesShortfall(c.Id, FuturesShortfallChoice.Extend);
                    IdleDay(sim);
                }
                return string.Join(",", sim.Futures.Contracts.Select(c => c.Id + ":" + c.Status)) + "|" + sim.Shop.Gold + "|" + sim.Guild.Gold;
            }

            Assert.AreEqual(Run(), Run());
        }

        #endregion
    }
}
