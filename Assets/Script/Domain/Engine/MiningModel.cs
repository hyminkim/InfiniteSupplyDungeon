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
        /// <summary>Qty_market,i = Avail — 플레이어 상점 시장 공급 물량(AvailableRawSupply). 쿼터 폐지로 전량이 먼저 시장에 나온다.</summary>
        public readonly int[] Market;

        public MiningResult(double supplyValue, int[] total, int[] avail, int[] market)
        {
            SupplyValue = supplyValue;
            Total = total;
            Avail = avail;
            Market = market;
        }
    }

    /// <summary>
    /// ① 채굴 입고(명세 v1.1 §5.1): 전날 밤 원정 결과로 Supply_value를 산출하고, 5종 원재료 수량을 배분하고,
    /// 전날 이월분(길드가 못 산 원재료)을 더해 전량을 시장에 내놓는다.
    ///
    /// 정적 순수 계산이다 — 상태 클래스를 모르고 입력 배열(ItemId 인덱스)과 파라미터만 받는다.
    /// 반올림·클램프(§5.1): Qty_total은 내림, 수량은 항상 0 이상(§6).
    /// E 훅은 E^mine(채굴량) 하나다 — <see cref="IEffectModifiers"/>로 읽는다. 길드는 선배정 없이
    /// 플레이어가 사고 남은 물량만 영업 후에 산다(<see cref="GuildPurchaseModel"/>).
    /// </summary>
    public static class MiningModel
    {
        /// <summary>
        /// ★ Formula §5.1-1: Supply_value = α × D. D는 원정을 수행한 당일 위험도(갱신 전 값)이며 §6에 따라 max(1, D).
        /// 원정 결과(대성공/성공/실패)에 따른 배율은 없다.
        /// </summary>
        public static double SupplyValue(double danger, SimulationParameters p)
            => SupplyValue(p.SupplyValueAlpha, danger);

        /// <summary>α와 D를 직접 받는 오버로드. 1일 차 특례(§2.3)도 같은 식에 D0를 넣는다 — <see cref="Day1SupplyValue"/>.</summary>
        public static double SupplyValue(double alpha, double danger)
            => alpha * Math.Max(1.0, danger);

        /// <summary>1일 차 특례(§2.3): α × D0 = 20.0 × 250.0 = 5,000 G.</summary>
        public static double Day1SupplyValue(SimulationParameters p)
            => SupplyValue(p.SupplyValueAlpha, p.InitialDanger);

        /// <summary>
        /// ★ Formula §5.1-2/3: 품목별 수량 산출(쿼터 분리 없음).
        ///   Qty_total,i = ⌊Supply × Ratio_i / BasePrice_i × E^mine_i⌋
        ///   Qty_avail,i = Qty_total,i + Backlog_i
        ///   Qty_market,i = Qty_avail,i
        /// backlog는 <see cref="GuildPurchaseModel"/>이 남긴 "어제 길드가 못 산 원재료"(ItemId 인덱스, null이면 0) — 오늘 시장에 다시 나온다. effects가 null이면 효과 없음.
        /// 마석도 같은 식을 쓴다(5종 모두).
        /// ★ Formula 노르마 §4(대성공 다음 날 아침, clearBonus가 true일 때): Qty_total,i += ⌊Qty_total,i × <see cref="DungeonModel.ClearBonusRate"/>⌋
        /// (마석은 비율이 ClearBonusManaShare배). 추가분은 Total에 들어가므로 Avail·Market에 포함되고, 안 팔리면 길드 이월 경로를 그대로 탄다.
        /// </summary>
        public static MiningResult Compute(double supplyValue, SimulationParameters p, int[] backlog, IEffectModifiers effects, bool clearBonus = false)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            effects = effects ?? NoEffects.Instance;

            var total = new int[ItemIds.Count];
            var avail = new int[ItemIds.Count];
            var market = new int[ItemIds.Count];

            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                double eMine = EngineMath.NonNegative(effects.Mining(raw));

                total[i] = EngineMath.FloorQty(supplyValue * p.MaterialRatio[i] / p.BaseBuyPrice[i] * eMine);
                if (clearBonus)
                    total[i] = (int)Math.Min(int.MaxValue, (long)total[i] + EngineMath.FloorQty(total[i] * DungeonModel.ClearBonusRate(p, raw)));

                long carried = backlog == null ? 0 : Math.Max(0, backlog[i]);
                avail[i] = (int)Math.Min(int.MaxValue, total[i] + carried);

                market[i] = avail[i];
            }

            return new MiningResult(supplyValue, total, avail, market);
        }
    }
}
