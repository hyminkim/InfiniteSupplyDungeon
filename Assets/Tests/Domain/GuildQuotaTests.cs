using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class GuildQuotaTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        [Test]
        public void Split_CompetitorGetsFlooredHalf_PlayerGetsTheRest()
        {
            var supply = DomainTestFactory.Tally((ItemId.IronOre, 11), (ItemId.Leather, 10), (ItemId.Herb, 1), (ItemId.Foodstuff, 0));

            GuildQuota.Split(supply, P, out var competitor, out var player);

            Assert.AreEqual(5, competitor[ItemId.IronOre]);
            Assert.AreEqual(6, player[ItemId.IronOre], "홀수면 남는 한 개는 플레이어 몫");
            Assert.AreEqual(5, competitor[ItemId.Leather]);
            Assert.AreEqual(5, player[ItemId.Leather]);
            Assert.AreEqual(0, competitor[ItemId.Herb]);
            Assert.AreEqual(1, player[ItemId.Herb]);
            Assert.AreEqual(0, competitor[ItemId.Foodstuff]);
            Assert.AreEqual(0, player[ItemId.Foodstuff]);
        }

        [Test]
        public void Split_PreservesEveryMaterialTotal()
        {
            var supply = DomainTestFactory.Tally((ItemId.IronOre, 37), (ItemId.Leather, 8), (ItemId.Herb, 101), (ItemId.Foodstuff, 3));

            GuildQuota.Split(supply, P, out var competitor, out var player);

            foreach (var m in ItemIds.Materials)
                Assert.AreEqual(supply[m], competitor[m] + player[m], m.ToString());
        }

        [Test]
        public void Split_QuotaZero_GivesEverythingToPlayer_QuotaOne_GivesEverythingToCompetitor()
        {
            var supply = DomainTestFactory.Tally((ItemId.IronOre, 9));

            GuildQuota.Split(supply, new SimulationParameters { CompetitorQuota = 0.0 }, out var c0, out var p0);
            GuildQuota.Split(supply, new SimulationParameters { CompetitorQuota = 1.0 }, out var c1, out var p1);

            Assert.AreEqual(0, c0[ItemId.IronOre]);
            Assert.AreEqual(9, p0[ItemId.IronOre]);
            Assert.AreEqual(9, c1[ItemId.IronOre]);
            Assert.AreEqual(0, p1[ItemId.IronOre]);
        }

        [Test]
        public void Split_EmptySupply_GivesEmptyBothWays()
        {
            GuildQuota.Split(ItemTally.Empty, P, out var competitor, out var player);

            Assert.IsTrue(competitor.IsEmpty);
            Assert.IsTrue(player.IsEmpty);
        }
    }
}
