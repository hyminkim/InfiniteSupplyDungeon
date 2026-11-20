namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 하룻밤 습격의 결과 리포트. 아침 손실 보고 화면이 그대로 읽어서 그린다 — 소문처럼 모호하게 만들지 않고
    /// **정확한 수치**를 보여주는 유일한 데이터다(§6.1, deck-era 확정 3).
    ///
    /// 창고와 매대가 털린다 — 작업장은 습격 대상이 아니다. 두 공간의 손실은 품목별로 합쳐 담는다.
    /// </summary>
    public readonly struct RaidLoss
    {
        /// <summary>창고·매대에서 털린 품목별 수량(두 공간 합계).</summary>
        public readonly ItemTally Looted;
        /// <summary>이 습격으로 창고가 새로 손상됐는지. 이미 손상돼 있었다면 false(중첩되지 않는다).</summary>
        public readonly bool NewlyDamaged;

        public int TotalLooted => Looted.Total;

        /// <summary>털린 것도 새 손상도 없는 조용한 밤.</summary>
        public bool IsQuiet => TotalLooted == 0 && !NewlyDamaged;

        public RaidLoss(ItemTally looted, bool newlyDamaged)
        {
            Looted = looted;
            NewlyDamaged = newlyDamaged;
        }
    }
}
