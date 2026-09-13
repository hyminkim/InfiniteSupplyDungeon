using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class DungeonStateTests
    {
        #region 생성

        [Test]
        public void Constructor_NegativeRiskLevel_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DungeonState(-1, 0));
        }

        [Test]
        public void Constructor_NegativeResources_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DungeonState(0, -1));
        }

        [Test]
        public void Constructor_FromParameters_UsesInitialValues()
        {
            var p = DomainTestFactory.Params(dungeonInitialRisk: 123, dungeonInitialResources: 456);
            var dungeon = new DungeonState(p);

            Assert.AreEqual(123, dungeon.RiskLevel);
            Assert.AreEqual(456, dungeon.Resources);
        }

        #endregion

        #region 위험도 상승

        [Test]
        public void GrowRisk_EveryDay_StrictlyIncreases()
        {
            var p = DomainTestFactory.Params();
            var dungeon = new DungeonState(p);

            int previous = dungeon.RiskLevel;
            for (int i = 0; i < 30; i++)
            {
                dungeon.GrowRisk(p);
                Assert.Greater(dungeon.RiskLevel, previous, $"{i}일째 위험도가 증가하지 않았다.");
                previous = dungeon.RiskLevel;
            }
        }

        [Test]
        public void GrowRisk_1000Days_NeverOverflowsOrGoesNegativeAndStaysWithinCap()
        {
            var p = DomainTestFactory.Params();
            var dungeon = new DungeonState(p);

            for (int i = 0; i < 1000; i++)
            {
                dungeon.GrowRisk(p);
                Assert.GreaterOrEqual(dungeon.RiskLevel, 0, $"{i}일째 위험도가 음수다(오버플로 의심).");
                Assert.LessOrEqual(dungeon.RiskLevel, p.DungeonRiskCap, $"{i}일째 위험도가 상한을 넘었다.");
            }
        }

        [Test]
        public void GrowRisk_AtCap_DoesNotExceedCap()
        {
            var p = DomainTestFactory.Params();
            var dungeon = new DungeonState(p.DungeonRiskCap, 0);

            dungeon.GrowRisk(p);

            Assert.AreEqual(p.DungeonRiskCap, dungeon.RiskLevel);
        }

        #endregion

        #region 채취

        [Test]
        public void Extract_NegativeAmount_Throws()
        {
            var dungeon = new DungeonState(0, 100);
            Assert.Throws<ArgumentOutOfRangeException>(() => dungeon.Extract(-1));
        }

        [Test]
        public void Extract_LessThanResources_ReturnsRequestedAndReducesResources()
        {
            var dungeon = new DungeonState(0, 100);

            int taken = dungeon.Extract(30);

            Assert.AreEqual(30, taken);
            Assert.AreEqual(70, dungeon.Resources);
        }

        [Test]
        public void Extract_MoreThanResources_ClampsToRemaining()
        {
            var dungeon = new DungeonState(0, 20);

            int taken = dungeon.Extract(100);

            Assert.AreEqual(20, taken);
            Assert.AreEqual(0, dungeon.Resources);
        }

        [Test]
        public void Extract_WhenEmpty_ReturnsZero()
        {
            var dungeon = new DungeonState(0, 0);

            int taken = dungeon.Extract(10);

            Assert.AreEqual(0, taken);
            Assert.AreEqual(0, dungeon.Resources);
        }

        #endregion

        #region 회복

        [Test]
        public void Regenerate_CapsAtInitialResources()
        {
            var p = DomainTestFactory.Params(dungeonInitialResources: 100);
            var dungeon = new DungeonState(0, 90);

            dungeon.Regenerate(p); // +200이지만 상한 100

            Assert.AreEqual(100, dungeon.Resources);
        }

        [Test]
        public void Regenerate_BelowCap_AddsRegenAmount()
        {
            var p = DomainTestFactory.Params(dungeonInitialResources: 5000);
            var dungeon = new DungeonState(0, 100);

            dungeon.Regenerate(p);

            Assert.AreEqual(100 + p.DungeonResourceRegenPerDay, dungeon.Resources);
        }

        [Test]
        public void AdvanceNight_GrowsRiskAndRegeneratesResources()
        {
            var p = DomainTestFactory.Params();
            var dungeon = new DungeonState(p);
            dungeon.Extract(1000);
            int riskBefore = dungeon.RiskLevel;
            int resourcesBefore = dungeon.Resources;

            dungeon.AdvanceNight(p);

            Assert.Greater(dungeon.RiskLevel, riskBefore);
            Assert.Greater(dungeon.Resources, resourcesBefore);
        }

        #endregion
    }
}
