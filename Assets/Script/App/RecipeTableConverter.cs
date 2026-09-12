using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// RecipeTable(Data, SO)을 Domain이 받는 순수 struct 배열로 바꾼다.
    ///
    /// App 계층 — Data와 Domain을 둘 다 참조할 수 있는 유일한 지점(스크립트 구조 §④ 규칙).
    /// 드라이버가 게임 시작 시 이 변환을 거쳐 ShopState를 생성한다.
    /// </summary>
    public static class RecipeTableConverter
    {
        public static CraftingRecipe[] ToCraftingRecipes(this RecipeTable table)
        {
            var recipes = table.Recipes;
            var result = new CraftingRecipe[recipes.Count];
            for (int i = 0; i < recipes.Count; i++)
                result[i] = new CraftingRecipe(recipes[i].material, recipes[i].product);
            return result;
        }
    }
}
