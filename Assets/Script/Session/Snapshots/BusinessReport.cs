using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>플레이어 매대에서 팔린 완제품 한 줄.</summary>
    public readonly struct SoldRow
    {
        public ItemId Product { get; }
        public int Quantity { get; }
        public long Revenue { get; }

        public SoldRow(ItemId product, int quantity, long revenue)
        {
            Product = product;
            Quantity = quantity;
            Revenue = revenue;
        }
    }

    /// <summary>
    /// 영업 개시 결과(연출의 재료). ★ 플레이어 몫만 있다 — 경쟁 상점이 얼마나 팔았는지는 플레이어가 알 수 없는 정보다.
    /// Business 단계부터 다음 ShopOps 시작까지 유지된다(봇·UI가 정산 단계에서 다시 읽을 수 있게).
    /// </summary>
    public sealed class BusinessReport
    {
        /// <summary>완제품 4종 모두(팔리지 않은 품목은 수량 0).</summary>
        public IReadOnlyList<SoldRow> PlayerSold { get; }
        public long TotalRevenue { get; }
        /// <summary>
        /// 영업 연출에 쓸 손님 수. ★ 사용자 승인 하에 일부러 거칠게 노출한다: 실제 구매자 수 N = uniform[인구/2, 인구]를 연출용 난수로 뽑고
        /// 밖으로 나가는 것은 1 + N/100뿐이다. N도 인구도 알 수 없다.
        /// </summary>
        public int CustomerCount { get; }

        public BusinessReport(IReadOnlyList<SoldRow> playerSold, long totalRevenue, int customerCount)
        {
            PlayerSold = playerSold;
            TotalRevenue = totalRevenue;
            CustomerCount = customerCount;
        }

        public SoldRow SoldOf(ItemId product)
        {
            for (int i = 0; i < PlayerSold.Count; i++)
                if (PlayerSold[i].Product == product) return PlayerSold[i];
            throw new ArgumentException($"{product}은(는) 판매 표에 없다.", nameof(product));
        }
    }
}
