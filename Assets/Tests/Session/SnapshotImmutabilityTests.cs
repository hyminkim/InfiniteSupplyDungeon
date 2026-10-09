using System;
using System.Collections.Generic;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    [TestFixture]
    public class SnapshotImmutabilityTests
    {
        [Test]
        public void Snapshots_taken_earlier_do_not_change_when_the_world_changes_afterwards()
        {
            var rig = SessionTestFactory.NewRig();
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 10);
            var s = rig.Session;

            s.SetBuy(ItemId.Herb, 3);
            s.SetDisplay(ItemId.Potion, 2);
            var shop = s.Shop;
            var quote = s.Quote;
            var buy = s.BuyDraft;
            var display = s.DisplayDraft;
            var upgrades = s.Upgrades;
            var debug = s.Debug;

            long gold = shop.Gold;
            int potions = shop.ItemOf(ItemId.Potion).InWarehouse;
            int herbQuota = quote.RowOf(ItemId.Herb).AvailableToBuy;
            long herbCost = buy.LineOf(ItemId.Herb).Cost;
            int potionTarget = display.LineOf(ItemId.Potion).Target;
            long workshopCost = upgrades.ZoneOf(ExpansionZone.Workshop).NextCost;
            int workshopCapacity = upgrades.ZoneOf(ExpansionZone.Workshop).Capacity;
            long adventurerCash = debug.AdventurerCash;

            // 세션 명령과 도메인 직접 조작 양쪽으로 세계를 흔든다.
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.IsTrue(s.Expand(ExpansionZone.Workshop).Ok);
            Assert.IsTrue(s.ConfirmDisplay().Ok);
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 7);
            rig.Sim.Shop.Spend(100);

            Assert.AreNotEqual(gold, s.Shop.Gold, "세계는 실제로 바뀌었다");
            Assert.AreEqual(gold, shop.Gold);
            Assert.AreEqual(potions, shop.ItemOf(ItemId.Potion).InWarehouse);
            Assert.AreEqual(herbQuota, quote.RowOf(ItemId.Herb).AvailableToBuy);
            Assert.AreEqual(3, buy.LineOf(ItemId.Herb).Quantity);
            Assert.AreEqual(herbCost, buy.LineOf(ItemId.Herb).Cost);
            Assert.AreEqual(potionTarget, display.LineOf(ItemId.Potion).Target);
            Assert.AreEqual(workshopCost, upgrades.ZoneOf(ExpansionZone.Workshop).NextCost);
            Assert.AreEqual(workshopCapacity, upgrades.ZoneOf(ExpansionZone.Workshop).Capacity);
            Assert.AreEqual(adventurerCash, debug.AdventurerCash);
        }

        [Test]
        public void Reports_taken_earlier_do_not_change_across_phases()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            s.OpenBusiness();
            s.Continue();
            var settlement = s.Settlement;
            long gold = settlement.GoldNow;

            s.Continue(); // → Night
            var night = s.Night;
            int rounds = night.Rounds.Count;
            s.Continue(); // → ShopOps (아침 보고 공개)
            var morning = s.Morning;
            int rumours = morning.Rumours.Count;

            SessionTestFactory.FinishDayAndOpenShop(s);
            Assert.AreEqual(gold, settlement.GoldNow);
            Assert.AreEqual(rounds, night.Rounds.Count);
            Assert.AreEqual(rumours, morning.Rumours.Count);
            Assert.AreEqual(2, morning.Day);
        }

        [Test]
        public void Snapshot_lists_are_read_only()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            AssertReadOnly(s.CraftDraft.Lines, default(CraftLine));
            AssertReadOnly(s.QuoteHistory.Days, (QuoteBoard)null);
            AssertReadOnly(s.RumourBoard.Days, (RumourDay)null);
            s.OpenBusiness();
            s.Continue();

            AssertReadOnly(s.Shop.Items, default(ShopItemRow));
            AssertReadOnly(s.Quote.Rows, default(QuoteRow));
            AssertReadOnly(s.Upgrades.Zones, default(ZoneUpgrade));
            AssertReadOnly(s.Upgrades.Research, default(ResearchRow));
            AssertReadOnly(s.Business.PlayerSold, default(SoldRow));
            AssertReadOnly(s.Settlement.Crafted, default(CraftedRow));
            AssertReadOnly(s.Settlement.Sales, default(SoldRow));
            AssertReadOnly(s.Settlement.Purchases, default(CostRow));
            s.Continue();
            AssertReadOnly(s.Night.Rounds, default(CombatRoundView));
            s.Continue();
            AssertReadOnly(s.RumourBoard.Days, (RumourDay)null);
            AssertReadOnly(s.RumourBoard.Days[0].Rumours, (RumourView)null);
            AssertReadOnly(s.QuoteHistory.Days, (QuoteBoard)null);
            AssertReadOnly(s.Morning.Rumours, (RumourView)null);
            AssertReadOnly(s.Morning.PreviousRumours, (RumourView)null);
            AssertReadOnly(s.Morning.Raid.Losses, default(ItemAmount));
        }

        static void AssertReadOnly<T>(IReadOnlyList<T> list, T sample)
        {
            Assert.IsNotNull(list);
            Assert.IsFalse(list is T[], "배열을 그대로 내주면 밖에서 고칠 수 있다");
            if (list is IList<T> writable)
            {
                Assert.IsTrue(writable.IsReadOnly);
                Assert.Throws<NotSupportedException>(() => writable.Add(sample));
            }
        }

        [Test]
        public void Each_read_returns_a_fresh_snapshot_reflecting_the_current_state()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            var first = s.Shop;
            Assert.IsTrue(s.Expand(ExpansionZone.Counter).Ok);
            var second = s.Shop;
            Assert.AreNotSame(first, second);
            Assert.Less(first.Counter.Capacity, second.Counter.Capacity);
        }
    }
}
