using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    [TestFixture]
    public class GameSessionDisplayTests
    {
        // 매대 4칸이 포션으로 가득 찬 채 ShopOps에 들어선다. 창고에는 포션 10 + 식량 10이 더 있다.
        // (도메인 쪽에서 세계를 차린다 — 세션 명령으로는 시작 재고를 만들 수 없다.)
        static Rig FullCounterRig(int extraWarehouse = 0)
        {
            var rig = SessionTestFactory.NewRig(p: new SimulationParameters { InitialCounterCapacity = 4 }, startAtShopOps: false);
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 14);
            rig.Sim.Shop.AddToWarehouse(ItemId.Rations, 10);
            if (extraWarehouse > 0) rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, extraWarehouse);
            rig.Sim.SetCounter(ItemId.Potion, 4);
            Assert.IsTrue(rig.Session.Continue().Ok);
            rig.ChangedCount = 0;
            return rig;
        }

        [Test]
        public void Display_draft_starts_at_the_current_counter()
        {
            var rig = FullCounterRig();
            var draft = rig.Session.DisplayDraft;

            Assert.AreEqual(ItemIds.Products.Length, draft.Lines.Count);
            Assert.AreEqual(4, draft.LineOf(ItemId.Potion).Target);
            Assert.AreEqual(4, draft.LineOf(ItemId.Potion).OnCounter);
            Assert.AreEqual(10, draft.LineOf(ItemId.Potion).InWarehouse);
            Assert.AreEqual(0, draft.LineOf(ItemId.Rations).Target);
            Assert.AreEqual(4, draft.CounterUsedAfter);
            Assert.AreEqual(4, draft.CounterCapacity);
            Assert.AreEqual(DomainError.InvalidQuantity, draft.CanConfirm.Error, "바뀐 줄이 없으면 확정할 게 없다");
        }

        [Test]
        public void A_swap_at_a_full_counter_succeeds_because_decreases_are_applied_before_increases()
        {
            var rig = FullCounterRig();
            var s = rig.Session;

            // 도메인에 늘리기부터 시키면 매대가 가득 차 있어 거절된다 — 순서가 중요하다는 증거.
            Assert.AreEqual(DomainError.CounterFull, rig.Sim.CanSetCounter(ItemId.Rations, 4));

            Assert.IsTrue(s.SetDisplay(ItemId.Potion, 0).Ok);
            Assert.IsTrue(s.SetDisplay(ItemId.Rations, 4).Ok);
            var draft = s.DisplayDraft;
            Assert.AreEqual(4, draft.CounterUsedAfter);
            Assert.IsTrue(draft.CanConfirm.Ok);

            Assert.IsTrue(s.ConfirmDisplay().Ok);
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.Potion).OnCounter);
            Assert.AreEqual(14, s.Shop.ItemOf(ItemId.Potion).InWarehouse, "내린 포션은 창고로 돌아간다");
            Assert.AreEqual(4, s.Shop.ItemOf(ItemId.Rations).OnCounter);
            Assert.AreEqual(6, s.Shop.ItemOf(ItemId.Rations).InWarehouse);
            Assert.AreEqual(4, s.Shop.Counter.Used);

            var after = s.DisplayDraft;
            Assert.AreEqual(0, after.LineOf(ItemId.Potion).Target, "확정하면 초안이 지금 매대에서 다시 시작한다");
            Assert.AreEqual(4, after.LineOf(ItemId.Rations).Target);
            Assert.AreEqual(3, rig.ChangedCount, "SetDisplay 두 번 + Confirm 한 번 = Changed 3번");
        }

        [Test]
        public void Max_target_leaves_room_for_the_other_draft_lines_and_is_bounded_by_stock()
        {
            var rig = FullCounterRig();
            var s = rig.Session;

            // 매대가 이미 가득 차 있어서 식량은 자리가 없다.
            Assert.IsTrue(s.SetDisplay(ItemId.Rations, 100).Ok);
            Assert.AreEqual(0, s.DisplayDraft.LineOf(ItemId.Rations).Target);
            Assert.AreEqual(0, s.DisplayDraft.LineOf(ItemId.Rations).MaxTarget);

            // 포션을 1로 줄이면 식량이 3칸 얻는다.
            Assert.IsTrue(s.SetDisplay(ItemId.Potion, 1).Ok);
            Assert.AreEqual(3, s.DisplayDraft.LineOf(ItemId.Rations).MaxTarget);
            Assert.IsTrue(s.SetDisplayMax(ItemId.Rations).Ok);
            Assert.AreEqual(3, s.DisplayDraft.LineOf(ItemId.Rations).Target);
            // 그리고 포션의 최대는 이제 식량이 쓰는 3칸을 뺀 1이다.
            Assert.AreEqual(1, s.DisplayDraft.LineOf(ItemId.Potion).MaxTarget);

            Assert.AreEqual(DomainError.InvalidQuantity, s.SetDisplay(ItemId.Potion, -1).Error);
            Assert.AreEqual(DomainError.NotAProduct, s.SetDisplay(ItemId.Herb, 1).Error);
            Assert.AreEqual(DomainError.NotAProduct, s.SetDisplayMax(ItemId.Herb).Error);
        }

        [Test]
        public void Max_target_is_bounded_by_the_stock_when_the_counter_has_room()
        {
            var rig = SessionTestFactory.NewRig(startAtShopOps: false);
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 10);
            rig.Session.Continue();
            var s = rig.Session;

            Assert.IsTrue(s.SetDisplayMax(ItemId.Potion).Ok);
            Assert.AreEqual(10, s.DisplayDraft.LineOf(ItemId.Potion).Target, "매대 30칸이 넉넉하니 창고 재고가 한도다");
            Assert.IsTrue(s.ConfirmDisplay().Ok);
            Assert.AreEqual(10, s.Shop.ItemOf(ItemId.Potion).OnCounter);
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.Potion).InWarehouse);
        }

        [Test]
        public void Expected_revenue_is_target_times_price()
        {
            var rig = SessionTestFactory.NewRig(startAtShopOps: false);
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 6);
            rig.Sim.Shop.AddToWarehouse(ItemId.LeatherArmor, 6);
            rig.Session.Continue();
            var s = rig.Session;

            s.SetDisplay(ItemId.IronSword, 4);
            s.SetDisplay(ItemId.LeatherArmor, 2);
            var draft = s.DisplayDraft;
            int swordPrice = s.Quote.RowOf(ItemId.IronSword).Price;
            int armorPrice = s.Quote.RowOf(ItemId.LeatherArmor).Price;

            Assert.AreEqual(swordPrice, draft.LineOf(ItemId.IronSword).Price);
            Assert.AreEqual(4L * swordPrice, draft.LineOf(ItemId.IronSword).ExpectedRevenue);
            Assert.AreEqual(2L * armorPrice, draft.LineOf(ItemId.LeatherArmor).ExpectedRevenue);
            Assert.AreEqual(4L * swordPrice + 2L * armorPrice, draft.TotalExpectedRevenue);
            Assert.AreEqual(6, draft.CounterUsedAfter);
        }

        [Test]
        public void ClearDisplay_returns_to_the_current_counter()
        {
            var rig = FullCounterRig();
            var s = rig.Session;
            s.SetDisplay(ItemId.Potion, 0);
            s.SetDisplay(ItemId.Rations, 4);
            Assert.IsTrue(s.ClearDisplay().Ok);
            Assert.AreEqual(4, s.DisplayDraft.LineOf(ItemId.Potion).Target);
            Assert.AreEqual(0, s.DisplayDraft.LineOf(ItemId.Rations).Target);
            Assert.AreEqual(4, s.Shop.ItemOf(ItemId.Potion).OnCounter, "매대는 그대로");
        }

        [Test]
        public void ConfirmDisplay_is_all_or_nothing_when_the_warehouse_cannot_take_the_returned_goods()
        {
            // 창고를 꽉 채워 둔다(포션 10 + 식량 10 + 철검 80 = 100/100): 포션을 내리면 4개가 들어갈 자리가 없다.
            var rig = FullCounterRig(extraWarehouse: 80);
            var s = rig.Session;
            Assert.AreEqual(0, s.Shop.Warehouse.Overflow);
            Assert.AreEqual(s.Shop.Warehouse.EffectiveCapacity, s.Shop.Warehouse.Used);

            s.SetDisplay(ItemId.Potion, 0);
            s.SetDisplay(ItemId.Rations, 4);
            Assert.AreEqual(DomainError.WouldOverflow, s.DisplayDraft.CanConfirm.Error);

            string before = SessionTestFactory.Fingerprint(rig);
            int events = rig.ChangedCount;
            Assert.AreEqual(DomainError.WouldOverflow, s.ConfirmDisplay().Error);
            Assert.AreEqual(events, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));
            Assert.AreEqual(4, s.Shop.ItemOf(ItemId.Potion).OnCounter);
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.Rations).OnCounter);
        }

        [Test]
        public void ConfirmDisplay_does_not_apply_the_decrease_when_the_increase_would_fail()
        {
            var rig = FullCounterRig();
            var s = rig.Session;
            s.SetDisplay(ItemId.Potion, 0);
            s.SetDisplay(ItemId.Rations, 4);
            Assert.IsTrue(s.DisplayDraft.CanConfirm.Ok);

            // 초안을 세운 뒤 도메인 쪽에서 식량 재고가 사라졌다 — 늘리기가 실패할 텐데 줄이기만 먼저 반영되면 안 된다.
            rig.Sim.Discard(ItemId.Rations, 10);
            string before = SessionTestFactory.Fingerprint(rig);
            int events = rig.ChangedCount;

            Assert.AreEqual(DomainError.NotEnoughStock, s.ConfirmDisplay().Error);
            Assert.AreEqual(4, s.Shop.ItemOf(ItemId.Potion).OnCounter, "줄이기가 반쯤 적용된 채 남지 않는다");
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));
            Assert.AreEqual(events, rig.ChangedCount);
        }

        [Test]
        public void Discarding_stock_pulls_the_display_draft_back_to_what_is_left()
        {
            var rig = SessionTestFactory.NewRig(startAtShopOps: false);
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 10);
            rig.Session.Continue();
            var s = rig.Session;

            s.SetDisplayMax(ItemId.Potion);
            Assert.AreEqual(10, s.DisplayDraft.LineOf(ItemId.Potion).Target);
            Assert.IsTrue(s.Discard(ItemId.Potion, 6).Ok);
            Assert.AreEqual(4, s.DisplayDraft.LineOf(ItemId.Potion).Target);
            Assert.IsTrue(s.DisplayDraft.CanConfirm.Ok);
        }

        [Test]
        public void Expanding_the_counter_raises_the_maximum()
        {
            var rig = FullCounterRig();
            var s = rig.Session;
            Assert.AreEqual(0, s.DisplayDraft.LineOf(ItemId.Rations).MaxTarget);
            int step = s.Upgrades.ZoneOf(ExpansionZone.Counter).Step;

            Assert.IsTrue(s.Expand(ExpansionZone.Counter).Ok);
            Assert.AreEqual(4 + step, s.Shop.Counter.Capacity);
            Assert.AreEqual(System.Math.Min(10, step), s.DisplayDraft.LineOf(ItemId.Rations).MaxTarget);
        }
    }
}
