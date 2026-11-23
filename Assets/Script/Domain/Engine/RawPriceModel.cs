using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// ② 원재료 시세(경제 개편: 수요곡선 시세). 레시피가 있는 4종은 P_i = 매입 기초가 × 상인 구매력 지수 × 수급 배율(시장 물량 ÷ 필요 원료량),
    /// 마석은 환전가(MagicPeg) × 수급 배율(시장 마석 ÷ 1인당 기준 수요 × 인구)이며 구매력 지수를 곱하지 않는다.
    ///
    /// 필요 원료량은 그 원재료로 만드는 완제품의 오늘 수요를 레시피 비율(In/Out)로 환산한 값이다(철 = 검 수요 × 2, 가죽 = 갑옷 × 3, 약초 = 포션 ÷ 2, 고기 = 식량 ÷ 3).
    /// 상인 구매력 지수는 길드 + 플레이어 금고가 기준 몫의 몇 배인가다(<see cref="MerchantIndex"/>, 클램프 없음).
    /// 반올림은 0.5 올림 후 최소 1. 정적 순수 계산이다 — 입력은 ItemId 인덱스 배열이고 상태 클래스를 모른다.
    /// </summary>
    public static class RawPriceModel
    {
        /// <summary>상인(길드 + 플레이어) 구매력 지수 = (돈 / N) / ((1 − 모험가 몫) × T0). 클램프 없음.</summary>
        public static double MerchantIndex(long merchantMoney, double population, double t0, double adventurerShare)
            => (merchantMoney / (double)EngineMath.PopulationFloor(population)) / ((1.0 - adventurerShare) * t0);

        /// <summary>
        /// ★ Formula §5.2-3 RawCR_i = (Qty_buy,player,i + Qty_guild,i) / Qty_avail,i, 범위 [0,1].
        /// 분모 Qty_avail이 0인 날은 전날 값을 유지한다(명세 그대로).
        /// </summary>
        public static double RawCR(int qtyBuyPlayer, int qtyGuild, int qtyAvail, double previous)
        {
            if (qtyAvail <= 0) return previous;
            return EngineMath.Clamp01(((double)qtyBuyPlayer + qtyGuild) / qtyAvail);
        }

        /// <summary>
        /// 원재료 5종의 당일 시세를 구한다(ItemId 인덱스 int[], 원재료 칸만 값; 마석 포함).
        /// marketRaw는 오늘 시장 물량(채굴 + 이월), productNeed는 오늘 완제품 수요(<see cref="MarketClearing.Demands"/>), population은 마석 필요량 계산용이다.
        /// </summary>
        public static int[] Compute(SimulationParameters p, RecipeBook recipes, int[] marketRaw, int[] productNeed, double merchantIndex, double population)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));

            var prices = new int[ItemIds.Count];
            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                if (recipes.HasRecipeFor(raw))
                {
                    var r = recipes.OfMaterial(raw);
                    double need = Math.Max(1, productNeed[(int)r.Product]) * (double)r.InputCount / r.OutputCount;
                    prices[i] = EngineMath.RoundPrice(p.BaseBuyPrice[i] * merchantIndex * ProductPriceModel.Multiplier(p.PriceCurveK, marketRaw[i], need));
                }
                else
                {
                    double need = p.ManaStonePerCapita * EngineMath.PopulationFloor(population);
                    prices[i] = EngineMath.RoundPrice(p.MagicPegValue * ProductPriceModel.Multiplier(p.PriceCurveK, marketRaw[i], need));
                }
            }
            return prices;
        }
    }
}
