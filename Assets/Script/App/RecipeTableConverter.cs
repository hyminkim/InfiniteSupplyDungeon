using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// <see cref="RecipeTable"/>(Data, SO) → <see cref="RecipeBook"/>(Domain) 변환. 목록 순서를 그대로 지킨다(= 제작 순서).
    /// 재료/완제품 종류·투입량·산출량·중복 검사는 <see cref="CraftingRecipe"/>와 <see cref="RecipeBook"/> 생성자가 한다.
    ///
    /// App 계층 — Data와 Domain을 모두 보는 얇은 변환기.
    /// </summary>
    public static class RecipeTableConverter
    {
        public static RecipeBook ToRecipeBook(RecipeTable t)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));

            var recipes = new List<CraftingRecipe>(t.Recipes.Count);
            foreach (var r in t.Recipes)
            {
                if (r == null) throw new ArgumentException("RecipeTable에 빈 레시피 행이 있다.");
                recipes.Add(new CraftingRecipe(r.material, r.inputCount, r.product, r.outputCount));
            }
            return new RecipeBook(recipes);
        }
    }
}
