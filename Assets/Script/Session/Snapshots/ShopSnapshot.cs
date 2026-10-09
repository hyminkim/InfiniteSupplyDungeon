using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>창고 게이지(§6.3.1). 손상되면 유효 용량이 줄어 <see cref="Overflow"/>가 생길 수 있다.</summary>
    public sealed class WarehouseView
    {
        /// <summary>창고에 든 총 수량(재료 + 완제품).</summary>
        public int Used { get; }
        /// <summary>손상을 반영한 용량. 게이지의 분모.</summary>
        public int EffectiveCapacity { get; }
        /// <summary>손상 전 용량(확장·수리가 바꾸는 값).</summary>
        public int BaseCapacity { get; }
        public bool Damaged { get; }
        /// <summary>수리비를 이미 냈고 다음 날 아침 복구된다.</summary>
        public bool RepairScheduled { get; }
        public long RepairCost { get; }
        /// <summary>용량을 넘은 양. 0보다 크면 영업 개시·하루 종료 전에 비우거나 확장해야 한다.</summary>
        public int Overflow { get; }

        public WarehouseView(int used, int effectiveCapacity, int baseCapacity, bool damaged, bool repairScheduled, long repairCost, int overflow)
        {
            Used = used;
            EffectiveCapacity = effectiveCapacity;
            BaseCapacity = baseCapacity;
            Damaged = damaged;
            RepairScheduled = repairScheduled;
            RepairCost = repairCost;
            Overflow = overflow;
        }
    }

    /// <summary>매대·작업장 같은 단순 수용 공간.</summary>
    public sealed class SpaceView
    {
        public int Used { get; }
        public int Capacity { get; }
        public int Free => Math.Max(0, Capacity - Used);

        public SpaceView(int used, int capacity)
        {
            Used = used;
            Capacity = capacity;
        }
    }

    /// <summary>품목별 재고. 재료는 매대 0, 완제품은 작업장 0이다.</summary>
    public readonly struct ShopItemRow
    {
        public ItemId Item { get; }
        public int InWarehouse { get; }
        public int OnCounter { get; }
        public int InWorkshop { get; }
        /// <summary>평균 단가(반올림). Session의 장부라 경제에는 영향이 없다. 보유가 0이면 UI가 "-"로 보여 준다.</summary>
        public int AverageCost { get; }

        public ShopItemRow(ItemId item, int inWarehouse, int onCounter, int inWorkshop, int averageCost)
        {
            AverageCost = averageCost;
            Item = item;
            InWarehouse = inWarehouse;
            OnCounter = onCounter;
            InWorkshop = inWorkshop;
        }
    }

    /// <summary>플레이어 상점의 지금 모습(골드 + 세 공간 + 품목별 재고). 행은 재료 → 완제품 순서.</summary>
    public sealed class ShopSnapshot
    {
        public long Gold { get; }
        public WarehouseView Warehouse { get; }
        public SpaceView Counter { get; }
        public SpaceView Workshop { get; }
        public IReadOnlyList<ShopItemRow> Items { get; }

        public ShopSnapshot(long gold, WarehouseView warehouse, SpaceView counter, SpaceView workshop, IReadOnlyList<ShopItemRow> items)
        {
            Gold = gold;
            Warehouse = warehouse;
            Counter = counter;
            Workshop = workshop;
            Items = items;
        }

        public ShopItemRow ItemOf(ItemId item)
        {
            for (int i = 0; i < Items.Count; i++)
                if (Items[i].Item == item) return Items[i];
            throw new ArgumentException($"{item}은(는) 재고표에 없다.", nameof(item));
        }
    }
}
