using InfiniteSupplyDungeon.Domain;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class EventConditionParserTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Blank_MeansNoConditions(string text)
        {
            Assert.AreEqual(0, EventConditionParser.Parse(text).Count);
        }

        [Test]
        public void DayEquals_OnlyThatDay()
        {
            var c = EventConditionParser.Parse("일차 = 1");
            Assert.AreEqual(1, c.Count);
            Assert.IsTrue(c[0].IsSatisfied(1, 0));
            Assert.IsFalse(c[0].IsSatisfied(2, 0));
        }

        [Test]
        public void DayAtLeast_AndAtMost()
        {
            var ge = EventConditionParser.Parse("일차 ≥ 5")[0];
            var le = EventConditionParser.Parse("일차 ≤ 5")[0];
            Assert.IsFalse(ge.IsSatisfied(4, 0));
            Assert.IsTrue(ge.IsSatisfied(5, 0));
            Assert.IsTrue(le.IsSatisfied(5, 0));
            Assert.IsFalse(le.IsSatisfied(6, 0));
        }

        [Test]
        public void DangerConditions_UseDanger()
        {
            var ge = EventConditionParser.Parse("D ≥ 100")[0];
            var le = EventConditionParser.Parse("D ≤ 100")[0];
            Assert.IsFalse(ge.IsSatisfied(99, 99));
            Assert.IsTrue(ge.IsSatisfied(1, 100));
            Assert.IsTrue(le.IsSatisfied(999, 100));
            Assert.IsFalse(le.IsSatisfied(1, 101));
        }

        [Test]
        public void CommaSeparated_AllMustHold()
        {
            var c = EventConditionParser.Parse("일차 ≥ 3, D ≤ 50");
            Assert.AreEqual(2, c.Count);
            Assert.IsTrue(c[0].IsSatisfied(3, 0) && c[1].IsSatisfied(3, 50));
            Assert.IsFalse(c[0].IsSatisfied(2, 0));
            Assert.IsFalse(c[1].IsSatisfied(3, 51));
        }

        [Test]
        public void Unknown_BecomesNeverSatisfiedTextCondition_WithoutThrowing()
        {
            System.Collections.Generic.IReadOnlyList<EventCondition> c = null;
            Assert.DoesNotThrow(() => c = EventConditionParser.Parse("길드 골드 > 많이"));
            Assert.AreEqual(1, c.Count);
            Assert.AreEqual(ConditionVariable.Text, c[0].Variable);
            Assert.IsFalse(c[0].IsSatisfied(1, 0));
            Assert.IsFalse(c[0].IsSatisfied(100, 100));
        }

        [TestCase("일차 ≥")]
        [TestCase("일차 ≥ x")]
        [TestCase("D")]
        [TestCase("일차 ≥ -1")]
        public void Malformed_DoesNotThrow_AndNeverHolds(string text)
        {
            var c = EventConditionParser.Parse(text);
            Assert.AreEqual(1, c.Count);
            Assert.IsFalse(c[0].IsSatisfied(1, 1));
        }
    }
}
