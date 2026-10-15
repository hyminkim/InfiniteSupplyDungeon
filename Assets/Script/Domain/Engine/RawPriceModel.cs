using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// ② 원재료 시세(명세 v1.1 §5.2): 모험가의 원가 하한 P_min과 길드의 역마진 상한 P_max 사이의 협상 구간(ZOPA)에서
    /// 전날 원재료 소화율 RawCR이 체결 위치를 정하는 단일 통합 공식.
    ///
    /// 정적 순수 계산이다. 입력은 모두 ItemId 인덱스 배열이고 상태 클래스를 모른다.
    /// 시차 체인(§2.4): 이 모델은 **전일** 완제품 시세(PrevProductPrice)만 읽어 순환 참조를 피한다.
    /// 반올림·클램프(§5.2): 단가는 max(1, 가격), 정수 반올림은 명세 공백이라 0.5 올림(<see cref="EngineMath.RoundPrice"/>, 판단),
    /// N은 max(1, ⌊N⌋)(§6), 분모 Supply_value는 0 나누기 방지.
    /// </summary>
    public static class RawPriceModel
    {
        /// <summary>1일 차 특례(§2.3): 원재료 시세는 전부 BasePrice다.</summary>
        public static int[] Day1Prices(SimulationParameters p)
        {
            var prices = new int[ItemIds.Count];
            foreach (var raw in ItemIds.Materials) prices[(int)raw] = p.BaseBuyPrice[(int)raw];
            return prices;
        }

        /// <summary>
        /// ★ Formula §5.2-1 P_max,i — 길드 역마진 상한선. 일반 원재료는 PrevProductPrice(완제품) × Out/In,
        /// 마석(비가공 특수재)은 MagicPeg × E^peg(기본 200)이다. ItemId 인덱스 double[], 원재료 칸만 값이 있다.
        /// ePeg는 마석 환전가 효과 배율로 이번 빌드엔 1.0이다(§5.12 '이번 빌드 구현 범위').
        /// </summary>
        public static double[] GuildCeilings(SimulationParameters p, RecipeBook recipes, int[] prevProductPrice, double ePeg = 1.0)
        {
            var pmax = new double[ItemIds.Count];
            foreach (var raw in ItemIds.Materials)
            {
                if (recipes.HasRecipeFor(raw))
                {
                    var r = recipes.OfMaterial(raw);
                    pmax[(int)raw] = prevProductPrice[(int)r.Product] * ((double)r.OutputCount / r.InputCount);
                }
                else
                {
                    pmax[(int)raw] = p.MagicPegValue * EngineMath.NonNegative(ePeg);
                }
            }
            return pmax;
        }

        /// <summary>
        /// ★ Formula §5.2-2 Cost_total = N × (Cost_supplies + Cost_equip_risk + M_life).
        ///   Cost_supplies   = PrevPrice(포션) + PrevPrice(식량)           (1인 1식 1포션)
        ///   Cost_equip_risk = BreakRateWeapon × PrevPrice(철검) + BreakRateArmor × PrevPrice(갑옷)  (기본 0.08 / 0.05)
        /// N은 max(1, ⌊N⌋). 파손율은 사건 효과 E^break를 곱하지 않은 기본값을 쓴다(명세 수식이 기본 파손율만 적었다).
        /// </summary>
        public static double CostTotal(SimulationParameters p, double population, int[] prevProductPrice)
        {
            int n = EngineMath.PopulationFloor(population);
            double supplies = prevProductPrice[(int)ItemId.Potion] + prevProductPrice[(int)ItemId.Rations];
            double equipRisk = p.BreakRateWeapon * prevProductPrice[(int)ItemId.IronSword]
                             + p.BreakRateArmor * prevProductPrice[(int)ItemId.LeatherArmor];
            return n * (supplies + equipRisk + p.MLife);
        }

        /// <summary>
        /// ★ Formula §5.2-2 P_min,i = BasePrice_i × (Cost_total / Supply_value). 마석을 포함한 5종 모두 같은 식이다.
        /// Supply_value가 0 이하(α나 D가 비정상)면 1e-9로 막아 0 나누기를 피한다(결과는 상한 클램프에서 잘린다).
        /// </summary>
        public static double[] AdventurerFloors(SimulationParameters p, double supplyValue, double population, int[] prevProductPrice)
        {
            double ratio = CostTotal(p, population, prevProductPrice) / Math.Max(1e-9, supplyValue);
            var pmin = new double[ItemIds.Count];
            foreach (var raw in ItemIds.Materials) pmin[(int)raw] = p.BaseBuyPrice[(int)raw] * ratio;
            return pmin;
        }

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
        /// ★ Formula §5.2-4 단일 통합 ZOPA-CR 시세: P_low = min(P_min, P_max), P_high = max(P_min, P_max),
        /// price = P_low + RawCR × (P_high − P_low). 0.5 올림 후 max(1, ·). 정상 구간과 역전(P_min &gt; P_max) 구간을 한 식이 처리한다.
        /// </summary>
        public static int Zopa(double pMin, double pMax, double cr)
        {
            double low = Math.Min(pMin, pMax);
            double high = Math.Max(pMin, pMax);
            return EngineMath.RoundPrice(low + EngineMath.Clamp01(cr) * (high - low));
        }

        /// <summary>
        /// 원재료 5종의 당일 시세를 구한다(ItemId 인덱스 int[], 원재료 칸만 값).
        /// supplyValue는 <see cref="MiningModel"/>이 구한 오늘의 Supply_value(= α × D × M_result)다.
        /// prevRawCR은 ItemId 인덱스 double[](전날 소화율, 원재료 칸만 읽음), prevProductPrice는 전일 완제품 시세(완제품 칸만 읽음).
        /// </summary>
        public static int[] Compute(SimulationParameters p, RecipeBook recipes, double supplyValue, double population,
            int[] prevProductPrice, double[] prevRawCR, double ePeg = 1.0)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));

            var pmax = GuildCeilings(p, recipes, prevProductPrice, ePeg);
            var pmin = AdventurerFloors(p, supplyValue, population, prevProductPrice);

            var prices = new int[ItemIds.Count];
            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                prices[i] = Zopa(pmin[i], pmax[i], prevRawCR[i]);
            }
            return prices;
        }
    }
}
