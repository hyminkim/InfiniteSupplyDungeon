using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class ResearchStateTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        [Test]
        public void Level_StartsAtZeroForEveryProduct()
        {
            var research = new ResearchState();

            foreach (var product in ItemIds.Products)
                Assert.AreEqual(0, research.Level(product), product.ToString());
        }

        [Test]
        public void CostOfNext_GrowsWithTheSquareOfTheNextLevel()
        {
            var research = new ResearchState();

            Assert.AreEqual(1000, research.CostOfNext(ItemId.IronSword, P));
            research.Advance(ItemId.IronSword);
            Assert.AreEqual(4000, research.CostOfNext(ItemId.IronSword, P));
            research.Advance(ItemId.IronSword);
            Assert.AreEqual(9000, research.CostOfNext(ItemId.IronSword, P));
        }

        [Test]
        public void Advance_RaisesOnlyThatProduct()
        {
            var research = new ResearchState();

            research.Advance(ItemId.Potion);

            Assert.AreEqual(1, research.Level(ItemId.Potion));
            Assert.AreEqual(0, research.Level(ItemId.IronSword));
        }

        [Test]
        public void MaterialIsNotResearchable()
        {
            var research = new ResearchState();

            Assert.Throws<ArgumentException>(() => research.Level(ItemId.IronOre));
            Assert.Throws<ArgumentException>(() => research.Advance(ItemId.IronOre));
            Assert.AreEqual(DomainError.NotAProduct, research.CanResearch(ItemId.IronOre, 99999, P));
        }

        [Test]
        public void CanResearch_ChecksGoldAgainstNextCost()
        {
            var research = new ResearchState();

            Assert.AreEqual(DomainError.NotEnoughGold, research.CanResearch(ItemId.IronSword, 999, P));
            Assert.AreEqual(DomainError.None, research.CanResearch(ItemId.IronSword, 1000, P));
        }

        [Test]
        public void Level_ChangesCpMultiplierAndValue()
        {
            var research = new ResearchState();
            research.Advance(ItemId.IronSword);

            Assert.AreEqual(1.2, research.CpMultiplierOf(ItemId.IronSword, P), 1e-9);
            Assert.AreEqual(75.0, research.ValueOf(ItemId.IronSword, P), 1e-9, "60 · (1 + 0.25)");
            Assert.AreEqual(1.0, research.CpMultiplierOf(ItemId.LeatherArmor, P), 1e-9);
            Assert.AreEqual(90.0, research.ValueOf(ItemId.LeatherArmor, P), 1e-9);
        }
    }
}
