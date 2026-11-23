using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 가중 충족률 배분(명세 v1.1 §5.3 길드 원재료 매입과 §5.6 모험가 구매가 같은 규칙을 쓴다).
    ///
    /// 품목 i의 비용 C_i와 가중치 w_i, 예산 B가 주어지면 충족률 f_i = min(1, λ · w_i)로 하되
    /// Σ C_i · f_i = B가 되도록 λ를 이분 탐색한다(좌변이 λ에 대해 단조 증가하므로 해가 하나). Σ C_i ≤ B이면 전부 f_i = 1이다.
    /// 수량은 f_i를 곱해 **내림**하고, <see cref="AllocateQuantities"/>가 내림 후 총지출이 예산을 넘지 않음을 보증한다.
    ///
    /// 이분 탐색은 고정 횟수(100회)라 같은 입력이면 항상 같은 결과가 나온다(결정성). 모든 배열은 같은 길이이며
    /// 호출자는 <see cref="ItemId"/> 인덱스로 맞춘 전체 길이 배열을 넘긴다(해당 없는 칸은 비용 0, 수량 0).
    /// Domain 계층 — 상태에 의존하지 않는다.
    /// </summary>
    public static class WeightedAllocation
    {
        const int Iterations = 100;

        /// <summary>
        /// 충족률 f_i를 구한다. 비용이 0 이하인 칸은 f = 1(지출이 없으므로 무해), 가중치가 0 이하인 칸은 예산이 부족할 때 f = 0이다.
        /// 예산이 0 이하이면 비용이 있는 칸은 전부 0이다.
        /// </summary>
        public static double[] Fractions(double[] cost, double[] weight, double budget)
        {
            if (cost == null) throw new ArgumentNullException(nameof(cost));
            if (weight == null) throw new ArgumentNullException(nameof(weight));
            if (cost.Length != weight.Length) throw new ArgumentException("비용과 가중치 배열의 길이가 같아야 한다.");

            int n = cost.Length;
            var f = new double[n];

            double total = 0;
            for (int i = 0; i < n; i++) if (cost[i] > 0) total += cost[i];

            // Σ C ≤ B: 전부 충족.
            if (total <= budget)
            {
                for (int i = 0; i < n; i++) f[i] = 1.0;
                return f;
            }

            double minWeight = double.PositiveInfinity;
            for (int i = 0; i < n; i++)
                if (cost[i] > 0 && weight[i] > 0 && weight[i] < minWeight) minWeight = weight[i];

            // 예산이 없거나 가중치가 양수인 칸이 없으면 비용 있는 칸은 0.
            if (budget <= 0 || double.IsPositiveInfinity(minWeight))
            {
                for (int i = 0; i < n; i++) f[i] = cost[i] > 0 ? 0.0 : 1.0;
                return f;
            }

            // λ ≥ 1/minWeight이면 가중치 양수 칸이 전부 1이 되므로 그 값이 탐색 상한이다.
            double hi = 1.0 / minWeight;
            double lambda;
            if (Spend(cost, weight, hi) <= budget)
            {
                lambda = hi; // 가중치 0인 칸 때문에 총합이 아직 예산 이하인 경우
            }
            else
            {
                double lo = 0;
                for (int it = 0; it < Iterations; it++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (Spend(cost, weight, mid) <= budget) lo = mid; else hi = mid;
                }
                lambda = lo; // 예산 이하 쪽 — 지출이 예산을 넘지 않는 방향으로 수렴한다.
            }

            for (int i = 0; i < n; i++)
                f[i] = cost[i] > 0 ? Math.Min(1.0, weight[i] > 0 ? lambda * weight[i] : 0.0) : 1.0;
            return f;
        }

        /// <summary>
        /// 수량 단위 배분. wanted_i(원하는 수량), unitPrice_i(단가), weight_i, budget으로 qty_i = ⌊wanted_i × f_i⌋를 구하되
        /// 총지출 Σ qty_i × unitPrice_i ≤ budget을 보증한다(C_i = wanted_i × unitPrice_i).
        ///
        /// 판단(명세 공백): 부동소수 오차로 정확히 정수여야 할 wanted × f가 4.9999999로 나와 한 개를 잃는 일을 막으려고 내림에 1e-9를
        /// 더하는데(<see cref="EngineMath.FloorEps"/>), 그 탓에 드물게 예산을 아주 조금 넘을 수 있어 마지막에 검산하고,
        /// 넘으면 가중치가 가장 낮은 품목부터 한 개씩 줄인다(§5.3·§5.6 "내림으로 총지출은 예산을 넘지 않는다"의 보증).
        /// </summary>
        public static int[] AllocateQuantities(int[] wanted, long[] unitPrice, double[] weight, long budget)
        {
            if (wanted == null) throw new ArgumentNullException(nameof(wanted));
            if (unitPrice == null) throw new ArgumentNullException(nameof(unitPrice));
            if (weight == null) throw new ArgumentNullException(nameof(weight));

            int n = wanted.Length;
            var cost = new double[n];
            for (int i = 0; i < n; i++) cost[i] = (double)Math.Max(0, wanted[i]) * unitPrice[i];

            var f = Fractions(cost, weight, budget);
            var qty = new int[n];
            for (int i = 0; i < n; i++)
            {
                int want = Math.Max(0, wanted[i]);
                qty[i] = Math.Min(want, EngineMath.FloorQty(want * f[i]));
            }

            long spent = 0;
            for (int i = 0; i < n; i++) spent += (long)qty[i] * unitPrice[i];

            while (spent > budget)
            {
                int pick = -1;
                for (int i = 0; i < n; i++)
                {
                    if (qty[i] <= 0 || unitPrice[i] <= 0) continue;
                    if (pick < 0 || weight[i] <= weight[pick]) pick = i; // 동률이면 뒤쪽 인덱스
                }
                if (pick < 0) break;
                qty[pick]--;
                spent -= unitPrice[pick];
            }
            return qty;
        }

        static double Spend(double[] cost, double[] weight, double lambda)
        {
            double sum = 0;
            for (int i = 0; i < cost.Length; i++)
            {
                if (cost[i] <= 0 || weight[i] <= 0) continue;
                sum += cost[i] * Math.Min(1.0, lambda * weight[i]);
            }
            return sum;
        }
    }
}
