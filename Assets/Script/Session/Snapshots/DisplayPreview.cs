using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>일괄 진열 표(§6.3.3)의 한 줄.</summary>
    public readonly struct DisplayLine
    {
        public ItemId Product { get; }
        public int Price { get; }
        public int InWarehouse { get; }
        public int OnCounter { get; }
        /// <summary>초안 진열 수량(슬라이더 값). 지금 매대 수량보다 작으면 창고로 되돌리는 것이다.</summary>
        public int Target { get; }
        /// <summary>min(지금 매대 + 창고 재고, 다른 줄이 쓰고 남은 매대 자리) — 슬라이더의 오른쪽 끝.</summary>
        public int MaxTarget { get; }
        /// <summary>Target × Price. 실제 판매는 모험가 수요에 달려 있어 "기대" 수익일 뿐이다.</summary>
        public long ExpectedRevenue { get; }
        /// <summary>지금 매대를 줄일 수 있는 하한 — 내린 만큼 창고로 돌아오므로 창고 빈 자리가 허락하는 만큼만 내릴 수 있다.</summary>
        public int MinTarget { get; }

        public DisplayLine(ItemId product, int price, int inWarehouse, int onCounter, int target, int maxTarget, long expectedRevenue,
            int minTarget = 0)
        {
            MinTarget = minTarget;
            Product = product;
            Price = price;
            InWarehouse = inWarehouse;
            OnCounter = onCounter;
            Target = target;
            MaxTarget = maxTarget;
            ExpectedRevenue = expectedRevenue;
        }
    }

    /// <summary>진열 초안의 미리보기. 확정 전까지 매대는 그대로다.</summary>
    public sealed class DisplayPreview
    {
        public IReadOnlyList<DisplayLine> Lines { get; }
        /// <summary>초안대로 진열했을 때의 매대 사용량(전 품목 합계).</summary>
        public int CounterUsedAfter { get; }
        public int CounterCapacity { get; }
        public long TotalExpectedRevenue { get; }
        /// <summary>지금 <c>ConfirmDisplay</c>가 성공하는지. 바뀐 줄이 없으면 InvalidQuantity다(확정 버튼 비활성).</summary>
        public CommandResult CanConfirm { get; }

        public DisplayPreview(IReadOnlyList<DisplayLine> lines, int counterUsedAfter, int counterCapacity,
            long totalExpectedRevenue, CommandResult canConfirm)
        {
            Lines = lines;
            CounterUsedAfter = counterUsedAfter;
            CounterCapacity = counterCapacity;
            TotalExpectedRevenue = totalExpectedRevenue;
            CanConfirm = canConfirm;
        }

        public DisplayLine LineOf(ItemId product)
        {
            for (int i = 0; i < Lines.Count; i++)
                if (Lines[i].Product == product) return Lines[i];
            throw new ArgumentException($"{product}은(는) 진열 표에 없다.", nameof(product));
        }
    }
}
