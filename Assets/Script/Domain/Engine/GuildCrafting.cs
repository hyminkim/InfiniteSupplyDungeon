using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>길드 가공의 결과. 배열은 ItemId 인덱스다.</summary>
    public readonly struct GuildCraftingResult
    {
        /// <summary>길드 완제품 재고에 새로 입고되는 수량(완제품 칸).</summary>
        public readonly int[] Products;
        /// <summary>가공 후 길드 원재료 재고(원재료 칸). 투입 수가 모자라 못 가공한 나머지가 남는다.</summary>
        public readonly int[] RawLeftover;

        public GuildCraftingResult(int[] products, int[] rawLeftover)
        {
            Products = products;
            RawLeftover = rawLeftover;
        }
    }

    /// <summary>
    /// ⑧-1 길드 가공(명세 v1.1 §5.7-1): 길드는 쿼터로 사들인 원재료(마석 제외)를 당일 전량 가공해
    /// 같은 결산 단계에서 완제품 재고로 입고한다.
    ///
    /// ★ Formula: batches = ⌊raw / InputCount⌋, 산출 = ⌊batches × OutputCount × E^inflow_j⌋ (내림), 남은 원재료 = raw − batches × InputCount.
    /// 길드 공방은 용량 한도가 없다(명세가 한도를 규정하지 않음). 마석은 레시피가 없어 가공 대상이 아니다
    /// (③에서 매입 직후 전량 납품되어 재고도 없다). E^inflow는 <see cref="IEffectModifiers"/>로 읽는다.
    /// 정적 순수 계산이다 — 상태 클래스를 모른다.
    /// </summary>
    public static class GuildCrafting
    {
        public static GuildCraftingResult Craft(RecipeBook recipes, int[] guildRawStock, IEffectModifiers effects)
        {
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));
            effects = effects ?? NoEffects.Instance;

            var products = new int[ItemIds.Count];
            var leftover = new int[ItemIds.Count];
            Array.Copy(guildRawStock, leftover, Math.Min(guildRawStock.Length, leftover.Length));

            foreach (var raw in ItemIds.Materials)
            {
                if (!recipes.HasRecipeFor(raw)) continue;

                var r = recipes.OfMaterial(raw);
                int stock = Math.Max(0, leftover[(int)raw]);
                int batches = stock / r.InputCount;
                double eInflow = EngineMath.NonNegative(effects.Inflow(r.Product));

                products[(int)r.Product] = EngineMath.FloorQty((double)batches * r.OutputCount * eInflow);
                leftover[(int)raw] = stock - batches * r.InputCount;
            }

            return new GuildCraftingResult(products, leftover);
        }
    }
}
