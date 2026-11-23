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
        /// <summary>오늘 이 재료를 더 살 수 있는 시장 잔여 물량.</summary>
        public int AvailableToBuy { get; }
        /// <summary>초안 수량(슬라이더 값).</summary>
        public int Quantity { get; }
        /// <summary>다른 줄의 비용·수량을 빼고 남은 골드, 시장 잔여 물량, 창고 빈 자리가 허락하는 최대 수량 — 슬라이더의 오른쪽 끝.</summary>
        public int MaxQuantity { get; }
        public long Cost { get; }
        /// <summary>오늘 이미 확정해 산 수량. 되돌릴 수 없으므로 슬라이더는 이 아래로 내려가지 못하고, 초안은 여기에 더 사는 몫이다.</summary>
        public int Confirmed { get; }

        public BuyLine(ItemId material, int price, int availableToBuy, int quantity, int maxQuantity, long cost, int confirmed = 0)
        {
            Confirmed = confirmed;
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
        /// <summary>매입 후 창고에 든 총 수량(산 재료는 전부 창고로 들어온다).</summary>
        public int WarehouseUsedAfter { get; }
        /// <summary>창고의 유효 용량(손상 반영). 매입은 이를 넘지 못한다.</summary>
        public int WarehouseCapacity { get; }
        public long GoldAfter { get; }
        /// <summary>지금 <c>ConfirmBuy</c>가 성공하는지. 빈 초안은 InvalidQuantity다(확정 버튼 비활성).</summary>
        public CommandResult CanConfirm { get; }

        public BuyPreview(IReadOnlyList<BuyLine> lines, long totalCost, int totalUnits, int warehouseUsedAfter, int warehouseCapacity,
            long goldAfter, CommandResult canConfirm)
        {
            Lines = lines;
            TotalCost = totalCost;
            TotalUnits = totalUnits;
            WarehouseUsedAfter = warehouseUsedAfter;
            WarehouseCapacity = warehouseCapacity;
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
