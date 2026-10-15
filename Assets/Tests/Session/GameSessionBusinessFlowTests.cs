using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // 영업 개시가 확정하지 않은 초안(진열 포함)을 버리는 규칙, 정산 중 진열/확장 규칙, 연출용 손님 수.
    [TestFixture]
    public class GameSessionBusinessFlowTests
    {
        // 매대 4칸이 포션으로 가득 찬 채 시작한다. 창고에는 포션 10 + 식량 10이 더 있다.
        static Rig FullCounterRig()
        {
            var rig = SessionTestFactory.NewRig(p: new SimulationParameters { InitialCapCounter = 4 });
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 14);
            rig.Sim.Shop.AddToWarehouse(ItemId.Rations, 10);
            rig.Sim.SetCounter(ItemId.Potion, 4);
            Assert.IsTrue(rig.Session.ClearDisplay().Ok); // 도메인에서 차린 매대에 초안을 맞춘다
            rig.ChangedCount = 0;
            return rig;
        }

        // ── 영업 개시와 진열 초안 ─────────────────────────────────

        [Test]
        public void OpenBusiness_discards_every_unconfirmed_draft_including_display()
        {
            var rig = SessionTestFactory.NewRig();
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 6);
            var s = rig.Session;
            Assert.IsTrue(s.SetDisplay(ItemId.IronSword, 4).Ok);
            Assert.IsTrue(s.SetBuy(ItemId.Herb, 3).Ok);   // 확정하지 않은 매입
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.IronSword).OnCounter, "초안일 뿐 아직 진열하지 않았다");
            rig.ChangedCount = 0;

            Assert.IsTrue(s.CanOpenBusiness().Ok);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.AreEqual(1, rig.ChangedCount, "Changed는 정확히 한 번");
            Assert.AreEqual(GamePhase.Business, s.Phase);

            Assert.AreEqual(0, s.Business.SoldOf(ItemId.IronSword).Quantity, "확정하지 않은 진열은 반영되지 않아 팔 것이 없다");
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.IronSword).OnCounter, "매대는 그대로");
            Assert.AreEqual(6, s.Shop.ItemOf(ItemId.IronSword).InWarehouse, "창고도 그대로");

            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(0, s.Settlement.PurchaseCost, "확정하지 않은 매입은 버려진다");
            Assert.AreEqual(0, s.DisplayDraft.LineOf(ItemId.IronSword).Target,
                "정산이 시작될 때 진열 초안은 매대에서 다시 시작한다");
        }

        [Test]
        public void A_confirmed_display_is_sold_while_a_later_unconfirmed_change_is_not_applied()
        {
            var rig = FullCounterRig();
            var s = rig.Session;
            s.SetDisplay(ItemId.Potion, 0);
            s.SetDisplay(ItemId.Rations, 4);          // 확정하지 않음
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.Rations).OnCounter);
            Assert.AreEqual(10, s.Shop.ItemOf(ItemId.Rations).InWarehouse);
            Assert.AreEqual(4, s.Shop.ItemOf(ItemId.Potion).OnCounter + s.Business.SoldOf(ItemId.Potion).Quantity,
                "매대의 포션은 그대로 영업에 나선다");
        }

        [Test]
        public void An_invalid_display_draft_does_not_block_OpenBusiness()
        {
            var rig = FullCounterRig();
            var s = rig.Session;
            s.SetDisplay(ItemId.Potion, 0);
            s.SetDisplay(ItemId.Rations, 4);
            Assert.IsTrue(s.DisplayDraft.CanConfirm.Ok);

            // 초안을 세운 뒤 도메인 쪽에서 식량 재고가 사라졌다 — 확정했다면 늘리기가 실패했을 초안.
            rig.Sim.Discard(ItemId.Rations, 10);
            Assert.AreEqual(DomainError.NotEnoughStock, s.DisplayDraft.CanConfirm.Error, "확정하려면 실패했을 초안");

            Assert.IsTrue(s.CanOpenBusiness().Ok, "확정하지 않은 초안은 영업 개시와 상관없다");
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.AreEqual(GamePhase.Business, s.Phase);
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.Rations).OnCounter);
            Assert.AreEqual(4, s.Shop.ItemOf(ItemId.Potion).OnCounter + s.Business.SoldOf(ItemId.Potion).Quantity);
        }

        // ── 정산: 진열 · 폐기 가능 ───────────────────────────────

        [Test]
        public void Display_commands_work_in_Settlement()
        {
            var rig = SessionTestFactory.NewRig();
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 10);
            var s = rig.Session;
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Settlement, s.Phase);

            var draft = s.DisplayDraft;
            Assert.IsNotNull(draft);
            Assert.AreEqual(0, draft.LineOf(ItemId.Potion).Target);

            Assert.IsTrue(s.SetDisplayMax(ItemId.Potion).Ok);
            Assert.AreEqual(10, s.DisplayDraft.LineOf(ItemId.Potion).Target);
            Assert.IsTrue(s.ClearDisplay().Ok);
            Assert.AreEqual(0, s.DisplayDraft.LineOf(ItemId.Potion).Target);

            Assert.IsTrue(s.SetDisplay(ItemId.Potion, 6).Ok);
            rig.ChangedCount = 0;
            Assert.IsTrue(s.ConfirmDisplay().Ok);
            Assert.AreEqual(1, rig.ChangedCount);
            Assert.AreEqual(6, s.Shop.ItemOf(ItemId.Potion).OnCounter);
            Assert.AreEqual(4, s.Shop.ItemOf(ItemId.Potion).InWarehouse);
            Assert.IsTrue(s.Discard(ItemId.Potion, 1).Ok, "폐기도 그대로 가능하다");
        }

        [Test]
        public void Buying_and_crafting_are_rejected_in_Settlement()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);

            string before = SessionTestFactory.Fingerprint(rig);
            rig.ChangedCount = 0;
            Assert.AreEqual(DomainError.WrongStage, s.SetBuy(ItemId.Herb, 1).Error);
            Assert.AreEqual(DomainError.WrongStage, s.ConfirmBuy().Error);
            Assert.AreEqual(DomainError.WrongStage, s.SetCraft(ItemId.Herb, 1).Error);
            Assert.AreEqual(DomainError.WrongStage, s.ConfirmCraft().Error);
            Assert.AreEqual(0, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));

            // 도메인도 같은 규칙이다.
            Assert.AreEqual(DomainError.WrongStage, rig.Sim.CanBuy(ItemId.Herb, 1));
            Assert.AreEqual(DomainError.WrongStage, rig.Sim.CanLoadWorkshop(ItemId.Herb, 1));
        }

        // ── 연출용 손님 수 ───────────────────────────────────────

        [Test]
        public void CustomerCount_is_one_plus_N_over_100_with_N_between_half_the_population_and_all_of_it()
        {
            for (int seed = 0; seed < 10; seed++)
            {
                var rig = SessionTestFactory.NewRig(presentationSeed: seed);
                var s = rig.Session;
                for (int day = 1; day <= 4; day++)
                {
                    int pop = (int)Math.Max(1, Math.Floor(s.Debug.Population)); // Session은 max(1, ⌊N⌋)로 센다
                    SessionTestFactory.ClearOverflow(s);
                    Assert.IsTrue(s.OpenBusiness().Ok);
                    int customers = s.Business.CustomerCount;
                    Assert.GreaterOrEqual(customers, 1 + ((pop + 1) / 2) / 100, $"seed {seed} day {day} pop {pop}");
                    Assert.LessOrEqual(customers, 1 + pop / 100, $"seed {seed} day {day} pop {pop}");
                    Assert.IsTrue(s.Continue().Ok);
                    SessionTestFactory.ClearOverflow(s);
                    Assert.IsTrue(s.Continue().Ok);
                    Assert.IsTrue(s.Continue().Ok);
                }
            }
        }

        [Test]
        public void CustomerCount_is_reproducible_per_presentation_seed_and_never_changes_the_economy()
        {
            var a = SessionTestFactory.NewRig(seed: 11, presentationSeed: 1);
            var b = SessionTestFactory.NewRig(seed: 11, presentationSeed: 1);
            var c = SessionTestFactory.NewRig(seed: 11, presentationSeed: 999);

            for (int day = 1; day <= 6; day++)
            {
                foreach (var rig in new[] { a, b, c })
                {
                    var s = rig.Session;
                    s.SetBuyMax(ItemId.Herb); s.ConfirmBuy();
                    s.SetCraftMax(ItemId.Herb); s.ConfirmCraft();
                    SessionTestFactory.ClearOverflow(s);
                    Assert.IsTrue(s.OpenBusiness().Ok);
                }
                Assert.AreEqual(a.Session.Business.CustomerCount, b.Session.Business.CustomerCount, $"day {day}: 같은 연출 시드는 같은 손님 수");
                foreach (var rig in new[] { a, b, c })
                {
                    var s = rig.Session;
                    Assert.IsTrue(s.Continue().Ok);
                    SessionTestFactory.ClearOverflow(s);
                    Assert.IsTrue(s.Continue().Ok);
                    Assert.IsTrue(s.Continue().Ok);
                }
                // 연출 시드가 달라도 경제는 한 글자도 다르지 않다.
                Assert.AreEqual(SessionTestFactory.Fingerprint(a), SessionTestFactory.Fingerprint(c), $"day {day}");
                Assert.AreEqual(SessionTestFactory.Fingerprint(a), SessionTestFactory.Fingerprint(b), $"day {day}");
            }
        }
    }
}
