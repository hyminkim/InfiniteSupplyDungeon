using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>길드 원재료 매입의 결과(§5.3 출력). 배열은 ItemId 인덱스, 원재료 칸만 값이 있다.</summary>
    public readonly struct GuildPurchaseResult
    {
        /// <summary>Qty_guild,i — 길드가 실제로 매입한 수량.</summary>
        public readonly int[] QtyGuild;
        /// <summary>Backlog_i(t+1) = 남은 물량_i − Qty_guild,i — 안 산(못 산) 잔량. 모험가에게 돌아가 내일 시장 물량에 합산된다.</summary>
        public readonly int[] Backlog;
        /// <summary>Σ Qty_guild,i × RawPrice_i(마석 포함). GuildGold에서 빠지고 같은 금액이 MarketCash로 들어간다.</summary>
        public readonly long Spend;
        /// <summary>마석 왕국 납품 수입 = Qty_guild,magic × 마석 시세. GuildGold에 더해진다(신규 통화 발행). 마석 매입 대금과 같은 금액이라 길드 금고엔 순변동이 없다.</summary>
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
    /// ⑦-1 길드 원재료 매입·마석 왕국 납품·미매입분 이월(경제 개편: 필요량 기반).
    ///
    /// 길드는 영업(⑦) 뒤에 플레이어가 사고 남은 시장 물량(leftover_i)에서 **필요한 만큼만** 산다. 레시피 원재료 i의 구매량 상한은
    /// wanted_i = min(leftover_i, need_i)(need_i는 목표 재고를 채우는 데 모자란 원료량, 호출자가 계산)이고, 예산이 모자라면 시세가 아니라
    /// **수량**이 줄어든다. 전날 모험가가 많이 사 간 완제품의 원료를 더 사도록 가중치 w_i = max(guildWeightFloor, ProductCR_j(t−1))로
    /// 가중 충족률 배분을 쓴다(<see cref="WeightedAllocation"/>, Qty = ⌊Q × f⌋ 내림이라 총지출 ≤ 예산).
    ///
    /// 마석은 예산과 무관하게 남은 전량을 산다 — 모험가에게 시세 × 수량을 내고 왕국에서 같은 금액을 바로 받으므로 금고에는 순변동이 없다(예산 중립).
    /// 안 산 물량은 Backlog로 모험가에게 돌아가 내일 시장 물량에 다시 들어간다(<see cref="MiningModel"/>).
    /// 판단: 예산은 호출 시점의 길드 가용 금고(오늘 완제품 판매 수입 포함)다. 레시피 원재료 지출은 예산을 넘지 않는다.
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
        /// 원재료 매입을 실행한다. leftover는 플레이어가 사고 남은 시장 물량(원재료 칸), rawPrice는 오늘 확정 시세,
        /// guildBudget은 레시피 원재료에 쓸 수 있는 예산, need는 원재료별 필요량(레시피 원재료 칸만 읽음, 마석은 읽지 않는다).
        /// </summary>
        public static GuildPurchaseResult Purchase(SimulationParameters p, RecipeBook recipes, int[] leftover, int[] rawPrice,
            long guildBudget, int[] need, double[] prevProductCR)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));

            var weights = Weights(p, recipes, prevProductCR);
            var unitPrice = new long[ItemIds.Count];
            var avail = new int[ItemIds.Count];
            var wanted = new int[ItemIds.Count];
            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                unitPrice[i] = Math.Max(1, rawPrice[i]);
                avail[i] = Math.Max(0, leftover[i]);
                // 마석은 예산 배분에서 뺀다(전량 매입, 아래에서 따로 처리).
                wanted[i] = recipes.HasRecipeFor(raw) ? Math.Min(avail[i], Math.Max(0, need[i])) : 0;
            }

            var qtyGuild = WeightedAllocation.AllocateQuantities(wanted, unitPrice, weights, Math.Max(0, guildBudget));
            qtyGuild[(int)ItemId.ManaStone] = avail[(int)ItemId.ManaStone];

            var backlog = new int[ItemIds.Count];
            var intake = new int[ItemIds.Count];
            long spend = 0;
            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                backlog[i] = avail[i] - qtyGuild[i];
                spend += qtyGuild[i] * unitPrice[i];
                if (recipes.HasRecipeFor(raw)) intake[i] = qtyGuild[i];
            }

            long magicDelivery = qtyGuild[(int)ItemId.ManaStone] * unitPrice[(int)ItemId.ManaStone];
            return new GuildPurchaseResult(qtyGuild, backlog, spend, magicDelivery, intake);
        }
    }
}
