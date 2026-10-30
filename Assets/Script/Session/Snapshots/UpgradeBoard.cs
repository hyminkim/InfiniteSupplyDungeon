using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    public readonly struct RepairRow
    {
        public bool Damaged { get; }
        public long Cost { get; }
        public bool CanAfford { get; }

        public RepairRow(bool damaged, long cost, bool canAfford)
        {
            Damaged = damaged;
            Cost = cost;
            CanAfford = canAfford;
        }
    }

    /// <summary>
    /// 업그레이드 보드. v1.1 빌드에는 골드 확장·골드 연구가 없고(용량 확장은 마석 R&amp;D — <see cref="ResearchBoard"/>) 창고 수리만 남는다.
    /// 수리는 즉시 반영이다(§5.9-2).
    /// </summary>
    public sealed class UpgradeBoard
    {
        public RepairRow Repair { get; }

        public UpgradeBoard(RepairRow repair)
        {
            Repair = repair;
        }
    }
}
