namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 하룻밤 습격의 결과 리포트. ①아침 손실 보고 화면(프로젝트_개요 §8 06번, 확정 3번)이 그대로
    /// 읽어서 그린다 — 소문처럼 모호하게 만들지 않고 **정확한 수치**를 보여주는 유일한 데이터다.
    ///
    /// <see cref="Looted"/>는 창고분/매대분으로 **나누지 않는다.** 확정 5번(매대도 창고와 동등한
    /// 습격 대상)이 둘을 하나의 풀로 묶었는데, 보고서가 다시 구분하면 플레이어에게 "매대는
    /// 안전하다"는, 이미 없앤 구분을 다시 가르치는 셈이 된다.
    /// </summary>
    public readonly struct RaidLoss
    {
        /// <summary>창고·매대를 가리지 않고 털린 것. <see cref="ShopState.Loot"/> 참조.</summary>
        public readonly ItemTally Looted;
        /// <summary>용량이 줄어 넘친 만큼 자동 폐기된 것. <see cref="ShopState.DiscardOverflow"/> 참조.</summary>
        public readonly ItemTally Discarded;
        public readonly int StorageCapacityLost;
        public readonly int StallCapacityLost;

        public int TotalLooted => Looted.Total;
        public int TotalDiscarded => Discarded.Total;

        /// <summary>넷 다 0 — 아무 일도 없었던 조용한 밤.</summary>
        public bool IsQuiet => TotalLooted == 0 && TotalDiscarded == 0 && StorageCapacityLost == 0 && StallCapacityLost == 0;

        public RaidLoss(ItemTally looted, ItemTally discarded, int storageCapacityLost, int stallCapacityLost)
        {
            Looted = looted;
            Discarded = discarded;
            StorageCapacityLost = storageCapacityLost;
            StallCapacityLost = stallCapacityLost;
        }
    }
}
