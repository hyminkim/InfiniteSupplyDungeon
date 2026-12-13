using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // 선물 거래 Session 계층: 초안 붙잡기, 계약 확정과 기록, 보드 스냅샷, 선택 대기, 아침 알림, 결산 영수증, 저장/복원.
    [TestFixture]
    public class GameSessionFuturesTests
    {
        const ItemId Ore = ItemId.IronOre;
        const ItemId Leather = ItemId.Leather;
        const ItemId Herb = ItemId.Herb;
        const ItemId Sword = ItemId.IronSword;

        // 선물 거래를 해금한 1일 차 세션. 마석은 도메인에서 직접 넣고 세션 명령으로 연구한다.
        static Rig Unlocked(SimulationParameters p = null, int seed = 1, int leverageLevels = 0)
        {
            var rig = SessionTestFactory.NewRig(seed, p);
            rig.Sim.Shop.AddToWarehouse(ItemId.ManaStone, 5 + leverageLevels * 8);
            Assert.IsTrue(rig.Session.Research(ResearchId.FuturesUnlock).Ok);
            for (int i = 0; i < leverageLevels; i++) Assert.IsTrue(rig.Session.Research(ResearchId.FuturesLeverage).Ok);
            return rig;
        }

        static void Open(GameSession s, ItemId item, int leverage10, int term, int quantity)
        {
            Assert.IsTrue(s.SetFuturesLeverage(item, leverage10).Ok);
            Assert.IsTrue(s.SetFuturesTerm(item, term).Ok);
            Assert.IsTrue(s.SetFuturesQuantity(item, quantity).Ok);
            var r = s.ConfirmFutures(item);
            Assert.IsTrue(r.Ok, r.ToString());
        }

        // ── 초안 ─────────────────────────────────────────────────

        [Test]
        public void Locked_board_and_draft_commands_are_rejected()
        {
            var rig = SessionTestFactory.NewRig();
            var board = rig.Session.FuturesBoard;
            Assert.IsFalse(board.IsUnlocked);
            Assert.AreEqual(8, board.Rows.Count);
            Assert.AreEqual(0, board.MaxLeverage10);
            Assert.IsFalse(rig.Session.FuturesContracts.IsUnlocked);
            foreach (var row in board.Rows) { Assert.AreEqual(0, row.QMax); Assert.IsFalse(row.CanConfirm); }

            rig.ChangedCount = 0;
            Assert.AreEqual(DomainError.FuturesLocked, rig.Session.SetFuturesQuantity(Ore, 1).Error);
            Assert.AreEqual(DomainError.FuturesLocked, rig.Session.ConfirmFutures(Ore).Error);
            Assert.AreEqual(0, rig.ChangedCount);
        }

        [Test]
        public void Board_rows_are_four_raws_then_four_products_with_defaults()
        {
            var rig = Unlocked();
            var board = rig.Session.FuturesBoard;
            CollectionAssert.AreEqual(new[] { Ore, Leather, Herb, ItemId.Foodstuff, Sword, ItemId.LeatherArmor, ItemId.Potion, ItemId.Rations },
                board.Rows.Select(r => r.Item).ToArray());
            Assert.IsTrue(board.IsUnlocked);
            Assert.AreEqual(20, board.MinLeverage10);
            Assert.AreEqual(20, board.MaxLeverage10);
            Assert.AreEqual(2, board.MinTerm);
            Assert.AreEqual(5, board.MaxTerm);
            foreach (var row in board.Rows)
            {
                Assert.AreEqual(row.Item == Sword || row.Item == ItemId.LeatherArmor || row.Item == ItemId.Potion || row.Item == ItemId.Rations
                    ? FuturesType.Reverse : FuturesType.Leverage, row.Type);
                Assert.AreEqual(board.MinLeverage10, row.Leverage10);
                Assert.AreEqual(board.MinTerm, row.Term);
                Assert.AreEqual(0, row.Quantity);
                Assert.AreEqual(0, row.Margin);
                Assert.AreEqual(DomainError.InvalidQuantity, row.Reason);
                Assert.IsFalse(row.CanConfirm);
            }
        }

        [Test]
        public void Draft_values_clamp_and_quantity_follows_the_new_QMax()
        {
            var rig = Unlocked(leverageLevels: 1); // 최대 배율 3.0
            var s = rig.Session;
            Assert.AreEqual(30, s.FuturesBoard.MaxLeverage10);

            Assert.IsTrue(s.SetFuturesLeverage(Ore, 99).Ok);
            Assert.AreEqual(30, s.FuturesBoard.RowOf(Ore).Leverage10);
            Assert.IsTrue(s.SetFuturesLeverage(Ore, 1).Ok);
            Assert.AreEqual(20, s.FuturesBoard.RowOf(Ore).Leverage10);

            Assert.IsTrue(s.SetFuturesTerm(Ore, 99).Ok);
            Assert.AreEqual(5, s.FuturesBoard.RowOf(Ore).Term);
            Assert.IsTrue(s.SetFuturesTerm(Ore, 0).Ok);
            Assert.AreEqual(2, s.FuturesBoard.RowOf(Ore).Term);

            // 수량은 0..QMax. 만기를 5로 늘리면 상단 한도가 커지고, 2로 줄이면 수량도 같이 줄어든다.
            Assert.IsTrue(s.SetFuturesTerm(Ore, 5).Ok);
            int qMax5 = s.FuturesBoard.RowOf(Ore).QMax;
            Assert.IsTrue(s.SetFuturesQuantity(Ore, 100000).Ok);
            Assert.AreEqual(qMax5, s.FuturesBoard.RowOf(Ore).Quantity);
            Assert.IsTrue(s.SetFuturesTerm(Ore, 2).Ok);
            var row = s.FuturesBoard.RowOf(Ore);
            Assert.LessOrEqual(row.QMax, qMax5);
            Assert.AreEqual(Math.Min(qMax5, row.QMax), row.Quantity);

            Assert.AreEqual(DomainError.InvalidQuantity, s.SetFuturesQuantity(Ore, -1).Error);
            Assert.AreEqual(DomainError.FuturesInvalidItem, s.SetFuturesQuantity(ItemId.ManaStone, 1).Error);
        }

        [Test]
        public void Draft_commands_are_ShopOps_only_and_do_not_raise_actions()
        {
            var rig = Unlocked();
            var actions = new List<PlayAction>();
            rig.Session.ActionApplied += actions.Add;
            rig.ChangedCount = 0;

            Assert.IsTrue(rig.Session.SetFuturesQuantity(Ore, 1).Ok);
            Assert.IsTrue(rig.Session.SetFuturesTerm(Ore, 3).Ok);
            Assert.IsTrue(rig.Session.SetFuturesLeverage(Ore, 20).Ok);
            Assert.AreEqual(3, rig.ChangedCount);
            Assert.AreEqual(0, actions.Count);

            Assert.IsTrue(rig.Session.OpenBusiness().Ok);
            Assert.AreEqual(DomainError.WrongStage, rig.Session.SetFuturesQuantity(Ore, 1).Error);
            Assert.AreEqual(DomainError.WrongStage, rig.Session.ConfirmFutures(Ore).Error);
        }

        // ── 확정 ─────────────────────────────────────────────────

        [Test]
        public void Confirm_opens_the_contract_records_the_action_and_resets_only_the_quantity()
        {
            var rig = Unlocked();
            var s = rig.Session;
            var actions = new List<PlayAction>();
            s.ActionApplied += actions.Add;

            Assert.IsTrue(s.SetFuturesTerm(Ore, 3).Ok);
            Assert.IsTrue(s.SetFuturesQuantity(Ore, 3).Ok);
            var draft = s.FuturesBoard.RowOf(Ore);
            Assert.AreEqual(3, draft.Quantity);
            Assert.AreEqual(draft.ContractPrice * 3L, draft.ContractAmount);
            Assert.AreEqual(FuturesModel.Margin(draft.ContractPrice, 3, draft.Leverage10), draft.Margin);
            Assert.IsTrue(draft.CanConfirm);

            long goldBefore = s.Shop.Gold;
            rig.ChangedCount = 0;
            Assert.IsTrue(s.ConfirmFutures(Ore).Ok);

            Assert.AreEqual(1, rig.ChangedCount);
            Assert.AreEqual(goldBefore - draft.Margin, s.Shop.Gold);
            var c = rig.Sim.Futures.Contracts.Single();
            Assert.AreEqual(FuturesType.Leverage, c.Type);
            Assert.AreEqual(3, c.Quantity);
            Assert.AreEqual(1 + 3, c.MaturityDay);

            var a = actions.Single();
            Assert.AreEqual(PlayActionKind.FuturesOpen, a.Kind);
            Assert.AreEqual(1, a.Day);
            Assert.AreEqual(GamePhase.ShopOps, a.Phase);
            Assert.AreEqual(Ore, a.Items.Single().Item);
            Assert.AreEqual(3, a.Items.Single().Quantity);
            Assert.AreEqual(draft.Leverage10, a.Leverage10);
            Assert.AreEqual(3, a.Term);

            var after = s.FuturesBoard.RowOf(Ore);
            Assert.AreEqual(0, after.Quantity);
            Assert.AreEqual(3, after.Term);
            Assert.IsTrue(after.HasActiveContract);
            Assert.IsFalse(after.CanConfirm);
        }

        [Test]
        public void Rejected_confirm_changes_nothing()
        {
            var rig = Unlocked();
            var s = rig.Session;
            var actions = new List<PlayAction>();
            s.ActionApplied += actions.Add;
            string before = SessionTestFactory.Fingerprint(rig);
            rig.ChangedCount = 0;

            Assert.AreEqual(DomainError.InvalidQuantity, s.ConfirmFutures(Ore).Error); // 수량 0
            Assert.AreEqual(0, rig.ChangedCount);
            Assert.AreEqual(0, actions.Count);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));

            Open(s, Ore, 20, 2, 1);
            Assert.IsTrue(s.SetFuturesQuantity(Ore, 1).Ok);
            actions.Clear();
            Assert.AreEqual(DomainError.FuturesDuplicateItem, s.ConfirmFutures(Ore).Error); // 품목당 진행 중인 계약은 한 건
            Assert.AreEqual(0, actions.Count);
        }

        [Test]
        public void Confirming_one_item_re_clamps_the_other_drafts_to_the_smaller_budget()
        {
            var rig = Unlocked(SessionTestFactory.Raided(700));
            var s = rig.Session;
            Assert.IsTrue(s.SetFuturesTerm(Herb, 5).Ok);
            Assert.IsTrue(s.SetFuturesQuantity(Herb, 100000).Ok);
            var herbBefore = s.FuturesBoard.RowOf(Herb);
            Assert.Greater(herbBefore.Quantity, 0);

            Assert.IsTrue(s.SetFuturesTerm(Ore, 5).Ok);
            Assert.IsTrue(s.SetFuturesQuantity(Ore, 100000).Ok);
            Assert.IsTrue(s.ConfirmFutures(Ore).Ok);

            var herbAfter = s.FuturesBoard.RowOf(Herb);
            Assert.LessOrEqual(herbAfter.Quantity, herbAfter.QMax);
            Assert.Less(herbAfter.QMax, herbBefore.QMax, "골드를 증거금으로 썼으니 다른 품목의 한도가 줄어야 한다");
            Assert.Less(herbAfter.Quantity, herbBefore.Quantity);
        }

        [Test]
        public void Draft_quantity_starts_at_zero_the_next_day_but_leverage_and_term_stay()
        {
            var rig = Unlocked();
            var s = rig.Session;
            Assert.IsTrue(s.SetFuturesTerm(Leather, 4).Ok);
            Assert.IsTrue(s.SetFuturesQuantity(Leather, 2).Ok);
            SessionTestFactory.FinishDay(s);

            var row = s.FuturesBoard.RowOf(Leather);
            Assert.AreEqual(0, row.Quantity);
            Assert.AreEqual(4, row.Term);
        }

        // ── 스냅샷 ───────────────────────────────────────────────

        [Test]
        public void Futures_snapshots_never_name_guild_side_numbers()
        {
            var types = new[]
            {
                typeof(FuturesBoard), typeof(FuturesRow), typeof(FuturesContractsBoard), typeof(FuturesContractView),
                typeof(FuturesMorningNotice), typeof(FuturesSettlementView), typeof(FuturesReverseDue), typeof(FuturesChoiceView), typeof(FuturesReceipt),
            };
            var banned = new[] { "Guild", "Escrow", "Reserve", "Vault", "Inbound", "Backlog", "Danger", "LevCap", "RevCap" };
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var type in types)
            {
                var names = type.GetProperties(flags).Select(p => p.Name).Concat(type.GetFields(flags).Select(f => f.Name)).Concat(type.GetMethods(flags).Select(m => m.Name));
                foreach (string name in names)
                    foreach (string word in banned)
                        Assert.IsFalse(name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0, $"{type.Name}.{name} 은(는) 상단 쪽 숫자({word})를 드러낸다");
            }
        }

        [Test]
        public void Contracts_board_sorts_by_maturity_then_id_and_reports_pnl_after_a_price_move()
        {
            var rig = Unlocked();
            var s = rig.Session;
            Open(s, Ore, 20, 5, 1);      // id 1, 만기 6
            Open(s, Leather, 20, 2, 2);  // id 2, 만기 3
            Open(s, Herb, 20, 2, 2);     // id 3, 만기 3
            Assert.Greater(s.FuturesBoard.RowOf(Sword).QMax, 0, "상단 금고로 리버스 한 건은 맺을 수 있어야 한다");
            Open(s, Sword, 20, 3, 1);    // id 4, 만기 4

            var board = s.FuturesContracts;
            Assert.IsTrue(board.IsUnlocked);
            CollectionAssert.AreEqual(new[] { Leather, Herb, Sword, Ore }, board.Entries.Select(e => e.Item).ToArray());
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 1 }, board.Entries.Select(e => e.Id).ToArray());
            CollectionAssert.AreEqual(new[] { 2, 2, 3, 5 }, board.Entries.Select(e => e.DaysLeft).ToArray());
            foreach (var e in board.Entries) { Assert.AreEqual(0, e.UnrealizedPnl, "계약일에는 오늘 시세 = 계약가"); Assert.AreEqual(FuturesStatus.Open, e.Status); }

            var swordEntry = board.Entries.Single(e => e.Item == Sword);
            Assert.AreEqual(FuturesType.Reverse, swordEntry.Type);
            Assert.AreEqual(1, swordEntry.RequiredQuantity);
            Assert.AreEqual(0, swordEntry.HeldQuantity);
            Assert.IsFalse(swordEntry.MeetsCondition);
            var oreEntry = board.Entries.Single(e => e.Item == Ore);
            Assert.AreEqual(oreEntry.ContractPrice - oreEntry.Margin, oreEntry.RequiredGold);
            Assert.AreEqual(s.Shop.Gold, oreEntry.PlayerGold);

            SessionTestFactory.FinishDay(s);
            board = s.FuturesContracts;
            foreach (var e in board.Entries)
            {
                int price = s.Quote.Rows.Single(r => r.Item == e.Item).Price;
                Assert.AreEqual(Math.Max(1, price), e.TodayPrice);
                long expected = e.Type == FuturesType.Leverage ? (long)(e.TodayPrice - e.ContractPrice) * e.Quantity : (long)(e.ContractPrice - e.TodayPrice) * e.Quantity;
                Assert.AreEqual(expected, e.UnrealizedPnl, e.Item.ToString());
            }
            CollectionAssert.AreEqual(new[] { 1, 1, 2, 4 }, board.Entries.Select(e => e.DaysLeft).ToArray());
        }

        [Test]
        public void Reverse_contract_condition_counts_warehouse_plus_counter()
        {
            var rig = Unlocked();
            var s = rig.Session;
            Open(s, Sword, 20, 2, 2);
            rig.Sim.Shop.AddToWarehouse(Sword, 1);
            Assert.IsFalse(s.FuturesContracts.Entries.Single().MeetsCondition);
            rig.Sim.Shop.AddToWarehouse(Sword, 1);
            var entry = s.FuturesContracts.Entries.Single();
            Assert.AreEqual(2, entry.HeldQuantity);
            Assert.IsTrue(entry.MeetsCondition);
        }

        // ── 선택 대기 ────────────────────────────────────────────

        // 철광석 선매입 Q=5, 만기 2일 계약을 맺고 첫날 길드 예산을 빠듯하게, 둘째 날은 0으로 해서 3일 차 아침에 선택 대기가 되게 한다. 3일 차 아침 ShopOps에서 돌려준다.
        // 장비가 없어 매 밤 습격이 나므로(수리비 500G) 소지금을 넉넉히(5,000G) 주어 만기 아침의 부분 대금을 낼 수 있게 한다.
        static Rig AwaitingRig()
        {
            var rig = Unlocked(new SimulationParameters { InitialPlayerGold = 5000, CombatNoise = 0, RumourFalseRate = 0 });
            var s = rig.Session;
            Open(s, Ore, 20, 2, 5);
            DrainGuild(rig, 2000);           // 1일 차: 길드 원재료 매입 예산 2000(영업 뒤 매입)
            SessionTestFactory.FinishDay(s); // 2일 차 아침: 첫날 영업 뒤 적립이 시작돼 있다
            Assert.Greater(rig.Sim.Futures.ReserveOf(Ore), 0);
            Assert.Less(rig.Sim.Futures.ReserveOf(Ore), 5);

            DrainGuild(rig);                 // 2일 차: 길드 예산 0 → 더 못 산다
            SessionTestFactory.FinishDay(s); // 3일 차 아침: 만기 → 선택 대기
            return rig;
        }

        // 영업 전에 불러 그날 길드의 원재료 매입 예산을 keep(기본 0)으로 만든다: 길드 금고(예치금 제외)를 모험가 자금으로 옮기고
        // 길드 완제품 재고를 비워 판매 수입이 생기지 않게 한다. 통화 총량은 그대로다.
        static void DrainGuild(Rig rig, long keep = 0)
        {
            long drain = rig.Sim.Guild.Gold - rig.Sim.Futures.Escrow - keep;
            if (drain > 0)
            {
                rig.Sim.Guild.Spend(drain);
                rig.Sim.Adventurers.Earn(drain);
            }
            foreach (var product in ItemIds.Products)
            {
                int stock = rig.Sim.Guild.ProductStockOf(product);
                if (stock > 0) rig.Sim.Guild.SellProduct(product, stock);
            }
        }

        [Test]
        public void Shortfall_waits_for_a_choice_that_blocks_ShopOps_commands_until_made()
        {
            var rig = AwaitingRig();
            var s = rig.Session;

            var choices = s.FuturesPendingChoices;
            var view = choices.Single();
            Assert.AreEqual(Ore, view.Item);
            Assert.AreEqual(5, view.Quantity);
            Assert.AreEqual(rig.Sim.Futures.ReserveOf(Ore), view.CollectedQuantity);
            Assert.AreEqual(s.Shop.Gold, view.PlayerGold);
            var entry = s.FuturesContracts.Entries.Single();
            Assert.AreEqual(FuturesStatus.AwaitingChoice, entry.Status);
            Assert.AreEqual(0, entry.DaysLeft);

            // 아침 알림에도 같은 상황이 실려 있다.
            Assert.AreEqual(1, s.Morning.Futures.PendingChoices.Count);
            Assert.AreEqual(FuturesOutcome.AwaitingChoice, s.Morning.Futures.Settlements.Single().Outcome);

            Assert.AreEqual(DomainError.FuturesChoicePending, s.OpenBusiness().Error);
            Assert.IsTrue(s.SetBuy(Leather, 1).Ok);
            Assert.AreEqual(DomainError.FuturesChoicePending, s.ConfirmBuy().Error);
            s.ClearBuy();

            var actions = new List<PlayAction>();
            s.ActionApplied += actions.Add;
            rig.ChangedCount = 0;
            long goldBefore = s.Shop.Gold;
            Assert.IsTrue(s.ChooseFuturesShortfall(view.ContractId, FuturesShortfallChoice.DeliverPartial).Ok);

            Assert.AreEqual(1, rig.ChangedCount);
            var a = actions.Single();
            Assert.AreEqual(PlayActionKind.FuturesChoice, a.Kind);
            Assert.AreEqual(view.ContractId, a.ContractId);
            Assert.AreEqual(FuturesShortfallChoice.DeliverPartial, a.Choice);
            Assert.AreEqual(goldBefore - view.PartialPayment, s.Shop.Gold);
            Assert.AreEqual(0, s.FuturesPendingChoices.Count);
            Assert.AreEqual(0, s.FuturesContracts.Entries.Count);
            Assert.IsTrue(s.OpenBusiness().Ok);
        }

        [Test]
        public void Choose_rejects_unknown_contracts_wrong_state_and_wrong_phase()
        {
            var rig = AwaitingRig();
            var s = rig.Session;
            string before = SessionTestFactory.Fingerprint(rig);
            rig.ChangedCount = 0;
            Assert.AreEqual(DomainError.FuturesNoSuchContract, s.ChooseFuturesShortfall(99, FuturesShortfallChoice.Extend).Error);
            Assert.AreEqual(DomainError.InvalidQuantity, s.ChooseFuturesShortfall(1, (FuturesShortfallChoice)9).Error);
            Assert.AreEqual(0, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));

            Assert.IsTrue(s.ChooseFuturesShortfall(1, FuturesShortfallChoice.Extend).Ok);
            Assert.AreEqual(DomainError.FuturesNotAwaitingChoice, s.ChooseFuturesShortfall(1, FuturesShortfallChoice.Extend).Error);
            var entry = s.FuturesContracts.Entries.Single();
            Assert.AreEqual(FuturesStatus.Extended, entry.Status);
            Assert.AreEqual(0, entry.DaysLeft);

            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.AreEqual(DomainError.WrongStage, s.ChooseFuturesShortfall(1, FuturesShortfallChoice.Extend).Error);
        }

        [Test]
        public void Boards_are_frozen_during_the_night_so_the_morning_does_not_leak()
        {
            var rig = Unlocked();
            var s = rig.Session;
            Open(s, Ore, 20, 2, 5);
            DrainGuild(rig, 2000);
            SessionTestFactory.FinishDay(s);
            SessionTestFactory.ClearOverflow(s);
            DrainGuild(rig);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);
            Assert.IsTrue(rig.Sim.Futures.HasAwaitingChoice, "도메인은 이미 다음 아침이다");

            Assert.AreEqual(FuturesStatus.Open, s.FuturesContracts.Entries.Single().Status);
            Assert.AreEqual(0, s.FuturesPendingChoices.Count);
            Assert.IsNotNull(s.FuturesBoard);

            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(FuturesStatus.AwaitingChoice, s.FuturesContracts.Entries.Single().Status);
        }

        // ── 아침 알림 · 결산 영수증 ───────────────────────────────

        [Test]
        public void Morning_notice_lists_reverse_contracts_due_today_with_required_and_held()
        {
            var rig = Unlocked();
            var s = rig.Session;
            Open(s, Sword, 20, 2, 2); // 만기 3일 차
            rig.Sim.Shop.AddToWarehouse(Sword, 1);
            SessionTestFactory.FinishDay(s); // 2일 차 아침
            Assert.AreEqual(0, s.Morning.Futures.ReverseDue.Count);
            SessionTestFactory.FinishDay(s); // 3일 차 아침 — 오늘 만기

            var due = s.Morning.Futures.ReverseDue.Single();
            Assert.AreEqual(Sword, due.Item);
            Assert.AreEqual(2, due.RequiredQuantity);
            Assert.AreEqual(s.Shop.ItemOf(Sword).InWarehouse + s.Shop.ItemOf(Sword).OnCounter, due.HeldQuantity);
            Assert.AreEqual(due.HeldQuantity >= 2, due.Enough);
        }

        [Test]
        public void Settlement_receipt_includes_reverse_payout_in_net_profit()
        {
            var rig = Unlocked();
            var s = rig.Session;
            Open(s, Sword, 20, 2, 2);
            var c = rig.Sim.Futures.Contracts.Single();
            rig.Sim.Shop.AddToWarehouse(Sword, 5);
            SessionTestFactory.FinishDay(s);
            SessionTestFactory.FinishDay(s); // 3일 차 ShopOps (만기일)
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Settlement, s.Phase);

            var r = s.Settlement;
            var f = r.Futures;
            Assert.AreEqual(c.Notional, f.Received);
            Assert.AreEqual(c.Margin, f.MarginReturned);
            Assert.AreEqual(0, f.MarginForfeited);
            Assert.AreEqual(0, f.GoodsCost);
            Assert.AreEqual(0, f.MarginDeposited, "계약은 1일 차에 맺었다");
            Assert.AreEqual(FuturesOutcome.Delivered, f.Lines.Single().Outcome);
            Assert.AreEqual(f.Received, f.NetEffect);
            Assert.AreEqual(r.Revenue - r.Expenses + r.FuturesMoney, r.NetProfit);
            Assert.AreEqual(c.Notional + c.Margin, r.FuturesExpiredMoney, "대금 + 반환 증거금");
        }

        [Test]
        public void Settlement_receipt_counts_fee_on_the_signing_day_but_not_the_margin_deposit()
        {
            var rig = Unlocked(new SimulationParameters { FuturesFeeRate = 0.05 });
            var s = rig.Session;
            Open(s, Ore, 20, 2, 3);
            var c = rig.Sim.Futures.Contracts.Single();
            Assert.Greater(c.Fee, 0);
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);

            var r = s.Settlement;
            Assert.AreEqual(c.Fee, r.Futures.Fee);
            Assert.AreEqual(c.Margin, r.Futures.MarginDeposited);
            Assert.AreEqual(-c.Fee, r.Futures.NetEffect);
            Assert.AreEqual(-(c.Margin + c.Fee), r.FuturesOpenedMoney, "체결 계약: 증거금과 수수료가 나간다");
            Assert.AreEqual(r.Revenue - r.Expenses + r.FuturesMoney, r.NetProfit);
        }

        [Test]
        public void Settlement_receipt_counts_leverage_goods_cost_on_delivery_day()
        {
            var rig = Unlocked();
            var s = rig.Session;
            Open(s, Ore, 20, 2, 3);
            var c = rig.Sim.Futures.Contracts.Single();
            SessionTestFactory.FinishDay(s);
            SessionTestFactory.FinishDay(s); // 3일 차 아침: 만기 처리
            Assert.AreEqual(FuturesStatus.Settled, c.Status, "길드 물량이 충분하면 전량 인도된다");

            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            var r = s.Settlement;
            Assert.AreEqual(c.Notional, r.Futures.GoodsCost);
            Assert.AreEqual(-c.Remainder, r.FuturesExpiredMoney, "아침 잔금");
            Assert.AreEqual(r.Revenue - r.Expenses + r.FuturesMoney, r.NetProfit);
        }

        // ── 저장 / 복원 ──────────────────────────────────────────

        static string Describe(Rig rig)
        {
            var s = rig.Session;
            var sb = new System.Text.StringBuilder(SessionTestFactory.Fingerprint(rig));
            foreach (var e in s.FuturesContracts.Entries)
                sb.Append('|').Append(e.Id).Append(e.Item).Append(e.Quantity).Append(e.ContractPrice).Append(e.Status).Append(e.DaysLeft).Append(e.UnrealizedPnl);
            foreach (var row in s.FuturesBoard.Rows)
                sb.Append('|').Append(row.Item).Append(row.QMax).Append(row.Leverage10).Append(row.Term).Append(row.Quantity);
            sb.Append('|').Append(rig.Sim.Futures.MarginHeld).Append(',').Append(rig.Sim.Futures.Escrow).Append(',').Append(rig.Sim.Futures.Contracts.Count);
            return sb.ToString();
        }

        [Test]
        public void Save_and_replay_reproduce_the_same_state_with_futures_actions()
        {
            const int seed = 11;
            var original = SessionTestFactory.NewRig(seed);
            SaveGame save = null;
            using (var recorder = new SaveRecorder(original.Session, seed, "hash"))
            {
                recorder.Committed += g => save = g;
                var s = original.Session;

                // 마석은 하루에 몇 개씩만 풀리므로 5개가 모일 때까지 사 모은 뒤 해금하고 두 건을 맺는다.
                for (int day = 0; day < 12 && s.Shop.ItemOf(ItemId.ManaStone).InWarehouse < 5; day++)
                {
                    int available = Math.Min(s.Quote.RowOf(ItemId.ManaStone).AvailableToBuy, 5 - s.Shop.ItemOf(ItemId.ManaStone).InWarehouse);
                    if (available > 0)
                    {
                        Assert.IsTrue(s.SetBuy(ItemId.ManaStone, available).Ok);
                        Assert.IsTrue(s.ConfirmBuy().Ok);
                    }
                    if (s.Shop.ItemOf(ItemId.ManaStone).InWarehouse < 5) SessionTestFactory.FinishDay(s);
                }
                var unlock = s.Research(ResearchId.FuturesUnlock);
                Assert.IsTrue(unlock.Ok, unlock.ToString());
                Open(s, Ore, 20, 3, 2);
                Open(s, Sword, 20, 2, 1);
                SessionTestFactory.FinishDay(s);
                SessionTestFactory.FinishDay(s);
                SessionTestFactory.FinishDay(s);
                SessionTestFactory.FinishDay(s);
            }

            Assert.IsNotNull(save);
            Assert.AreEqual(2, save.Actions.Count(a => a.Kind == PlayActionKind.FuturesOpen));

            var restored = SessionTestFactory.NewRig(seed);
            var result = SaveReplayer.Replay(restored.Session, save);
            Assert.IsTrue(result.Ok, result.ToString());
            Assert.AreEqual(Describe(original), Describe(restored));
            Assert.AreEqual(original.Session.Shop.Gold, restored.Session.Shop.Gold);
        }

        [Test]
        public void Replay_of_bad_futures_actions_fails_without_throwing()
        {
            var fresh = SessionTestFactory.NewRig(3);
            var open = new PlayAction(PlayActionKind.FuturesOpen, 1, GamePhase.ShopOps, new[] { new ItemAmount(Ore, 1) }, null, 0, 20, 2);
            var r = SaveReplayer.Replay(fresh.Session, new SaveGame(SaveGame.CurrentVersion, 3, "h", 1, new[] { open }));
            Assert.IsFalse(r.Ok); // 해금 전

            var choice = new PlayAction(PlayActionKind.FuturesChoice, 1, GamePhase.ShopOps, null, null, 0, contractId: 1, choice: FuturesShortfallChoice.Extend);
            r = SaveReplayer.Replay(SessionTestFactory.NewRig(3).Session, new SaveGame(SaveGame.CurrentVersion, 3, "h", 1, new[] { choice }));
            Assert.IsFalse(r.Ok); // 그런 계약이 없다

            var noChoice = new PlayAction(PlayActionKind.FuturesChoice, 1, GamePhase.ShopOps, null, null, 0);
            r = SaveReplayer.Replay(SessionTestFactory.NewRig(3).Session, new SaveGame(SaveGame.CurrentVersion, 3, "h", 1, new[] { noChoice }));
            Assert.IsFalse(r.Ok);
        }
    }
}
