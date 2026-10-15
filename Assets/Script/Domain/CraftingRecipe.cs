using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 재료 InputCount개를 1회(배치) 가공하면 완제품 OutputCount개가 나오는 규칙 하나(명세 v1.1 §4.2-2: RawRequirement / ProductOutput).
    ///
    /// Domain 계층 — RecipeTable(Data, SO)의 순수 struct 변환본. Domain은 SO 대신 이 struct 배열을 받는다.
    /// </summary>
    public readonly struct CraftingRecipe
    {
        public readonly ItemId Material;
        /// <summary>완제품 1개에 드는 재료 수. 1 이상.</summary>
        public readonly int InputCount;
        public readonly ItemId Product;
        /// <summary>1회 가공(배치)으로 나오는 완제품 수. 1 이상. 철검 1 / 갑옷 1 / 포션 2 / 식량 3(명세 §4.2).</summary>
        public readonly int OutputCount;

        /// <summary>산출 1개짜리 레시피(옛 호출부 호환용).</summary>
        public CraftingRecipe(ItemId material, int inputCount, ItemId product) : this(material, inputCount, product, 1)
        {
        }

        public CraftingRecipe(ItemId material, int inputCount, ItemId product, int outputCount)
        {
            if (!ItemIds.IsMaterial(material)) throw new ArgumentException($"{material}은(는) 재료가 아니다.", nameof(material));
            if (!ItemIds.IsProduct(product)) throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
            if (inputCount < 1) throw new ArgumentOutOfRangeException(nameof(inputCount), inputCount, "투입량은 1 이상이어야 한다.");

            if (outputCount < 1) throw new ArgumentOutOfRangeException(nameof(outputCount), outputCount, "산출량은 1 이상이어야 한다.");

            Material = material;
            InputCount = inputCount;
            Product = product;
            OutputCount = outputCount;
        }
    }

    /// <summary>
    /// 레시피 묶음. 가공 가능한 재료 4종 = 완제품 4종이 1:1로 대응하고, 마석(ManaStone)은 레시피가 없다(명세 §4.1-4, 비가공 특수재).
    /// 재료로도, 완제품으로도 찾을 수 있다.
    /// </summary>
    public sealed class RecipeBook
    {
        readonly CraftingRecipe?[] byMaterial = new CraftingRecipe?[ItemIds.Count];
        readonly CraftingRecipe?[] byProduct = new CraftingRecipe?[ItemIds.Count];
        readonly List<CraftingRecipe> all = new List<CraftingRecipe>();

        /// <summary>명세 v1.1 §4.2 표: 철광석 2→철검 1, 가죽 3→갑옷 1, 약초 1→포션 2, 고기(Foodstuff) 1→식량 3. 마석은 없다.</summary>
        public static RecipeBook Default { get; } = new RecipeBook(new[]
        {
            new CraftingRecipe(ItemId.IronOre, 2, ItemId.IronSword, 1),
            new CraftingRecipe(ItemId.Leather, 3, ItemId.LeatherArmor, 1),
            new CraftingRecipe(ItemId.Herb, 1, ItemId.Potion, 2),
            new CraftingRecipe(ItemId.Foodstuff, 1, ItemId.Rations, 3),
        });

        public RecipeBook(IEnumerable<CraftingRecipe> recipes)
        {
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));

            foreach (var r in recipes)
            {
                if (byMaterial[(int)r.Material].HasValue)
                    throw new ArgumentException($"재료 {r.Material}의 레시피가 둘 이상이다.", nameof(recipes));
                if (byProduct[(int)r.Product].HasValue)
                    throw new ArgumentException($"완제품 {r.Product}의 레시피가 둘 이상이다.", nameof(recipes));

                byMaterial[(int)r.Material] = r;
                byProduct[(int)r.Product] = r;
                all.Add(r);
            }
        }

        /// <summary>등록 순서대로의 레시피. 제작 순서(=재료 자동 투입 순서)의 기준이다.</summary>
        public IReadOnlyList<CraftingRecipe> Recipes => all;

        public bool HasRecipeFor(ItemId material) => ItemIds.IsMaterial(material) && byMaterial[(int)material].HasValue;

        public CraftingRecipe OfMaterial(ItemId material)
        {
            if (!ItemIds.IsMaterial(material) || !byMaterial[(int)material].HasValue)
                throw new ArgumentException($"{material}의 레시피가 없다.", nameof(material));
            return byMaterial[(int)material].Value;
        }

        public CraftingRecipe OfProduct(ItemId product)
        {
            if (!ItemIds.IsProduct(product) || !byProduct[(int)product].HasValue)
                throw new ArgumentException($"{product}의 레시피가 없다.", nameof(product));
            return byProduct[(int)product].Value;
        }

        public ItemId ProductOf(ItemId material) => OfMaterial(material).Product;
        public ItemId MaterialOf(ItemId product) => OfProduct(product).Material;
        public int InputCountOf(ItemId material) => OfMaterial(material).InputCount;
        public int OutputCountOf(ItemId material) => OfMaterial(material).OutputCount;
    }
}
