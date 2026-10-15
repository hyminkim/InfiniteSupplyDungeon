using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>제작(작업장 투입) 표의 한 줄. 재료 하나와 그것으로 만드는 완제품이 짝이다.</summary>
    public readonly struct CraftLine
    {
        public ItemId Material { get; }
        public ItemId Product { get; }
        /// <summary>1회 가공에 드는 재료 수. 투입 수량은 이 값의 배수로만 정해진다.</summary>
        public int InputCount { get; }
        public int InWarehouse { get; }
        /// <summary>이미 작업장에 들어 있는 수량(투입은 되돌릴 수 없다).</summary>
        public int InWorkshop { get; }
        /// <summary>초안 투입 수량(슬라이더 값, InputCount의 배수).</summary>
        public int Quantity { get; }
        /// <summary>창고 재고와 작업장 빈 자리(다른 줄의 몫을 뺀)가 허락하는 최대 수량 — 슬라이더의 오른쪽 끝.</summary>
        public int MaxQuantity { get; }
        /// <summary>★ (Quantity / InputCount) × OutputCount. 영업 개시 때 이만큼 만들어진다(작업장에 이미 있던 재료는 따로 센다).</summary>
        public int ExpectedProducts { get; }
        /// <summary>1회 가공으로 나오는 완제품 수(철검 1 / 갑옷 1 / 포션 2 / 식량 3).</summary>
        public int OutputCount { get; }

        public CraftLine(ItemId material, ItemId product, int inputCount, int inWarehouse, int inWorkshop,
            int quantity, int maxQuantity, int expectedProducts, int outputCount = 1)
        {
            Material = material;
            Product = product;
            InputCount = inputCount;
            InWarehouse = inWarehouse;
            InWorkshop = inWorkshop;
            Quantity = quantity;
            MaxQuantity = maxQuantity;
            ExpectedProducts = expectedProducts;
            OutputCount = outputCount;
        }
    }

    /// <summary>
    /// 제작 초안의 미리보기. 확정 전까지 아무것도 옮기지 않은 상태다. 레시피가 있는 재료만 줄이 있다.
    /// </summary>
    public sealed class CraftPreview
    {
        public IReadOnlyList<CraftLine> Lines { get; }
        /// <summary>투입 후 작업장에 든 총 수량(지금 든 것 + 초안 합계).</summary>
        public int WorkshopUsedAfter { get; }
        public int WorkshopCapacity { get; }
        /// <summary>지금 <c>ConfirmCraft</c>가 성공하는지. 빈 초안은 InvalidQuantity다(확정 버튼 비활성).</summary>
        public CommandResult CanConfirm { get; }

        public CraftPreview(IReadOnlyList<CraftLine> lines, int workshopUsedAfter, int workshopCapacity, CommandResult canConfirm)
        {
            Lines = lines;
            WorkshopUsedAfter = workshopUsedAfter;
            WorkshopCapacity = workshopCapacity;
            CanConfirm = canConfirm;
        }

        public CraftLine LineOf(ItemId material)
        {
            for (int i = 0; i < Lines.Count; i++)
                if (Lines[i].Material == material) return Lines[i];
            throw new ArgumentException($"{material}은(는) 제작 표에 없다.", nameof(material));
        }
    }
}
