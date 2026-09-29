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
                warehouse: new ExpansionCurve(stepAmount: 10, baseUnitCost: 200, growthPerHundredCapacity: 500),
                counter: new ExpansionCurve(stepAmount: 5, baseUnitCost: 600, growthPerHundredCapacity: 2000),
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

        // ★ 가정 4 — 같은 용량에서 매대(Counter)의 단가가 창고(Warehouse)보다 비싸다.
        [Test]
        public void UnitCostAt_Counter_IsMoreExpensiveThanWarehouse_AtCapacityZero()
        {
            var table = DefaultTable();

            int warehouseUnit = table.CurveOf(ExpansionZone.Warehouse).UnitCostAt(0);
            int counterUnit = table.CurveOf(ExpansionZone.Counter).UnitCostAt(0);

            Assert.Greater(counterUnit, warehouseUnit);
        }

        [Test]
        public void UnitCostAt_Counter_IsMoreExpensiveThanWarehouse_AtCapacityHundred()
        {
            var table = DefaultTable();

            int warehouseUnit = table.CurveOf(ExpansionZone.Warehouse).UnitCostAt(100);
            int counterUnit = table.CurveOf(ExpansionZone.Counter).UnitCostAt(100);

            Assert.Greater(counterUnit, warehouseUnit);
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
        public void PlayerShop_Expand_RaisesCapacityAndSpendsGold_ForAllZones()
        {
            var shop = DomainTestFactory.Shop(gold: 10000, craftCapacity: 10, counterCapacity: 20, warehouseCapacity: 100);

            shop.Expand(ExpansionZone.Warehouse, 10, 200);
            Assert.AreEqual(110, shop.CapacityOf(ExpansionZone.Warehouse));
            Assert.AreEqual(9800, shop.Gold);

            shop.Expand(ExpansionZone.Counter, 5, 600);
            Assert.AreEqual(25, shop.CapacityOf(ExpansionZone.Counter));
            Assert.AreEqual(9200, shop.Gold);

            shop.Expand(ExpansionZone.Workshop, 1, 1500);
            Assert.AreEqual(11, shop.CapacityOf(ExpansionZone.Workshop));
            Assert.AreEqual(7700, shop.Gold);
        }

        // 검증이 지불보다 먼저라는 기존 주석의 계약을 고정한다 — 소지금이 모자라면
        // 용량과 소지금 둘 다 그대로여야 한다.
        [Test]
        public void PlayerShop_Expand_InsufficientGold_ThrowsAndLeavesStateUntouched()
        {
            var shop = DomainTestFactory.Shop(gold: 100, craftCapacity: 10, counterCapacity: 20, warehouseCapacity: 100);

            Assert.Throws<InvalidOperationException>(() => shop.Expand(ExpansionZone.Warehouse, 10, 200));

            Assert.AreEqual(100, shop.CapacityOf(ExpansionZone.Warehouse));
            Assert.AreEqual(100, shop.Gold);
        }
    }
}
