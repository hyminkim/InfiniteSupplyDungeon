using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>일괄 매입 표(§6.3.2)의 한 줄.</summary>
    public readonly struct BuyLine
    {
        public ItemId Material { get; }
        public int Price { get; }
        /// <summary>오늘 이 재료를 더 살 수 있는 길드 할당 잔여.</summary>
        public int AvailableToBuy { get; }
        /// <summary>초안 수량(슬라이더 값).</summary>
        public int Quantity { get; }
        /// <summary>다른 줄의 비용을 빼고 남은 골드와 할당 잔여가 허락하는 최대 수량 — 슬라이더의 오른쪽 끝.</summary>
        public int MaxQuantity { get; }
        public long Cost { get; }

        public BuyLine(ItemId material, int price, int availableToBuy, int quantity, int maxQuantity, long cost)
        {
            Material = material;
            Price = price;
            AvailableToBuy = availableToBuy;
            Quantity = quantity;
            MaxQuantity = maxQuantity;
            Cost = cost;
        }
    }

    /// <summary>
    /// 매입 초안의 미리보기. 슬라이더를 끌 때마다 하단의 "총 결제 금액 / 예상 적재량"을 다시 그리는 데 쓴다.
    /// 확정 전까지 아무것도 사지 않은 상태다.
    /// </summary>
    public sealed class BuyPreview
    {
        public IReadOnlyList<BuyLine> Lines { get; }
        public long TotalCost { get; }
        public int TotalUnits { get; }
        /// <summary>작업장 빈 자리에 먼저 들어가는 몫(Domain의 매입 규칙: 작업장 먼저, 나머지는 창고).</summary>
        public int UnitsToWorkshop { get; }
        public int UnitsToWarehouse { get; }
        /// <summary>매입 후 창고 여유. 음수면 과적이다(매입 자체는 허용되고, 영업 개시 전에 비우면 된다).</summary>
        public int WarehouseFreeAfter { get; }
        public int OverflowAfter { get; }
        public long GoldAfter { get; }
        /// <summary>지금 <c>ConfirmBuy</c>가 성공하는지. 빈 초안은 InvalidQuantity다(확정 버튼 비활성).</summary>
        public CommandResult CanConfirm { get; }

        public BuyPreview(IReadOnlyList<BuyLine> lines, long totalCost, int totalUnits, int unitsToWorkshop, int unitsToWarehouse,
            int warehouseFreeAfter, int overflowAfter, long goldAfter, CommandResult canConfirm)
        {
            Lines = lines;
            TotalCost = totalCost;
            TotalUnits = totalUnits;
            UnitsToWorkshop = unitsToWorkshop;
            UnitsToWarehouse = unitsToWarehouse;
            WarehouseFreeAfter = warehouseFreeAfter;
            OverflowAfter = overflowAfter;
            GoldAfter = goldAfter;
            CanConfirm = canConfirm;
        }

        public BuyLine LineOf(ItemId material)
        {
            for (int i = 0; i < Lines.Count; i++)
                if (Lines[i].Material == material) return Lines[i];
            throw new ArgumentException($"{material}은(는) 매입 표에 없다.", nameof(material));
        }
    }
}
