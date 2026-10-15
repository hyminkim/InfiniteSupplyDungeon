using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    [TestFixture]
    public class GameSessionOverflowTests
    {
        [Test]
        public void Overflow_blocks_OpenBusiness_until_discarded()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 100); // 창고 50칸 → 과적 50
            Assert.AreEqual(50, s.Shop.Warehouse.Overflow);

            int events = rig.ChangedCount;
            Assert.AreEqual(DomainError.OverflowNotCleared, s.OpenBusiness().Error);
            Assert.AreEqual(GamePhase.ShopOps, s.Phase);
            Assert.AreEqual(events, rig.ChangedCount);

            Assert.IsTrue(s.Discard(ItemId.Potion, 49).Ok);
            Assert.AreEqual(DomainError.OverflowNotCleared, s.OpenBusiness().Error, "1개가 아직 넘친다");
            Assert.IsTrue(s.Discard(ItemId.Potion, 1).Ok);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.AreEqual(GamePhase.Business, s.Phase);
        }

        // 창고를 꽉 채운 채 매대 없이(0칸) 포션을 만들면 결산에서 과적이 생긴다: 약초 5개를 작업장에 넣어 두고 영업을 열면
        // 제작된 포션 10개(약초 1회 → 포션 2)가 창고로 들어와 창고(50칸)를 넘친다.
        static Rig SettlementOverflowRig()
        {
            var rig = SessionTestFactory.NewRig(p: new SimulationParameters { InitialCapCounter = 0 });
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 45);
            Assert.IsTrue(rig.Session.SetBuy(ItemId.Herb, 5).Ok);
            Assert.IsTrue(rig.Session.ConfirmBuy().Ok);
            Assert.IsTrue(rig.Session.SetCraftMax(ItemId.Herb).Ok);
            Assert.IsTrue(rig.Session.ConfirmCraft().Ok); // 약초 5개가 작업장으로 — 창고는 45/50
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 5); // 창고 50/50
            Assert.IsTrue(rig.Session.OpenBusiness().Ok);
            Assert.IsTrue(rig.Session.Continue().Ok);
            Assert.AreEqual(GamePhase.Settlement, rig.Session.Phase);
            rig.ChangedCount = 0;
            return rig;
        }

        [Test]
        public void Overflow_from_crafting_blocks_the_night_until_discarded()
        {
            var rig = SettlementOverflowRig();
            var s = rig.Session;

            var settlement = s.Settlement;
            Assert.AreEqual(10, settlement.Overflow);
            Assert.AreEqual(1, settlement.Crafted.Count);
            Assert.AreEqual(ItemId.Potion, settlement.Crafted[0].Product);
            Assert.AreEqual(10, settlement.Crafted[0].Quantity);
            Assert.AreEqual(10, s.Shop.ItemOf(ItemId.Potion).InWarehouse, "제작된 완제품은 창고로 들어온다");
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.Potion).OnCounter);

            var blocked = s.Continue();
            Assert.AreEqual(DomainError.OverflowNotCleared, blocked.Error);
            Assert.AreEqual(GamePhase.Settlement, s.Phase);
            Assert.AreEqual(0, rig.ChangedCount);
            Assert.AreEqual(1, rig.Sim.Day, "EndDay는 호출되지 않았다");

            Assert.IsTrue(s.Discard(ItemId.IronSword, 9).Ok);
            Assert.AreEqual(1, s.Settlement.Overflow);
            Assert.AreEqual(DomainError.OverflowNotCleared, s.Continue().Error);
            Assert.IsTrue(s.Discard(ItemId.IronSword, 1).Ok);
            Assert.AreEqual(0, s.Settlement.Overflow);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);
        }

        [Test]
        public void Settlement_overflow_can_only_be_cleared_by_discarding_or_moving_goods_to_the_counter()
        {
            var rig = SettlementOverflowRig();
            var s = rig.Session;
            Assert.AreEqual(10, s.Settlement.Overflow);
            Assert.AreEqual(DomainError.OverflowNotCleared, s.Continue().Error);
            Assert.AreEqual(0, rig.ChangedCount, "거절된 Continue는 Changed를 내지 않는다");

            // 매대가 0칸이라 진열로는 줄지 않는다 — 폐기만 길이다. 수리는 손상이 없어 거절된다.
            Assert.AreEqual(DomainError.NothingToRepair, s.RepairWarehouse().Error);
            Assert.AreEqual(10, s.Settlement.Overflow);
        }
    }
}
