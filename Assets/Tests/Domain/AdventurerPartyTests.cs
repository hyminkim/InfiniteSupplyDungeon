using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class AdventurerPartyTests
    {
        #region 생성

        [Test]
        public void Constructor_NegativePopulation_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AdventurerParty(-1, 10, 0));
        }

        [Test]
        public void Constructor_NegativePower_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AdventurerParty(10, -1, 0));
        }

        [Test]
        public void Constructor_NegativeGold_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AdventurerParty(10, 10, -1));
        }

        [Test]
        public void Constructor_FromParameters_UsesInitialValues()
        {
            var p = DomainTestFactory.Params(adventurerInitialPopulation: 12, adventurerInitialPower: 34);
            var party = new AdventurerParty(p);

            Assert.AreEqual(12, party.Population);
            Assert.AreEqual(34, party.PowerPerCapita);
            Assert.AreEqual(500, party.Gold);
        }

        #endregion

        #region BasePower

        [Test]
        public void BasePower_IsPopulationTimesPowerPerCapita()
        {
            var party = new AdventurerParty(10, 5, 0);
            Assert.AreEqual(50, party.BasePower);
        }

        #endregion

        #region Kill

        [Test]
        public void Kill_NegativeCount_Throws()
        {
            var party = new AdventurerParty(10, 5, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => party.Kill(-1));
        }

        [Test]
        public void Kill_LessThanPopulation_ReturnsRequestedAndReducesPopulation()
        {
            var party = new AdventurerParty(10, 5, 0);

            int actual = party.Kill(4);

            Assert.AreEqual(4, actual);
            Assert.AreEqual(6, party.Population);
        }

        [Test]
        public void Kill_MoreThanPopulation_ClampsToZero()
        {
            var party = new AdventurerParty(10, 5, 0);

            int actual = party.Kill(100);

            Assert.AreEqual(10, actual);
            Assert.AreEqual(0, party.Population);
            Assert.IsTrue(party.IsWipedOut);
        }

        #endregion

        #region Replenish

        [Test]
        public void Replenish_BelowCap_AddsReplenishPerDay()
        {
            var p = DomainTestFactory.Params(adventurerPopulationCap: 30);
            var party = new AdventurerParty(10, 5, 0);

            int actual = party.Replenish(p);

            Assert.AreEqual(p.AdventurerReplenishPerDay, actual);
            Assert.AreEqual(10 + p.AdventurerReplenishPerDay, party.Population);
        }

        [Test]
        public void Replenish_AtCap_DoesNotExceedCap()
        {
            var p = DomainTestFactory.Params(adventurerPopulationCap: 30);
            var party = new AdventurerParty(30, 5, 0);

            int actual = party.Replenish(p);

            Assert.AreEqual(0, actual);
            Assert.AreEqual(30, party.Population);
        }

        [Test]
        public void Replenish_AfterWipeOut_RevivesParty()
        {
            var p = DomainTestFactory.Params(adventurerPopulationCap: 30);
            var party = new AdventurerParty(1, 5, 0);
            party.Kill(1);
            Assert.IsTrue(party.IsWipedOut);

            int actual = party.Replenish(p);

            Assert.Greater(actual, 0);
            Assert.IsFalse(party.IsWipedOut);
        }

        #endregion

        #region Earn · Spend

        [Test]
        public void Earn_NegativeGold_Throws()
        {
            var party = new AdventurerParty(10, 5, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => party.Earn(-1));
        }

        [Test]
        public void Spend_NegativeGold_Throws()
        {
            var party = new AdventurerParty(10, 5, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => party.Spend(-1));
        }

        [Test]
        public void Spend_LessThanGold_ClampsToRequestedAndReducesGold()
        {
            var party = new AdventurerParty(10, 5, 100);

            int actual = party.Spend(40);

            Assert.AreEqual(40, actual);
            Assert.AreEqual(60, party.Gold);
        }

        [Test]
        public void Spend_MoreThanGold_ClampsToWallet()
        {
            var party = new AdventurerParty(10, 5, 30);

            int actual = party.Spend(100);

            Assert.AreEqual(30, actual);
            Assert.AreEqual(0, party.Gold);
        }

        [Test]
        public void EarnThenSpend_GoldNeverGoesNegative()
        {
            var party = new AdventurerParty(10, 5, 0);

            party.Earn(50);
            int spent = party.Spend(200);

            Assert.AreEqual(50, spent);
            Assert.AreEqual(0, party.Gold);
        }

        #endregion
    }
}
