using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>길드 쿼터 매입의 결과(§5.3 출력). 배열은 ItemId 인덱스, 원재료 칸만 값이 있다.</summary>
    public readonly struct GuildPurchaseResult
    {
        /// <summary>Qty_guild,i — 길드가 실제로 매입한 수량.</summary>
        public readonly int[] QtyGuild;
        /// <summary>Backlog_i(t+1) = Q_i − Qty_guild,i — 못 산 잔량. 내일 모험가 전체 물량에 합산된다.</summary>
        public readonly int[] Backlog;
        /// <summary>Σ Qty_guild,i × RawPrice_i. GuildGold에서 빠지고 같은 금액이 MarketCash로 들어간다.</summary>
        public readonly long Spend;
        /// <summary>마석 왕국 납품 수입 = ⌊MagicPeg × E^peg × Qty_guild,magic⌋. GuildGold에 더해진다(신규 통화 발행).</summary>
        public readonly long MagicDelivery;
        /// <summary>마석 매입 직후 전량 납품되므로 길드 재고에 남는 마석은 없다. 그 외 원재료는 길드 가공 대상(GuildCrafting)이다.</summary>
        public readonly int[] GuildRawIntake;

        public GuildPurchaseResult(int[] qtyGuild, int[] backlog, long spend, long magicDelivery, int[] guildRawIntake)
        {
            QtyGuild = qtyGuild;
            Backlog = backlog;
            Spend = spend;
            MagicDelivery = magicDelivery;
            GuildRawIntake = guildRawIntake;
        }

        /// <summary>길드 금고의 순변동 = −Spend + MagicDelivery.</summary>
        public long GuildGoldDelta => MagicDelivery - Spend;
    }

    /// <summary>
    /// ③ 길드 쿼터 매입·마석 왕국 납품·미매입분 이월(명세 v1.1 §5.3).
    ///
    /// 길드는 확정 시세로 쿼터 Q_i를 사며, 현금이 모자라면 시세가 아니라 **수량**이 줄어든다. 전날 모험가가 많이 사 간 완제품의
    /// 원료를 더 사도록 가중치 w_i = max(guildWeightFloor, ProductCR_j(t−1))로 가중 충족률 배분을 쓴다(<see cref="WeightedAllocation"/>).
    /// 마석은 왕국이 고정가로 전량 매입하므로 w_magic = 1. Qty_guild = ⌊Q × f⌋ (내림, 총지출 ≤ GuildGold 보증).
    ///
    /// 판단(명세 공백): 예산은 시작 시점의 GuildGold만이다 — 같은 날 마석 납품 수입은 ③ 안에서 다시 쓰지 않는다
    /// (명세의 λ 식이 GuildGold를 예산으로 적었고 납품은 '매입 직후' 정산이므로 순서상 뒤다).
    /// 정적 순수 계산이다 — 상태 클래스를 모르고 ItemId 인덱스 배열만 받는다.
    /// </summary>
    public static class GuildPurchaseModel
    {
        /// <summary>
        /// ★ Formula §5.3-1 가중치: 일반 원재료 w_i = max(GuildWeightFloor, ProductCR(해당 원재료로 만드는 완제품)), 마석 w = 1.
        /// prevProductCR은 ItemId 인덱스(완제품 칸)다. 반환은 ItemId 인덱스 double[](원재료 칸만 값).
        /// </summary>
        public static double[] Weights(SimulationParameters p, RecipeBook recipes, double[] prevProductCR)
        {
            var w = new double[ItemIds.Count];
            foreach (var raw in ItemIds.Materials)
            {
                w[(int)raw] = recipes.HasRecipeFor(raw)
                    ? Math.Max(p.GuildWeightFloor, prevProductCR[(int)recipes.ProductOf(raw)])
                    : 1.0;
            }
            return w;
        }

        /// <summary>
        /// 쿼터 매입을 실행한다. quota는 Qty_quota,i(§5.1), rawPrice는 오늘 확정 시세(§5.2), guildGold는 현재 금고.
        /// ePeg는 마석 환전가 효과 배율(이번 빌드엔 1.0).
        /// </summary>
        public static GuildPurchaseResult Purchase(SimulationParameters p, RecipeBook recipes, int[] quota, int[] rawPrice,
            long guildGold, double[] prevProductCR, double ePeg = 1.0)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));

            var weights = Weights(p, recipes, prevProductCR);
            var unitPrice = new long[ItemIds.Count];
            var wanted = new int[ItemIds.Count];
            foreach (var raw in ItemIds.Materials)
            {
                unitPrice[(int)raw] = Math.Max(1, rawPrice[(int)raw]);
                wanted[(int)raw] = Math.Max(0, quota[(int)raw]);
            }

            var qtyGuild = WeightedAllocation.AllocateQuantities(wanted, unitPrice, weights, Math.Max(0, guildGold));

            var backlog = new int[ItemIds.Count];
            var intake = new int[ItemIds.Count];
            long spend = 0;
            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                backlog[i] = wanted[i] - qtyGuild[i];
                spend += qtyGuild[i] * unitPrice[i];
                if (recipes.HasRecipeFor(raw)) intake[i] = qtyGuild[i];
            }

            long magicDelivery = (long)Math.Floor(p.MagicPegValue * EngineMath.NonNegative(ePeg) * qtyGuild[(int)ItemId.ManaStone] + 1e-9);
            return new GuildPurchaseResult(qtyGuild, backlog, spend, magicDelivery, intake);
        }
    }
}
