using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// <see cref="OrderPreview.Faults"/>가 실패한 이유를 비트로 담는다. 여러 개가 동시에 설 수 있다
    /// (예: 소지금도 모자라고 창고도 넘칠 수 있다) — 그래서 bool 하나가 아니라 [Flags]다.
    /// </summary>
    [Flags]
    public enum OrderFault
    {
        None = 0,
        /// <summary>소지금이 매입 대금보다 적다.</summary>
        NotAffordable = 1 << 0,
        /// <summary>매입·진열을 반영한 창고 사용량이 창고 용량을 넘는다.</summary>
        StorageOver = 1 << 1,
        /// <summary>진열 목표 총합이 매대 용량을 넘는다.</summary>
        StallOver = 1 << 2,
        /// <summary>진열 목표를 올리려는 양이 창고 재고(+이미 진열된 몫)보다 많다.</summary>
        StockShort = 1 << 3,
        /// <summary>매입 수량이 오늘 시장에 남은 매물보다 많다.</summary>
        MarketShort = 1 << 4,
        /// <summary>가공 지시 총합이 공방 처리량을 넘는다.</summary>
        WorkshopOver = 1 << 5,
        /// <summary>가공 지시가 매입 후 창고 재고보다 많다.</summary>
        CraftShort = 1 << 6,
    }

    /// <summary>
    /// 주문을 적용했을 때 어떻게 되는지 미리 계산한 결과. 상태를 바꾸지 않는다.
    /// <see cref="ShopState.Preview"/>가 만들어 준다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    ///
    /// 04번 화면의 푸터 합계(총 적재량 / 창고 여유분 / 총 결제 금액)와 실시간 경고가 전부 이 struct 하나에서 나온다.
    /// UI가 `min(소지금 / 단가, 창고 여유, 남은 매물)`을 따로 계산하지 않게 하는 것이 목적이다 —
    /// 규칙이 두 곳에 있으면 밸런싱 중에 한쪽만 고쳐진다.
    ///
    /// Stage 1에서 재고 부족(StockShort)·시장 물량 부족(MarketShort)이 여기로 들어왔다.
    /// 이전에는 UI 상한(MaxBuyable/MaxDisplayable)만 막고 있던 구멍이라, 슬라이더를 거치지 않고
    /// 값을 채우면(예: 밸런싱 스크립트) Apply가 터질 수 있었다 — 이제 Preview 하나로 닫힌다.
    /// </summary>
    public readonly struct OrderPreview
    {
        public readonly int TotalBuyQuantity;

        /// <summary>int로 곱하면 수량 × 단가가 넘칠 수 있어 long으로 승격했다 — 오버플로 방어가 여기로 넘어왔다.</summary>
        public readonly long TotalBuyCost;

        /// <summary>매대에 올려둘 목표 수량의 총합. 현재 진열량과의 차이(<see cref="DisplayUpQuantity"/>/<see cref="DisplayDownQuantity"/>)만큼만 실제로 움직인다.</summary>
        public readonly int TotalDisplayTarget;

        /// <summary>창고→매대로 실제로 움직이는 합(목표를 올린 품목들의 델타 합).</summary>
        public readonly int DisplayUpQuantity;

        /// <summary>매대→창고로 실제로 움직이는 합(목표를 내린 품목들의 델타 합).</summary>
        public readonly int DisplayDownQuantity;

        public readonly long GoldAfter;

        public readonly int StorageUsedAfter;
        public readonly int StorageCapacity;

        public readonly int StallUsedAfter;
        public readonly int StallCapacity;

        public readonly int TotalCraftQuantity;
        public readonly int WorkshopUsedAfter;
        public readonly int WorkshopCapacity;

        public readonly OrderFault Faults;

        /// <summary>
        /// StockShort/MarketShort가 설 때만 의미가 있다 — 두 결함 중 먼저 걸린 품목 하나를 담는다(여러 개가 모자라도 첫 번째만).
        /// 기본값은 <see cref="ItemId.IronOre"/>다. `ItemId`에 센티널(None)을 추가하면 `ItemIds.Count`
        /// (= `Enum.GetValues().Length`)가 틀어져 창고 배열 3개의 크기가 어긋나므로 일부러 추가하지 않았다.
        /// </summary>
        public readonly ItemId FaultItem;

        public OrderPreview(
            int totalBuyQuantity, long totalBuyCost, int totalDisplayTarget,
            int displayUpQuantity, int displayDownQuantity,
            long goldAfter,
            int storageUsedAfter, int storageCapacity,
            int stallUsedAfter, int stallCapacity,
            int totalCraftQuantity, int workshopUsedAfter, int workshopCapacity,
            OrderFault faults, ItemId faultItem)
        {
            TotalBuyQuantity = totalBuyQuantity;
            TotalBuyCost = totalBuyCost;
            TotalDisplayTarget = totalDisplayTarget;
            DisplayUpQuantity = displayUpQuantity;
            DisplayDownQuantity = displayDownQuantity;
            GoldAfter = goldAfter;
            StorageUsedAfter = storageUsedAfter;
            StorageCapacity = storageCapacity;
            StallUsedAfter = stallUsedAfter;
            StallCapacity = stallCapacity;
            TotalCraftQuantity = totalCraftQuantity;
            WorkshopUsedAfter = workshopUsedAfter;
            WorkshopCapacity = workshopCapacity;
            Faults = faults;
            FaultItem = faultItem;
        }

        /// <summary>남은 창고 여유분. 초과하면 음수가 된다 — 그 순간 화면이 경고해야 한다(기획서 §8, 04번 화면).</summary>
        public int StorageFreeAfter => StorageCapacity - StorageUsedAfter;
        public int StallFreeAfter => StallCapacity - StallUsedAfter;
        public int WorkshopFreeAfter => WorkshopCapacity - WorkshopUsedAfter;

        public bool IsAffordable => (Faults & OrderFault.NotAffordable) == 0;
        public bool IsStorageOver => (Faults & OrderFault.StorageOver) != 0;
        public bool IsStallOver => (Faults & OrderFault.StallOver) != 0;
        public bool IsStockShort => (Faults & OrderFault.StockShort) != 0;
        public bool IsMarketShort => (Faults & OrderFault.MarketShort) != 0;
        public bool IsWorkshopOver => (Faults & OrderFault.WorkshopOver) != 0;
        public bool IsCraftShort => (Faults & OrderFault.CraftShort) != 0;

        /// <summary>Decide 버튼의 활성 조건. Stage 1부터는 이 값이 참이면 <see cref="ShopState.Apply"/>가 반드시 성공한다.</summary>
        public bool IsValid => Faults == OrderFault.None;

        // Apply의 throw 메시지와 드라이버의 경고 로그에서만 쓰인다. RefreshFooter는 필드를 직접 읽는다.
        public override string ToString()
            => $"매입 {TotalBuyQuantity}개 / {TotalBuyCost} G · 진열 목표 {TotalDisplayTarget}개(↑{DisplayUpQuantity}/↓{DisplayDownQuantity}) · " +
               $"잔액 {GoldAfter} G · 창고 {StorageUsedAfter}/{StorageCapacity} · 매대 {StallUsedAfter}/{StallCapacity} · " +
               $"공방 {WorkshopUsedAfter}/{WorkshopCapacity} · " +
               $"결함 {Faults}" + (Faults == OrderFault.None ? "" : $"({FaultItem})");
    }
}
