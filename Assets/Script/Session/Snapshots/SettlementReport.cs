using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>공방에서 나온 완제품 한 줄. 완제품은 전부 창고로 들어온다.</summary>
    public readonly struct CraftedRow
    {
        public ItemId Product { get; }
        public int Quantity { get; }

        public CraftedRow(ItemId product, int quantity)
        {
            Product = product;
            Quantity = quantity;
        }
    }

    /// <summary>오늘 매입 내역의 한 줄(재료별 수량과 지불액).</summary>
    public readonly struct CostRow
    {
        public ItemId Item { get; }
        public int Quantity { get; }
        public long Cost { get; }

        public CostRow(ItemId item, int quantity, long cost)
        {
            Item = item;
            Quantity = quantity;
            Cost = cost;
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
        /// <summary>오늘 확정한 재료 매입비 합계(Session이 세어 둔다). 재료별 내역은 <see cref="Purchases"/>.</summary>
        public long PurchaseCost { get; }
        public long UpkeepPaid { get; }
        /// <summary>골드가 모자라 못 낸 유지비(아직 빚으로 쌓지 않는다).</summary>
        public long UpkeepUnpaid { get; }
        /// <summary>★ Revenue − PurchaseCost − UpkeepPaid − OtherCost + Futures.NetEffect(리버스 대금 − 레버리지 인도 원재료 값 − 몰수 증거금 − 수수료).</summary>
        public long NetProfit { get; }
        public long GoldNow { get; }
        /// <summary>제작된 완제품(0개인 품목은 뺀다).</summary>
        public IReadOnlyList<CraftedRow> Crafted { get; }
        /// <summary>0보다 크면 창고 정리 팝업을 해결하기 전에는 Continue가 거절된다.</summary>
        public int Overflow { get; }
        /// <summary>오늘 완제품별 판매 내역(4종 모두, 안 팔린 품목은 수량 0).</summary>
        public IReadOnlyList<SoldRow> Sales { get; }
        /// <summary>오늘 재료별 매입 내역(4종 모두, 안 산 재료는 수량 0).</summary>
        public IReadOnlyList<CostRow> Purchases { get; }
        /// <summary>오늘 쓴 수리비 합계.</summary>
        public long OtherCost { get; }
        /// <summary>오늘의 선물 거래 줄(없으면 <see cref="FuturesReceipt.Empty"/>). 순수익에는 <see cref="FuturesReceipt.NetEffect"/>가 이미 들어 있다.</summary>
        public FuturesReceipt Futures { get; }

        public SettlementReport(int day, long revenue, long purchaseCost, long upkeepPaid, long upkeepUnpaid, long netProfit,
            long goldNow, IReadOnlyList<CraftedRow> crafted, int overflow,
            IReadOnlyList<SoldRow> sales, IReadOnlyList<CostRow> purchases, long otherCost, FuturesReceipt futures = null)
        {
            Sales = sales;
            Purchases = purchases;
            OtherCost = otherCost;
            Futures = futures ?? FuturesReceipt.Empty;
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
