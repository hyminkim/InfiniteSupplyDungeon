using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// ④ 완제품 시세(경제 개편: 수요곡선 시세): 가격 = 기초가 × 모험가 구매력 지수 × 수급 배율.
    ///
    /// 수급 배율은 <see cref="Multiplier"/>(공급 ÷ 필요량이 1이면 1.0, 많으면 싸고 적으면 비싸다), 구매력 지수는 <see cref="AdventurerIndex"/>
    /// (모험가 1인당 현금이 기준 몫의 몇 배인가)다. 지수는 클램프하지 않는다 — 돈이 쏠리면 시세가 그대로 따라간다.
    /// 반올림은 0.5 올림 후 최소 1(<see cref="EngineMath.RoundPrice"/>, 판단). 정적 순수 계산이다 — 상태 클래스를 모른다.
    /// 소화율(<see cref="ProductCR"/>)은 시세에는 쓰지 않고 길드 매입 가중치용 기록으로만 남는다.
    /// </summary>
    public static class ProductPriceModel
    {
        /// <summary>
        /// 수급 배율 exp(−k × (max(0, 공급) / max(1, 필요량) − 1)). 공급 = 필요량이면 1.0.
        /// 원재료·마석 시세(<see cref="RawPriceModel"/>)도 이 한 곳을 쓴다.
        /// </summary>
        public static double Multiplier(double k, double supply, double need)
            => Math.Exp(-k * (Math.Max(0.0, supply) / Math.Max(1.0, need) - 1.0));

        /// <summary>모험가 구매력 지수 = (현금 / N) / (몫 × T0). T0는 개시 시점의 1인당 전체 통화(<see cref="EconomySimulation.PurchasingPowerBase"/>). 클램프 없음.</summary>
        public static double AdventurerIndex(long cash, double population, double t0, double share)
            => (cash / (double)EngineMath.PopulationFloor(population)) / (share * t0);

        /// <summary>
        /// ★ 완제품 시세 P_j = RoundPrice(B_j × I_adv × Multiplier(k, S_j, N_j)). ItemId 인덱스 int[](완제품 칸만 값).
        /// baseValue는 R&amp;D 품질 연구가 반영된 오늘의 유효 기초가, need는 오늘 수요(<see cref="MarketClearing.Demands"/>),
        /// merchantStock은 길드 재고 + 플레이어 창고 + 매대의 합계다.
        /// </summary>
        public static int[] Compute(SimulationParameters p, int[] baseValue, int[] need, int[] merchantStock, double adventurerIndex)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            var prices = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products)
            {
                int j = (int)product;
                prices[j] = EngineMath.RoundPrice(baseValue[j] * adventurerIndex * Multiplier(p.PriceCurveK, merchantStock[j], need[j]));
            }
            return prices;
        }

        /// <summary>
        /// ★ Formula §5.4-3 ProductCR_j = Qty_sold,j / (S_player,j + S_guild,j), 범위 [0,1].
        /// 판단(명세 공백): 시장 총 공급이 0이라 측정할 수 없는 날은 §5.2-3의 원재료 규칙처럼 전날 값을 유지한다.
        /// </summary>
        public static double ProductCR(int qtySold, int supplyTotal, double previous)
        {
            if (supplyTotal <= 0) return previous;
            return EngineMath.Clamp01((double)qtySold / supplyTotal);
        }
    }
}
