using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 재료 InputCount개가 가공되면 완제품 1개가 되는 규칙 하나(기획서 §4.1-4).
    ///
    /// Domain 계층 — RecipeTable(Data, SO)의 순수 struct 변환본. Domain은 SO 대신 이 struct 배열을 받는다.
    /// </summary>
    public readonly struct CraftingRecipe
    {
        public readonly ItemId Material;
        /// <summary>완제품 1개에 드는 재료 수. 1 이상.</summary>
        public readonly int InputCount;
        public readonly ItemId Product;

        public CraftingRecipe(ItemId material, int inputCount, ItemId product)
        {
            if (!ItemIds.IsMaterial(material)) throw new ArgumentException($"{material}은(는) 재료가 아니다.", nameof(material));
            if (!ItemIds.IsProduct(product)) throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
            if (inputCount < 1) throw new ArgumentOutOfRangeException(nameof(inputCount), inputCount, "투입량은 1 이상이어야 한다.");

            Material = material;
            InputCount = inputCount;
            Product = product;
        }
    }

    /// <summary>
    /// 레시피 묶음. 재료 하나에 완제품 하나가 1:1로 대응한다(재료 4종 = 완제품 4종).
    /// 재료로도, 완제품으로도 찾을 수 있다.
    /// </summary>
    public sealed class RecipeBook
    {
        readonly CraftingRecipe?[] byMaterial = new CraftingRecipe?[ItemIds.Count];
        readonly CraftingRecipe?[] byProduct = new CraftingRecipe?[ItemIds.Count];
        readonly List<CraftingRecipe> all = new List<CraftingRecipe>();

        /// <summary>기획서 §4.1-4의 표(도메인_모델.md §1): 철광석 2→철검, 가죽 3→갑옷, 약초 1→포션, 식재료 1→식량.</summary>
        public static RecipeBook Default { get; } = new RecipeBook(new[]
        {
            new CraftingRecipe(ItemId.IronOre, 2, ItemId.IronSword),
            new CraftingRecipe(ItemId.Leather, 3, ItemId.LeatherArmor),
            new CraftingRecipe(ItemId.Herb, 1, ItemId.Potion),
            new CraftingRecipe(ItemId.Foodstuff, 1, ItemId.Rations),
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
    }
}
