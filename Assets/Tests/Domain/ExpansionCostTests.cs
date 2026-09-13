using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class ExpansionCostTests
    {
        static ExpansionCostTable DefaultTable()
            => new ExpansionCostTable(
                storage: new ExpansionCurve(stepAmount: 10, baseUnitCost: 200, growthPerHundredCapacity: 500),
                stall: new ExpansionCurve(stepAmount: 5, baseUnitCost: 600, growthPerHundredCapacity: 2000),
                workshop: new ExpansionCurve(stepAmount: 1, baseUnitCost: 1500, growthPerHundredCapacity: 2500));

        [Test]
        public void CostOf_IsMonotonicallyIncreasing_AsCapacityGrows()
        {
            var curve = new ExpansionCurve(stepAmount: 1, baseUnitCost: 100, growthPerHundredCapacity: 50);

            int previous = -1;
            foreach (var capacity in new[] { 0, 50, 100, 200, 500 })
            {
                int cost = curve.CostOf(capacity, 10);
                Assert.Greater(cost, previous, $"용량 {capacity}에서 비용이 단조 증가해야 한다.");
                previous = cost;
            }
        }

        [Test]
        public void CostOf_IsLinearInAmount()
        {
            var curve = new ExpansionCurve(stepAmount: 1, baseUnitCost: 200, growthPerHundredCapacity: 500);

            int n = 3;
            int costOfN = curve.CostOf(100, n);
            int costOf2N = curve.CostOf(100, 2 * n);

            Assert.AreEqual(2 * costOfN, costOf2N, "비용은 amount에 선형이어야 한다.");
        }

        // ★ 가정 4 — 같은 용량에서 매대의 단가가 창고보다 비싸다.
        [Test]
        public void UnitCostAt_Stall_IsMoreExpensiveThanStorage_AtCapacityZero()
        {
            var table = DefaultTable();

            int storageUnit = table.CurveOf(ExpansionZone.Storage).UnitCostAt(0);
            int stallUnit = table.CurveOf(ExpansionZone.Stall).UnitCostAt(0);

            Assert.Greater(stallUnit, storageUnit);
        }

        [Test]
        public void UnitCostAt_Stall_IsMoreExpensiveThanStorage_AtCapacityHundred()
        {
            var table = DefaultTable();

            int storageUnit = table.CurveOf(ExpansionZone.Storage).UnitCostAt(100);
            int stallUnit = table.CurveOf(ExpansionZone.Stall).UnitCostAt(100);

            Assert.Greater(stallUnit, storageUnit);
        }

        [Test]
        public void CostOf_ZeroOrNegativeAmount_Throws()
        {
            var curve = new ExpansionCurve(stepAmount: 1, baseUnitCost: 100, growthPerHundredCapacity: 0);

            Assert.Throws<ArgumentOutOfRangeException>(() => curve.CostOf(0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => curve.CostOf(0, -1));
        }

        [Test]
        public void UnitCostAt_NegativeCapacity_Throws()
        {
            var curve = new ExpansionCurve(stepAmount: 1, baseUnitCost: 100, growthPerHundredCapacity: 0);

            Assert.Throws<ArgumentOutOfRangeException>(() => curve.UnitCostAt(-1));
        }

        [Test]
        public void ShopState_Expand_RaisesCapacityAndSpendsGold_ForAllZones()
        {
            var shop = DomainTestFactory.Shop(gold: 10000, storageCapacity: 100, stallCapacity: 20, workshopCapacity: 10);

            shop.Expand(ExpansionZone.Storage, 10, 200);
            Assert.AreEqual(110, shop.CapacityOf(ExpansionZone.Storage));
            Assert.AreEqual(9800, shop.Gold);

            shop.Expand(ExpansionZone.Stall, 5, 600);
            Assert.AreEqual(25, shop.CapacityOf(ExpansionZone.Stall));
            Assert.AreEqual(9200, shop.Gold);

            shop.Expand(ExpansionZone.Workshop, 1, 1500);
            Assert.AreEqual(11, shop.CapacityOf(ExpansionZone.Workshop));
            Assert.AreEqual(7700, shop.Gold);
        }

        // 검증이 지불보다 먼저라는 기존 주석의 계약을 고정한다 — 소지금이 모자라면
        // 용량과 소지금 둘 다 그대로여야 한다.
        [Test]
        public void ShopState_Expand_InsufficientGold_ThrowsAndLeavesStateUntouched()
        {
            var shop = DomainTestFactory.Shop(gold: 100, storageCapacity: 100, stallCapacity: 20, workshopCapacity: 10);

            Assert.Throws<InvalidOperationException>(() => shop.Expand(ExpansionZone.Storage, 10, 200));

            Assert.AreEqual(100, shop.CapacityOf(ExpansionZone.Storage));
            Assert.AreEqual(100, shop.Gold);
        }
    }
}
