using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §6 안전 가드가 장기 플레이에서도 깨지지 않는지: 재고·골드 ≥ 0, 단가 ≥ 1, N ≥ 1, D ≥ 1, 통화 원장.
    [TestFixture]
    public class EconomyInvariantTests
    {
        const int Days = 300;

        static void AssertInvariants(EconomySimulation sim, string who)
        {
            string at = $"{who} Day {sim.Day} {sim.Stage}";

            Assert.GreaterOrEqual(sim.Shop.Gold, 0, at + " Shop.Gold");
            Assert.GreaterOrEqual(sim.Guild.Gold, 0, at + " Guild.Gold");
            Assert.GreaterOrEqual(sim.Adventurers.Cash, 0, at + " MarketCash");
            Assert.GreaterOrEqual(sim.Adventurers.EquippedWeapons, 0, at);
            Assert.GreaterOrEqual(sim.Adventurers.EquippedArmors, 0, at);
            Assert.GreaterOrEqual(sim.Adventurers.HeldPotion, 0, at);
            Assert.GreaterOrEqual(sim.Adventurers.Count, 1, at + " N");
            Assert.GreaterOrEqual(sim.Dungeon.Danger, 1.0, at + " D");
            Assert.LessOrEqual(sim.Adventurers.EquippedWeapons, sim.Adventurers.Count, at + " 철검은 N을 넘지 않는다");
            Assert.LessOrEqual(sim.Adventurers.EquippedArmors, sim.Adventurers.Count, at + " 갑옷은 N을 넘지 않는다");
            Assert.LessOrEqual(sim.Adventurers.HeldPotion, sim.Adventurers.Count, at + " 포션은 N을 넘지 않는다");

            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.GreaterOrEqual(sim.Shop.WarehouseOf(id), 0, at + " warehouse " + id);
                Assert.GreaterOrEqual(sim.Shop.CounterOf(id), 0, at + " counter " + id);
                Assert.GreaterOrEqual(sim.Shop.WorkshopOf(id), 0, at + " workshop " + id);
                Assert.GreaterOrEqual(sim.Guild.RawStock[i], 0, at + " guild raw " + id);
                Assert.GreaterOrEqual(sim.Guild.ProductStock[i], 0, at + " guild product " + id);
                Assert.GreaterOrEqual(sim.Guild.Backlog[i], 0, at + " backlog " + id);
                Assert.GreaterOrEqual(sim.CurrentQuote[id].Price, 1, at + " price " + id);
                Assert.GreaterOrEqual(sim.CurrentQuote[id].MarketStock, 0, at + " market stock " + id);
            }
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold, at + " ledger");
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void IdlePlayer_Holds_Over300Days(int seed)
        {
            var sim = DomainTestFactory.Sim(seed);
            AssertInvariants(sim, "idle");
            for (int day = 0; day < Days; day++)
            {
                SimBots.IdleDay(sim, () => AssertInvariants(sim, "idle"));
            }
            Assert.AreEqual(Days + 1, sim.Day);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void BuyEverythingCraftEverythingPlayer_Holds_Over300Days(int seed)
        {
            var sim = DomainTestFactory.Sim(seed);
            AssertInvariants(sim, "bot");
            for (int day = 0; day < Days; day++)
            {
                SimBots.BuyCraftDisplayDay(sim, () => AssertInvariants(sim, "bot"));
            }
            Assert.AreEqual(Days + 1, sim.Day);
        }
    }
}
