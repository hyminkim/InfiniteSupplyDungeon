using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// ④ 완제품 시세(명세 v1.1 §5.4): 길드의 생산 원가 하한 P_min과 모험가의 지불 상한 P_max 사이에서
    /// 전날 완제품 소화율 ProductCR이 체결 위치를 정한다. 원재료 시세(<see cref="RawPriceModel"/>)와 같은 ZOPA 꼴이다.
    ///
    /// 시차 체인(§2.4): 이 모델은 **당일** 원재료 시세(순서 ②에서 확정)와 전날 소화율을 읽는다.
    /// 반올림·클램프(§5.4): 단가 max(1, 가격)과 0.5 올림(명세 공백, 판단), N은 max(1, ⌊N⌋), D는 max(1.0, D), ProductCR은 [0,1].
    /// 정적 순수 계산이다 — 상태 클래스를 모른다.
    /// </summary>
    public static class ProductPriceModel
    {
        /// <summary>
        /// 1일 차 특례(§2.3): 완제품 시세는 전부 BasePrice다. 2일 차 계산의 PrevProductPrice도 이 값이다.
        /// baseValue는 R&amp;D 품질 연구가 반영된 유효 기초가(ItemId 인덱스; 생략하면 <c>p.BaseValue</c>).
        /// </summary>
        public static int[] Day1Prices(SimulationParameters p, int[] baseValue = null)
        {
            baseValue ??= p.BaseValue;
            var prices = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products) prices[(int)product] = baseValue[(int)product];
            return prices;
        }

        /// <summary>
        /// ★ Formula §5.4-1 P_min,j = RawPrice_i × (In_raw,i / Out_product,j) — 길드는 쿼터를 당일 전량 가공하므로 당일 원재료 매입가에 레시피 비율을 곱한 생산 원가.
        /// ItemId 인덱스 double[](완제품 칸만 값).
        /// </summary>
        public static double[] GuildFloors(RecipeBook recipes, int[] rawPrice)
        {
            var pmin = new double[ItemIds.Count];
            foreach (var product in ItemIds.Products)
            {
                var r = recipes.OfProduct(product);
                pmin[(int)product] = rawPrice[(int)r.Material] * ((double)r.InputCount / r.OutputCount);
            }
            return pmin;
        }

        /// <summary>
        /// ★ Formula §5.4-2 P_max,j = min(BasePrice_j × (1.0 + (D − 100)/200) × 2.0, MarketCash / N).
        /// 앞 항은 위험도에 따른 최고 수용가, 뒤 항은 1인당 가용 전 재산이다.
        /// </summary>
        public static double[] AdventurerCeilings(SimulationParameters p, double danger, long marketCash, double population, int[] baseValue = null)
        {
            baseValue ??= p.BaseValue; // R&D 품질 연구가 반영된 유효 기초가(생략하면 파라미터 기본값)
            double d = Math.Max(1.0, danger);
            int n = EngineMath.PopulationFloor(population);
            double perCapita = Math.Max(0, marketCash) / (double)n;

            var pmax = new double[ItemIds.Count];
            foreach (var product in ItemIds.Products)
            {
                double dangerCap = baseValue[(int)product] * (1.0 + (d - 100.0) / 200.0) * 2.0;
                pmax[(int)product] = Math.Min(dangerCap, perCapita);
            }
            return pmax;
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

        /// <summary>
        /// ★ Formula §5.4-4 완제품 시세: P_low = min(P_min, P_max), P_high = max(P_min, P_max),
        /// price = P_low + ProductCR × (P_high − P_low). 0.5 올림 후 max(1, ·).
        /// </summary>
        public static int Zopa(double pMin, double pMax, double cr) => RawPriceModel.Zopa(pMin, pMax, cr);

        /// <summary>
        /// 완제품 4종의 당일 시세를 구한다(ItemId 인덱스 int[], 완제품 칸만 값).
        /// rawPrice는 오늘 확정된 원재료 시세, prevProductCR은 ItemId 인덱스 double[](완제품 칸만 읽음),
        /// marketCash는 ③ 길드 매입 대금이 반영된 값이다.
        /// </summary>
        public static int[] Compute(SimulationParameters p, RecipeBook recipes, int[] rawPrice, double[] prevProductCR,
            double danger, long marketCash, double population, int[] baseValue = null)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));

            var pmin = GuildFloors(recipes, rawPrice);
            var pmax = AdventurerCeilings(p, danger, marketCash, population, baseValue);

            var prices = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products)
            {
                int j = (int)product;
                prices[j] = Zopa(pmin[j], pmax[j], prevProductCR[j]);
            }
            return prices;
        }
    }
}
