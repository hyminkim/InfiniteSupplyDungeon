namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>게임 오버 사유. None이면 진행 중이다.</summary>
    public enum DefeatReason
    {
        None = 0,
        /// <summary>습격 뒤 수리비를 내지 못했다(<see cref="SimulationParameters.RepairDefeatEndsGame"/>가 true일 때만).</summary>
        RepairUnpaid,
        /// <summary>기한 안에 던전 체력을 0으로 만들지 못해 마을이 멸망했다.</summary>
        TownDestroyed,
    }
}
