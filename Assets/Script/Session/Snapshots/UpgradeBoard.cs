using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>구역 확장 한 줄. 버튼 한 번이 <see cref="Step"/>칸을 <see cref="NextCost"/>에 산다.</summary>
    public readonly struct ZoneUpgrade
    {
        public ExpansionZone Zone { get; }
        public int Capacity { get; }
        public int Step { get; }
        /// <summary>창고에 과적이 있는 동안의 창고 확장은 긴급 배율이 이미 들어간 값이다.</summary>
        public long NextCost { get; }
        public bool CanAfford { get; }

        public ZoneUpgrade(ExpansionZone zone, int capacity, int step, long nextCost, bool canAfford)
        {
            Zone = zone;
            Capacity = capacity;
            Step = step;
            NextCost = nextCost;
            CanAfford = canAfford;
        }
    }

    /// <summary>완제품 연구(R&amp;D) 한 줄.</summary>
    public readonly struct ResearchRow
    {
        public ItemId Product { get; }
        public int Level { get; }
        public long NextCost { get; }
        public bool CanAfford { get; }

        public ResearchRow(ItemId product, int level, long nextCost, bool canAfford)
        {
            Product = product;
            Level = level;
            NextCost = nextCost;
            CanAfford = canAfford;
        }
    }

    public readonly struct RepairRow
    {
        public bool Damaged { get; }
        /// <summary>이미 예약됨(다음 날 아침 복구).</summary>
        public bool Scheduled { get; }
        public long Cost { get; }
        public bool CanAfford { get; }

        public RepairRow(bool damaged, bool scheduled, long cost, bool canAfford)
        {
            Damaged = damaged;
            Scheduled = scheduled;
            Cost = cost;
            CanAfford = canAfford;
        }
    }

    /// <summary>업그레이드 보드(§6.3.4): 구역 확장 3 + 연구 4 + 창고 수리. 어느 단계에서 어떤 버튼이 열리는지는 명령 쪽이 정한다.</summary>
    public sealed class UpgradeBoard
    {
        public IReadOnlyList<ZoneUpgrade> Zones { get; }
        public IReadOnlyList<ResearchRow> Research { get; }
        public RepairRow Repair { get; }

        public UpgradeBoard(IReadOnlyList<ZoneUpgrade> zones, IReadOnlyList<ResearchRow> research, RepairRow repair)
        {
            Zones = zones;
            Research = research;
            Repair = repair;
        }

        public ZoneUpgrade ZoneOf(ExpansionZone zone)
        {
            for (int i = 0; i < Zones.Count; i++)
                if (Zones[i].Zone == zone) return Zones[i];
            throw new ArgumentException($"{zone}은(는) 확장 표에 없다.", nameof(zone));
        }

        public ResearchRow ResearchOf(ItemId product)
        {
            for (int i = 0; i < Research.Count; i++)
                if (Research[i].Product == product) return Research[i];
            throw new ArgumentException($"{product}은(는) 연구 표에 없다.", nameof(product));
        }
    }
}
