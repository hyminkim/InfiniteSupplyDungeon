using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 채굴 입고의 결과(§5.1 출력). 모든 배열은 <see cref="ItemId"/>를 인덱스로 쓰며 원재료 칸만 값이 있다.
    /// </summary>
    public readonly struct MiningResult
    {
        /// <summary>Supply_value — 일일 총 생산 재화 가치.</summary>
        public readonly double SupplyValue;
        /// <summary>Qty_total,i — 당일 채굴량. 플레이어에게 공개하지 않는다.</summary>
        public readonly int[] Total;
        /// <summary>Qty_avail,i = Total + Backlog — 모험가 전체 물량.</summary>
        public readonly int[] Avail;
        /// <summary>Qty_quota,i — 길드 선배정 쿼터.</summary>
        public readonly int[] Quota;
        /// <summary>Qty_market,i = Avail - Quota — 플레이어 상점 시장 공급 물량(AvailableRawSupply).</summary>
        public readonly int[] Market;

        public MiningResult(double supplyValue, int[] total, int[] avail, int[] quota, int[] market)
        {
            SupplyValue = supplyValue;
            Total = total;
            Avail = avail;
            Quota = quota;
            Market = market;
        }
    }

    /// <summary>
    /// ① 채굴 입고(명세 v1.1 §5.1): 전날 밤 원정 결과로 Supply_value를 산출하고, 5종 원재료 수량을 배분하고,
    /// 전날 이월분을 더해 길드 쿼터를 분리한다.
    ///
    /// 정적 순수 계산이다 — 상태 클래스를 모르고 입력 배열(ItemId 인덱스)과 파라미터만 받는다.
    /// 반올림·클램프(§5.1): Qty_total과 Qty_quota는 내림, Qty_market은 정수 뺄셈, 수량은 항상 0 이상(§6).
    /// 이 모델에는 E 훅이 둘 있다 — E^mine(채굴량)과 E^quota(쿼터 비율), <see cref="IEffectModifiers"/>로 읽는다.
    /// </summary>
    public static class MiningModel
    {
        /// <summary>
        /// ★ Formula §5.1-1: Supply_value = α × D × M_result. D는 원정을 수행한 당일 위험도(갱신 전 값)이며 §6에 따라 max(1, D).
        /// M_result는 <see cref="SimulationParameters.MiningMultiplierOf"/>(대성공 1.5 / 성공 0.4+0.6p / 실패 0.4).
        /// </summary>
        public static double SupplyValue(double danger, OutcomeGrade grade, double progress, SimulationParameters p)
            => SupplyValue(p.SupplyValueAlpha, danger, p.MiningMultiplierOf(grade, progress));

        /// <summary>
        /// 배율을 직접 받는 오버로드. 1일 차 특례(§2.3, §5.1-1)는 원정이 없으므로 배율을 1.0으로 둔다 — <see cref="Day1SupplyValue"/>.
        /// </summary>
        public static double SupplyValue(double alpha, double danger, double multiplier)
            => alpha * Math.Max(1.0, danger) * EngineMath.NonNegative(multiplier);

        /// <summary>1일 차 특례(§2.3): α × D0 × 1.0 = 20.0 × 250.0 = 5,000 G.</summary>
        public static double Day1SupplyValue(SimulationParameters p)
            => SupplyValue(p.SupplyValueAlpha, p.InitialDanger, 1.0);

        /// <summary>
        /// ★ Formula §5.1-2/3: 품목별 수량 산출과 길드 쿼터 분리.
        ///   Qty_total,i = ⌊Supply × Ratio_i / BasePrice_i × E^mine_i⌋
        ///   Qty_avail,i = Qty_total,i + Backlog_i
        ///   Qty_quota,i = min(Qty_avail,i, ⌊Qty_avail,i × GuildQuotaRatio × E^quota_i⌋)
        ///   Qty_market,i = Qty_avail,i - Qty_quota,i
        /// backlog는 <see cref="GuildPurchaseModel"/>이 남긴 미매입 이월분(ItemId 인덱스, null이면 0). effects가 null이면 효과 없음.
        /// 마석도 같은 식을 쓴다(5종 모두).
        /// </summary>
        public static MiningResult Compute(double supplyValue, SimulationParameters p, int[] backlog, IEffectModifiers effects)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            effects = effects ?? NoEffects.Instance;

            var total = new int[ItemIds.Count];
            var avail = new int[ItemIds.Count];
            var quota = new int[ItemIds.Count];
            var market = new int[ItemIds.Count];

            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                double eMine = EngineMath.NonNegative(effects.Mining(raw));
                double eQuota = EngineMath.NonNegative(effects.QuotaRatio(raw));

                total[i] = EngineMath.FloorQty(supplyValue * p.MaterialRatio[i] / p.BaseBuyPrice[i] * eMine);

                long carried = backlog == null ? 0 : Math.Max(0, backlog[i]);
                avail[i] = (int)Math.Min(int.MaxValue, total[i] + carried);

                // 쿼터는 전체 물량을 넘을 수 없다(§5.12: Qty_quota ≤ Qty_avail). 효과 배율이 2.0을 넘겨도 min이 막는다.
                quota[i] = Math.Min(avail[i], EngineMath.FloorQty(avail[i] * p.GuildQuotaRatio * eQuota));
                market[i] = avail[i] - quota[i];
            }

            return new MiningResult(supplyValue, total, avail, quota, market);
        }
    }
}
