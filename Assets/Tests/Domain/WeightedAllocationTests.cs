using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.3/§5.6 공통 가중 충족률 배분 (f = min(1, λ·w), Σ C·f = 예산).
    [TestFixture]
    public class WeightedAllocationTests
    {
        [Test]
        public void EnoughBudget_FillsEverything()
        {
            var f = WeightedAllocation.Fractions(new double[] { 100, 200 }, new double[] { 1, 3 }, 300);

            CollectionAssert.AreEqual(new[] { 1.0, 1.0 }, f);
        }

        [Test]
        public void Shortfall_SplitsByWeight_AndSpendsExactlyTheBudget()
        {
            // 100λ + 100·3λ = 100 → λ = 0.25 → f = 0.25, 0.75
            var f = WeightedAllocation.Fractions(new double[] { 100, 100 }, new double[] { 1, 3 }, 100);

            Assert.AreEqual(0.25, f[0], 1e-9);
            Assert.AreEqual(0.75, f[1], 1e-9);
            Assert.AreEqual(100.0, 100 * f[0] + 100 * f[1], 1e-6);
        }

        [Test]
        public void HeavyWeightSaturatesAtOne_ThenTheRestGetTheRemainder()
        {
            // w = 1, 10, 예산 150: 2번이 먼저 1로 포화 → 100 + 100λ = 150 → λ = 0.5
            var f = WeightedAllocation.Fractions(new double[] { 100, 100 }, new double[] { 1, 10 }, 150);

            Assert.AreEqual(0.5, f[0], 1e-9);
            Assert.AreEqual(1.0, f[1], 1e-12);
        }

        [Test]
        public void ZeroBudget_GivesZeroToEverythingThatCosts()
        {
            var f = WeightedAllocation.Fractions(new double[] { 100, 0 }, new double[] { 1, 1 }, 0);

            Assert.AreEqual(0.0, f[0]);
            Assert.AreEqual(1.0, f[1], "비용이 없는 칸은 지출이 없으므로 1");
        }

        [Test]
        public void Deterministic_SameInputSameOutput()
        {
            var cost = new double[] { 123.4, 987.6, 55.5 };
            var w = new double[] { 0.7, 2.2, 1.0 };

            var a = WeightedAllocation.Fractions(cost, w, 500);
            var b = WeightedAllocation.Fractions(cost, w, 500);

            CollectionAssert.AreEqual(a, b);
        }

        [Test]
        public void Quantities_AreFlooredPerItem()
        {
            // f = 0.25 / 0.75 → ⌊2.5⌋ = 2, ⌊7.5⌋ = 7, 지출 90 ≤ 100
            var qty = WeightedAllocation.AllocateQuantities(new[] { 10, 10 }, new long[] { 10, 10 }, new double[] { 1, 3 }, 100);

            CollectionAssert.AreEqual(new[] { 2, 7 }, qty);
        }

        [Test]
        public void Quantities_ExactlyAffordableHalf_IsNotLostToFloatingPointError()
        {
            var qty = WeightedAllocation.AllocateQuantities(new[] { 10 }, new long[] { 10 }, new double[] { 1 }, 50);

            Assert.AreEqual(5, qty[0]);
        }

        [Test]
        public void Quantities_NeverExceedWantedOrBudget_Fuzz()
        {
            var rng = new Random(12345);
            for (int trial = 0; trial < 500; trial++)
            {
                int n = rng.Next(1, 6);
                var wanted = new int[n];
                var price = new long[n];
                var w = new double[n];
                long fullCost = 0;
                for (int i = 0; i < n; i++)
                {
                    wanted[i] = rng.Next(0, 50);
                    price[i] = rng.Next(1, 500);
                    w[i] = rng.Next(1, 10) * 0.1;
                    fullCost += wanted[i] * price[i];
                }
                long budget = rng.Next(0, (int)Math.Min(int.MaxValue, fullCost + 100));

                var qty = WeightedAllocation.AllocateQuantities(wanted, price, w, budget);

                long spend = 0;
                for (int i = 0; i < n; i++)
                {
                    Assert.GreaterOrEqual(qty[i], 0);
                    Assert.LessOrEqual(qty[i], wanted[i]);
                    spend += qty[i] * price[i];
                }
                Assert.LessOrEqual(spend, budget, $"trial {trial}");
                if (fullCost <= budget) CollectionAssert.AreEqual(wanted, qty, "예산이 넉넉하면 전부 산다");
            }
        }

        [Test]
        public void HigherWeight_GetsAHigherFill_UnderTheSameCost()
        {
            var f = WeightedAllocation.Fractions(new double[] { 1000, 1000, 1000 }, new double[] { 1, 2, 4 }, 1500);

            Assert.Less(f[0], f[1]);
            Assert.Less(f[1], f[2]);
        }
    }
}
