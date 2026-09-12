namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 주문을 적용했을 때 어떻게 되는지 미리 계산한 결과. 상태를 바꾸지 않는다.
    /// <see cref="ShopState.Preview"/>가 만들어 준다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    ///
    /// 04번 화면의 푸터 합계(총 적재량 / 창고 여유분 / 총 결제 금액)와 실시간 경고가 전부 이 struct 하나에서 나온다.
    /// UI가 `min(소지금 / 단가, 창고 여유, 남은 매물)`을 따로 계산하지 않게 하는 것이 목적이다 —
    /// 규칙이 두 곳에 있으면 밸런싱 중에 한쪽만 고쳐진다.
    /// </summary>
    public readonly struct OrderPreview
    {
        public readonly int TotalBuyQuantity;
        public readonly int TotalBuyCost;
        public readonly int TotalDisplayQuantity;

        public readonly int GoldAfter;

        public readonly int StorageUsedAfter;
        public readonly int StorageCapacity;

        public readonly int StallUsedAfter;
        public readonly int StallCapacity;

        public OrderPreview(
            int totalBuyQuantity, int totalBuyCost, int totalDisplayQuantity,
            int goldAfter,
            int storageUsedAfter, int storageCapacity,
            int stallUsedAfter, int stallCapacity)
        {
            TotalBuyQuantity = totalBuyQuantity;
            TotalBuyCost = totalBuyCost;
            TotalDisplayQuantity = totalDisplayQuantity;
            GoldAfter = goldAfter;
            StorageUsedAfter = storageUsedAfter;
            StorageCapacity = storageCapacity;
            StallUsedAfter = stallUsedAfter;
            StallCapacity = stallCapacity;
        }

        /// <summary>남은 창고 여유분. 초과하면 음수가 된다 — 그 순간 화면이 경고해야 한다(기획서 §8, 04번 화면).</summary>
        public int StorageFreeAfter => StorageCapacity - StorageUsedAfter;
        public int StallFreeAfter => StallCapacity - StallUsedAfter;

        public bool IsAffordable => GoldAfter >= 0;
        public bool IsStorageOver => StorageFreeAfter < 0;
        public bool IsStallOver => StallFreeAfter < 0;

        /// <summary>Decide 버튼의 활성 조건.</summary>
        public bool IsValid => IsAffordable && !IsStorageOver && !IsStallOver;

        public override string ToString()
            => $"매입 {TotalBuyQuantity}개 / {TotalBuyCost} G · 진열 {TotalDisplayQuantity}개 · " +
               $"잔액 {GoldAfter} G · 창고 {StorageUsedAfter}/{StorageCapacity} · 매대 {StallUsedAfter}/{StallCapacity}";
    }
}
