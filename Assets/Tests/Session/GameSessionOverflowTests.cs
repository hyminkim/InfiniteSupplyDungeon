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
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 150); // 창고 100칸 → 과적 50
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

        [Test]
        public void Overflow_can_also_be_cleared_by_expanding_the_warehouse_at_the_emergency_price()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            long normal = s.Upgrades.ZoneOf(ExpansionZone.Warehouse).NextCost;

            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 105); // 과적 5
            var zone = s.Upgrades.ZoneOf(ExpansionZone.Warehouse);
            Assert.Greater(zone.NextCost, normal, "과적 중의 창고 확장은 긴급 배율이 붙는다");
            Assert.IsTrue(zone.CanAfford);

            long gold = s.Shop.Gold;
            Assert.IsTrue(s.Expand(ExpansionZone.Warehouse).Ok);
            Assert.AreEqual(gold - zone.NextCost, s.Shop.Gold);
            Assert.AreEqual(zone.Capacity + zone.Step, s.Shop.Warehouse.BaseCapacity);
            Assert.AreEqual(0, s.Shop.Warehouse.Overflow);
            Assert.IsTrue(s.OpenBusiness().Ok);
        }

        // 창고를 꽉 채운 채 매대 없이(0칸) 포션을 만들면 결산에서 과적이 생긴다: 약초 5개를 작업장에 넣어 두고 영업을 열면
        // 제작된 포션 5개가 창고로 들어와 창고(100칸)를 넘친다.
        static Rig SettlementOverflowRig()
        {
            var rig = SessionTestFactory.NewRig(p: new SimulationParameters { InitialCounterCapacity = 0 });
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 95);
            Assert.IsTrue(rig.Session.SetBuy(ItemId.Herb, 5).Ok);
            Assert.IsTrue(rig.Session.ConfirmBuy().Ok);
            Assert.IsTrue(rig.Session.SetCraftMax(ItemId.Herb).Ok);
            Assert.IsTrue(rig.Session.ConfirmCraft().Ok); // 약초 5개가 작업장으로 — 창고는 95/100
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 5); // 창고 100/100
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
            Assert.AreEqual(5, settlement.Overflow);
            Assert.AreEqual(1, settlement.Crafted.Count);
            Assert.AreEqual(ItemId.Potion, settlement.Crafted[0].Product);
            Assert.AreEqual(5, settlement.Crafted[0].Quantity);
            Assert.AreEqual(5, s.Shop.ItemOf(ItemId.Potion).InWarehouse, "제작된 완제품은 창고로 들어온다");
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.Potion).OnCounter);

            var blocked = s.Continue();
            Assert.AreEqual(DomainError.OverflowNotCleared, blocked.Error);
            Assert.AreEqual(GamePhase.Settlement, s.Phase);
            Assert.AreEqual(0, rig.ChangedCount);
            Assert.AreEqual(1, rig.Sim.Day, "EndDay는 호출되지 않았다");

            Assert.IsTrue(s.Discard(ItemId.IronSword, 4).Ok);
            Assert.AreEqual(1, s.Settlement.Overflow);
            Assert.AreEqual(DomainError.OverflowNotCleared, s.Continue().Error);
            Assert.IsTrue(s.Discard(ItemId.IronSword, 1).Ok);
            Assert.AreEqual(0, s.Settlement.Overflow);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);
        }

        [Test]
        public void Settlement_overflow_cannot_be_cleared_by_expanding_it_must_be_discarded()
        {
            var rig = SettlementOverflowRig();
            var s = rig.Session;
            Assert.AreEqual(5, s.Settlement.Overflow);

            string before = SessionTestFactory.Fingerprint(rig);
            Assert.AreEqual(DomainError.WrongStage, s.Expand(ExpansionZone.Warehouse).Error);
            Assert.AreEqual(0, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));
            Assert.AreEqual(5, s.Settlement.Overflow);
            Assert.AreEqual(DomainError.OverflowNotCleared, s.Continue().Error);
        }
    }
}
