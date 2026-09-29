using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>공방에서 나온 완제품 한 줄. 매대가 먼저 차고 남은 것이 창고로 간다.</summary>
    public readonly struct CraftedRow
    {
        public ItemId Product { get; }
        public int Quantity { get; }
        public int ToCounter { get; }
        public int ToWarehouse { get; }

        public CraftedRow(ItemId product, int quantity, int toCounter, int toWarehouse)
        {
            Product = product;
            Quantity = quantity;
            ToCounter = toCounter;
            ToWarehouse = toWarehouse;
        }
    }

    /// <summary>
    /// 일일 결산(§6.4.2). Settlement 단계에서만 있다. <see cref="GoldNow"/>와 <see cref="Overflow"/>는 그 시점의 값이라
    /// 비우기·확장·수리 뒤 스냅샷을 다시 받으면 갱신된다.
    /// </summary>
    public sealed class SettlementReport
    {
        public int Day { get; }
        /// <summary>오늘 플레이어 매대의 판매 대금.</summary>
        public long Revenue { get; }
        /// <summary>오늘 확정한 재료 매입비 합계(Session이 세어 둔다).</summary>
        public long PurchaseCost { get; }
        public long UpkeepPaid { get; }
        /// <summary>골드가 모자라 못 낸 유지비(아직 빚으로 쌓지 않는다).</summary>
        public long UpkeepUnpaid { get; }
        /// <summary>★ Revenue − PurchaseCost − UpkeepPaid. 확장·연구·수리비는 투자라 넣지 않는다.</summary>
        public long NetProfit { get; }
        public long GoldNow { get; }
        /// <summary>제작된 완제품(0개인 품목은 뺀다).</summary>
        public IReadOnlyList<CraftedRow> Crafted { get; }
        /// <summary>0보다 크면 창고 정리 팝업을 해결하기 전에는 Continue가 거절된다.</summary>
        public int Overflow { get; }

        public SettlementReport(int day, long revenue, long purchaseCost, long upkeepPaid, long upkeepUnpaid, long netProfit,
            long goldNow, IReadOnlyList<CraftedRow> crafted, int overflow)
        {
            Day = day;
            Revenue = revenue;
            PurchaseCost = purchaseCost;
            UpkeepPaid = upkeepPaid;
            UpkeepUnpaid = upkeepUnpaid;
            NetProfit = netProfit;
            GoldNow = goldNow;
            Crafted = crafted;
            Overflow = overflow;
        }
    }
}
