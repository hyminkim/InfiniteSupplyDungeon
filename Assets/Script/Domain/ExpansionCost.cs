using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>확장 가능한 3대 수용량 — PlayerShop의 WarehouseBaseCapacity/CounterCapacity/CraftCapacity와 1:1 대응.</summary>
    public enum ExpansionZone
    {
        Warehouse,
        Counter,
        Workshop,
    }

    /// <summary>
    /// 한 구역의 확장 비용 곡선. StepAmount만큼 사는 버튼 한 번 클릭에 CostOf가 얼마인지를 정한다.
    ///
    /// ⚠️ TODO(기획) — UnitCostAt의 식(BaseUnitCost + 용량비례 증가)은 자리표다. 확정된 것은
    /// "용량이 클수록 단가가 오른다(단조성)" 뿐이고, 정확한 곡선 형태(선형/체증/구간)는 미정이다.
    /// 나중에 식이 바뀌어도 스왑 지점은 이 메서드 하나로 고정해 둔다 — CostOf 등 나머지는
    /// UnitCostAt을 통해서만 값을 얻으므로 식을 바꿔도 호출부는 손댈 일이 없다.
    /// </summary>
    public readonly struct ExpansionCurve
    {
        /// <summary>버튼 한 번이 사는 단위량 (확장 UI의 클릭 단위).</summary>
        public int StepAmount { get; }
        /// <summary>용량 0일 때의 칸당 가격.</summary>
        public int BaseUnitCost { get; }
        /// <summary>기존 용량 100당 칸당 가격에 더해지는 증가분.</summary>
        public int GrowthPerHundredCapacity { get; }

        public ExpansionCurve(int stepAmount, int baseUnitCost, int growthPerHundredCapacity)
        {
            if (stepAmount <= 0) throw new ArgumentOutOfRangeException(nameof(stepAmount), stepAmount, "StepAmount는 1 이상이어야 한다.");
            if (baseUnitCost < 0) throw new ArgumentOutOfRangeException(nameof(baseUnitCost), baseUnitCost, "음수는 넣을 수 없다.");
            if (growthPerHundredCapacity < 0) throw new ArgumentOutOfRangeException(nameof(growthPerHundredCapacity), growthPerHundredCapacity, "음수는 넣을 수 없다.");

            StepAmount = stepAmount;
            BaseUnitCost = baseUnitCost;
            GrowthPerHundredCapacity = growthPerHundredCapacity;
        }

        /// <summary>지금 용량 기준 칸당 가격. ★ 식 자체를 바꿀 땐 이 메서드만 고치면 된다.</summary>
        public int UnitCostAt(int currentCapacity)
        {
            if (currentCapacity < 0) throw new ArgumentOutOfRangeException(nameof(currentCapacity), currentCapacity, "음수는 넣을 수 없다.");
            return BaseUnitCost + currentCapacity * GrowthPerHundredCapacity / 100;
        }

        /// <summary>지금 용량에서 amount칸을 확장하는 총 비용.</summary>
        public int CostOf(int currentCapacity, int amount)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "amount는 1 이상이어야 한다.");
            return amount * UnitCostAt(currentCapacity);
        }
    }

    /// <summary>세 구역의 ExpansionCurve를 묶어 존별 분기를 한 곳에 모은다.</summary>
    public sealed class ExpansionCostTable
    {
        readonly ExpansionCurve warehouse;
        readonly ExpansionCurve counter;
        readonly ExpansionCurve workshop;

        public ExpansionCostTable(ExpansionCurve warehouse, ExpansionCurve counter, ExpansionCurve workshop)
        {
            this.warehouse = warehouse;
            this.counter = counter;
            this.workshop = workshop;
        }

        public ExpansionCurve CurveOf(ExpansionZone zone)
        {
            switch (zone)
            {
                case ExpansionZone.Warehouse: return warehouse;
                case ExpansionZone.Counter: return counter;
                case ExpansionZone.Workshop: return workshop;
                default: throw new ArgumentOutOfRangeException(nameof(zone), zone, null);
            }
        }

        public int StepOf(ExpansionZone zone) => CurveOf(zone).StepAmount;

        public int CostOf(ExpansionZone zone, int currentCapacity, int amount) => CurveOf(zone).CostOf(currentCapacity, amount);

        /// <summary>버튼 한 번 클릭(StepOf만큼)의 비용.</summary>
        public int NextCostOf(ExpansionZone zone, int currentCapacity) => CostOf(zone, currentCapacity, StepOf(zone));
    }
}
