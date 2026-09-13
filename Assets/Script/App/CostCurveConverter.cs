using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// CostCurve(Data, SO)를 Domain이 받는 순수 struct 테이블로 바꾼다.
    ///
    /// App 계층 — Data와 Domain을 둘 다 참조할 수 있는 유일한 지점(스크립트 구조 §④ 규칙).
    /// </summary>
    public static class CostCurveConverter
    {
        /// <summary>curve가 null이면 null을 돌려준다 — BalanceTable과 달리 확장 기능은
        /// 없어도 게임이 돌아간다(호출하는 쪽이 경고만 내고 넘어간다).</summary>
        public static ExpansionCostTable ToExpansionCostTable(this CostCurve curve)
        {
            if (curve == null) return null;

            var storage = new ExpansionCurve(curve.StorageStepAmount, curve.StorageBaseUnitCost, curve.StorageGrowthPerHundredCapacity);
            var stall = new ExpansionCurve(curve.StallStepAmount, curve.StallBaseUnitCost, curve.StallGrowthPerHundredCapacity);
            var workshop = new ExpansionCurve(curve.WorkshopStepAmount, curve.WorkshopBaseUnitCost, curve.WorkshopGrowthPerHundredCapacity);

            return new ExpansionCostTable(storage, stall, workshop);
        }
    }
}
