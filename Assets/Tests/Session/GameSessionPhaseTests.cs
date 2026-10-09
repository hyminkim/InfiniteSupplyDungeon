using System;
using System.Collections.Generic;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    [TestFixture]
    public class GameSessionPhaseTests
    {
        static readonly GamePhase[] AllPhases =
            { GamePhase.ShopOps, GamePhase.Business, GamePhase.Settlement, GamePhase.Night };

        sealed class Command
        {
            public string Name;
            public Func<GameSession, CommandResult> Call;
            public GamePhase[] LegalIn;
        }

        static readonly GamePhase[] ShopOpsOnly = { GamePhase.ShopOps };
        static readonly GamePhase[] ShopOpsOrSettlement = { GamePhase.ShopOps, GamePhase.Settlement };

        static readonly Command[] Commands =
        {
            new Command { Name = "Continue", Call = s => s.Continue(),
                LegalIn = new[] { GamePhase.Business, GamePhase.Settlement, GamePhase.Night } },
            new Command { Name = "OpenBusiness", Call = s => s.OpenBusiness(), LegalIn = ShopOpsOnly },
            new Command { Name = "SetBuy", Call = s => s.SetBuy(ItemId.IronOre, 1), LegalIn = ShopOpsOnly },
            new Command { Name = "SetBuyMax", Call = s => s.SetBuyMax(ItemId.IronOre), LegalIn = ShopOpsOnly },
            new Command { Name = "ClearBuy", Call = s => s.ClearBuy(), LegalIn = ShopOpsOnly },
            new Command { Name = "ConfirmBuy", Call = s => s.ConfirmBuy(), LegalIn = ShopOpsOnly },
            new Command { Name = "SetCraft", Call = s => s.SetCraft(ItemId.IronOre, 2), LegalIn = ShopOpsOnly },
            new Command { Name = "SetCraftMax", Call = s => s.SetCraftMax(ItemId.IronOre), LegalIn = ShopOpsOnly },
            new Command { Name = "ClearCraft", Call = s => s.ClearCraft(), LegalIn = ShopOpsOnly },
            new Command { Name = "ConfirmCraft", Call = s => s.ConfirmCraft(), LegalIn = ShopOpsOnly },
            new Command { Name = "SetDisplay", Call = s => s.SetDisplay(ItemId.IronSword, 1), LegalIn = ShopOpsOrSettlement },
            new Command { Name = "SetDisplayMax", Call = s => s.SetDisplayMax(ItemId.IronSword), LegalIn = ShopOpsOrSettlement },
            new Command { Name = "ClearDisplay", Call = s => s.ClearDisplay(), LegalIn = ShopOpsOrSettlement },
            new Command { Name = "ConfirmDisplay", Call = s => s.ConfirmDisplay(), LegalIn = ShopOpsOrSettlement },
            new Command { Name = "Research", Call = s => s.Research(ItemId.IronSword), LegalIn = ShopOpsOnly },
            new Command { Name = "Discard", Call = s => s.Discard(ItemId.Potion, 1), LegalIn = ShopOpsOrSettlement },
            new Command { Name = "Expand", Call = s => s.Expand(ExpansionZone.Workshop), LegalIn = ShopOpsOnly },
            new Command { Name = "RepairWarehouse", Call = s => s.RepairWarehouse(), LegalIn = ShopOpsOrSettlement },
        };

        [Test]
        public void Session_starts_on_day_1_in_ShopOps_without_a_morning()
        {
            var rig = SessionTestFactory.NewRig();
            Assert.AreEqual(GamePhase.ShopOps, rig.Session.Phase);
            Assert.AreEqual(1, rig.Session.Day);
            Assert.IsNull(rig.Session.Morning);
            Assert.AreEqual(DayStage.Trading, rig.Sim.Stage);
        }

        [Test]
        public void Constructor_initializes_a_fresh_sim_but_accepts_an_initialized_one()
        {
            var fresh = new EconomySimulation(SimulationParameters.Default, new Random(3));
            Assert.AreEqual(0, fresh.Day);
            var session = new GameSession(fresh);
            Assert.AreEqual(1, fresh.Day);
            Assert.AreEqual(1, session.Day);

            var ready = new EconomySimulation(SimulationParameters.Default, new Random(3));
            ready.Initialize();
            Assert.DoesNotThrow(() => new GameSession(ready));
        }

        [Test]
        public void Constructor_rejects_a_sim_that_is_already_in_settlement()
        {
            var sim = new EconomySimulation(SimulationParameters.Default, new Random(3));
            sim.Initialize();
            sim.OpenBusiness();
            Assert.Throws<ArgumentException>(() => new GameSession(sim));
            Assert.Throws<ArgumentNullException>(() => new GameSession(null));
        }

        [Test]
        public void Create_builds_a_session_from_a_seed()
        {
            var session = GameSession.Create(SimulationParameters.Default, 5);
            Assert.AreEqual(GamePhase.ShopOps, session.Phase);
            Assert.AreEqual(1, session.Quote.Day);
        }

        [Test]
        public void Phases_advance_in_order_over_three_days_and_Changed_fires_once_per_step()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            var seen = new List<string>();
            void Note() => seen.Add($"{s.Phase}@{s.Day}");

            Note(); // ShopOps@1
            int successes = 0;
            void Step(Func<CommandResult> command)
            {
                Assert.IsTrue(command().Ok);
                successes++;
                Note();
                Assert.AreEqual(successes, rig.ChangedCount, "Changed는 성공한 단계마다 정확히 한 번");
            }

            for (int day = 1; day <= 3; day++)
            {
                Step(() => s.OpenBusiness());                                   // → Business
                Step(() => s.Continue());                                       // → Settlement
                SessionTestFactory.ClearOverflow(s);
                successes = rig.ChangedCount;                                   // 비우기 성공분은 위 검사에서 빼고 센다
                Step(() => s.Continue());                                       // → Night
                Step(() => s.Continue());                                       // → 다음 날 ShopOps
            }

            CollectionAssert.AreEqual(new[]
            {
                "ShopOps@1",
                "Business@1", "Settlement@1", "Night@1", "ShopOps@2",
                "Business@2", "Settlement@2", "Night@2", "ShopOps@3",
                "Business@3", "Settlement@3", "Night@3", "ShopOps@4",
            }, seen);
            Assert.AreEqual(4, rig.Sim.Day);
        }

        [Test]
        public void A_night_leads_back_to_ShopOps_of_the_next_day_and_Continue_is_rejected_in_ShopOps()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.AreEqual(GamePhase.ShopOps, s.Phase);
            Assert.AreEqual(1, s.Day);
            Assert.AreEqual(DomainError.WrongStage, s.CanContinue().Error);
            Assert.AreEqual(DomainError.WrongStage, s.Continue().Error);

            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);
            Assert.IsTrue(s.CanContinue().Ok);

            rig.ChangedCount = 0;
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(1, rig.ChangedCount);
            Assert.AreEqual(GamePhase.ShopOps, s.Phase);
            Assert.AreEqual(2, s.Day);
            Assert.IsNull(s.Business, "새 날의 ShopOps에서는 어제 영업 결과가 사라진다");
            Assert.IsNotNull(s.Morning);
            Assert.AreEqual(DomainError.WrongStage, s.Continue().Error);
        }

        [Test]
        public void Night_belongs_to_the_day_that_just_ended()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);
            Assert.AreEqual(1, s.Day);
            Assert.AreEqual(2, rig.Sim.Day, "도메인은 밤 안에서 이미 날짜를 넘겼다");
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(2, s.Day);
        }

        [Test]
        public void Every_command_is_rejected_with_WrongStage_outside_its_phases_and_changes_nothing()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            var visited = new HashSet<GamePhase>();

            void CheckIllegalHere()
            {
                visited.Add(s.Phase);
                foreach (var command in Commands)
                {
                    if (Array.IndexOf(command.LegalIn, s.Phase) >= 0) continue;

                    string before = SessionTestFactory.Fingerprint(rig);
                    int events = rig.ChangedCount;
                    var result = command.Call(s);
                    Assert.IsFalse(result.Ok, $"{command.Name} in {s.Phase}");
                    Assert.AreEqual(DomainError.WrongStage, result.Error, $"{command.Name} in {s.Phase}");
                    Assert.AreEqual(events, rig.ChangedCount, $"{command.Name} in {s.Phase}: 거절된 명령은 Changed를 내지 않는다");
                    Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig), $"{command.Name} in {s.Phase}: 상태가 바뀌었다");
                }
            }

            CheckIllegalHere();                          // ShopOps (1일차)
            Assert.IsTrue(s.OpenBusiness().Ok);
            CheckIllegalHere();                          // Business
            Assert.IsTrue(s.Continue().Ok);
            CheckIllegalHere();                          // Settlement
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok);
            CheckIllegalHere();                          // Night
            Assert.IsTrue(s.Continue().Ok);
            CheckIllegalHere();                          // ShopOps (2일차)

            CollectionAssert.AreEquivalent(AllPhases, visited);
        }

        [Test]
        public void Buy_and_craft_drafts_exist_only_in_ShopOps_and_the_display_draft_also_in_Settlement()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.IsNotNull(s.BuyDraft);
            Assert.IsNotNull(s.CraftDraft);
            Assert.IsNotNull(s.DisplayDraft);
            s.OpenBusiness();
            Assert.IsNull(s.BuyDraft);
            Assert.IsNull(s.CraftDraft);
            Assert.IsNull(s.DisplayDraft);
            s.Continue();
            Assert.AreEqual(GamePhase.Settlement, s.Phase);
            Assert.IsNull(s.BuyDraft);
            Assert.IsNull(s.CraftDraft);
            Assert.IsNotNull(s.DisplayDraft);
            SessionTestFactory.ClearOverflow(s);
            s.Continue();
            Assert.AreEqual(GamePhase.Night, s.Phase);
            Assert.IsNull(s.DisplayDraft);
        }

        [Test]
        public void Changed_fires_exactly_once_per_successful_command_and_never_for_a_rejected_one()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;

            Assert.IsTrue(s.SetBuy(ItemId.Herb, 2).Ok);
            Assert.AreEqual(1, rig.ChangedCount);
            Assert.IsTrue(s.SetBuyMax(ItemId.Leather).Ok);
            Assert.AreEqual(2, rig.ChangedCount);
            Assert.IsTrue(s.ClearBuy().Ok);
            Assert.AreEqual(3, rig.ChangedCount);
            Assert.IsTrue(s.SetDisplay(ItemId.Potion, 0).Ok);
            Assert.AreEqual(4, rig.ChangedCount);
            Assert.IsTrue(s.SetDisplayMax(ItemId.Potion).Ok);
            Assert.AreEqual(5, rig.ChangedCount);
            Assert.IsTrue(s.ClearDisplay().Ok);
            Assert.AreEqual(6, rig.ChangedCount);
            Assert.IsTrue(s.Expand(ExpansionZone.Workshop).Ok);
            Assert.AreEqual(7, rig.ChangedCount);
            Assert.IsTrue(s.SetBuy(ItemId.Herb, 2).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.AreEqual(9, rig.ChangedCount);
            Assert.IsTrue(s.SetCraftMax(ItemId.Herb).Ok);
            Assert.IsTrue(s.ConfirmCraft().Ok);
            Assert.AreEqual(11, rig.ChangedCount);
            Assert.IsTrue(s.ClearCraft().Ok);
            Assert.AreEqual(12, rig.ChangedCount);

            int before = rig.ChangedCount;
            Assert.IsFalse(s.SetBuy(ItemId.Herb, -1).Ok);
            Assert.IsFalse(s.SetBuy(ItemId.Potion, 1).Ok);
            Assert.IsFalse(s.ConfirmBuy().Ok);             // 빈 초안
            Assert.IsFalse(s.ConfirmCraft().Ok);           // 빈 초안
            Assert.IsFalse(s.ConfirmDisplay().Ok);         // 바뀐 줄 없음
            Assert.IsFalse(s.Discard(ItemId.Potion, 1).Ok); // 재고 없음
            Assert.IsFalse(s.RepairWarehouse().Ok);        // 손상 아님
            Assert.IsFalse(s.Continue().Ok);               // ShopOps에서는 Continue 불가
            Assert.AreEqual(before, rig.ChangedCount);
        }

        [Test]
        public void CanContinue_and_CanOpenBusiness_mirror_what_the_commands_would_do()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.AreEqual(DomainError.WrongStage, s.CanContinue().Error);
            Assert.IsTrue(s.CanOpenBusiness().Ok);

            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 150);
            Assert.AreEqual(DomainError.OverflowNotCleared, s.CanOpenBusiness().Error);
            int events = rig.ChangedCount;
            Assert.IsFalse(s.OpenBusiness().Ok);
            Assert.AreEqual(GamePhase.ShopOps, s.Phase);
            Assert.AreEqual(events, rig.ChangedCount);
        }

        [Test]
        public void A_day_cannot_be_advanced_twice()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.IsTrue(s.OpenBusiness().Ok);
            var again = s.OpenBusiness();
            Assert.AreEqual(DomainError.WrongStage, again.Error);

            Assert.IsTrue(s.Continue().Ok);
            Assert.IsTrue(s.Continue().Ok); // → Night: EndDay는 여기서 한 번뿐
            int day = rig.Sim.Day;
            Assert.AreEqual(2, day);
            Assert.IsTrue(s.Continue().Ok);  // Night → ShopOps (EndDay를 다시 부르지 않는다)
            Assert.AreEqual(GamePhase.ShopOps, s.Phase);
            Assert.AreEqual(day, rig.Sim.Day);
        }

        [Test]
        public void Same_seed_and_same_commands_give_the_same_world()
        {
            var a = SessionTestFactory.NewRig(seed: 9);
            var b = SessionTestFactory.NewRig(seed: 9);
            for (int i = 0; i < 5; i++)
            {
                a.Session.SetBuyMax(ItemId.Herb); a.Session.ConfirmBuy();
                b.Session.SetBuyMax(ItemId.Herb); b.Session.ConfirmBuy();
                SessionTestFactory.FinishDayAndOpenShop(a.Session);
                SessionTestFactory.FinishDayAndOpenShop(b.Session);
            }
            Assert.AreEqual(SessionTestFactory.Fingerprint(a), SessionTestFactory.Fingerprint(b));
        }
    }
}
