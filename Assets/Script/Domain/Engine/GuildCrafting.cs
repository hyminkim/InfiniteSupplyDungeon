using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>길드 가공의 결과. 배열은 ItemId 인덱스다.</summary>
    public readonly struct GuildCraftingResult
    {
        /// <summary>길드 완제품 재고에 새로 입고되는 수량(완제품 칸).</summary>
        public readonly int[] Products;
        /// <summary>가공 후 길드 원재료 재고(원재료 칸) = 재고 − 가공에 쓴 양. 남은 원재료는 폐기하지 않고 그대로 보관한다.</summary>
        public readonly int[] RawLeftover;

        public GuildCraftingResult(int[] products, int[] rawLeftover)
        {
            Products = products;
            RawLeftover = rawLeftover;
        }
    }

    /// <summary>
    /// ⑧-1 길드 가공(경제 개편): 길드는 사들인 원재료(마석 제외)를 **목표 재고**까지만 가공해
    /// 같은 결산 단계에서 완제품 재고로 입고하고, 쓰고 남은 원재료는 길드 원재료 재고에 그대로 둔다(내일 이어서 가공).
    ///
    /// ★ Formula: need = max(0, target_j − stock_j), batches = min(⌊raw / InputCount⌋, ⌈need / OutputCount⌉),
    /// 산출 = ⌊batches × OutputCount × E^inflow_j⌋ (내림), 남은 원재료 = 재고 − batches × InputCount.
    /// 길드 공방은 용량 한도가 없다. 마석은 레시피가 없어 가공 대상이 아니다
    /// (매입 직후 전량 납품되어 재고도 없다). E^inflow는 <see cref="IEffectModifiers"/>로 읽는다.
    /// 정적 순수 계산이다 — 상태 클래스를 모른다.
    /// </summary>
    public static class GuildCrafting
    {
        public static GuildCraftingResult Craft(RecipeBook recipes, int[] guildRawStock, int[] guildProductStock, int[] targetStock, IEffectModifiers effects)
        {
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));
            effects = effects ?? NoEffects.Instance;

            var products = new int[ItemIds.Count];
            var leftover = new int[ItemIds.Count];     // 가공하고 남은 원재료(보관)

            foreach (var raw in ItemIds.Materials)
            {
                if (!recipes.HasRecipeFor(raw)) continue;

                int i = (int)raw;
                var r = recipes.OfMaterial(raw);
                int j = (int)r.Product;
                int stock = i < guildRawStock.Length ? Math.Max(0, guildRawStock[i]) : 0;
                int have = j < guildProductStock.Length ? Math.Max(0, guildProductStock[j]) : 0;
                int target = j < targetStock.Length ? Math.Max(0, targetStock[j]) : 0;
                int need = Math.Max(0, target - have);
                int batches = Math.Min(stock / r.InputCount, (int)Math.Ceiling(need / (double)r.OutputCount));
                double eInflow = EngineMath.NonNegative(effects.Inflow(r.Product));

                products[j] = EngineMath.FloorQty((double)batches * r.OutputCount * eInflow);
                leftover[i] = stock - batches * r.InputCount;
            }

            return new GuildCraftingResult(products, leftover);
        }
    }
}
