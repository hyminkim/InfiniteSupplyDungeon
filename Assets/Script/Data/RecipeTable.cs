using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>
    /// 레시피 1건. 재료 1 : 상품 1 고정(기획서 §2.1, 스크립트 구조 §④).
    /// 이 테이블이 재료→완제품 관계의 실제 소스다 — 가공 판정(ShopState.CraftOvernight)이 이 값을 그대로 쓴다.
    /// </summary>
    [Serializable]
    public class RecipeDefinition
    {
        public ItemId material;
        public ItemId product;
    }

    /// <summary>
    /// 재료→완제품 가공 레시피 테이블(재료 3종 전부, 1:1 고정).
    ///
    /// Data 계층 — Presentation이 직접 참조해도 되지만, Domain에는 이 SO 자체를 넘기지 않는다.
    /// App이 <c>RecipeTableConverter</c>로 struct 배열로 변환해 ShopState에 주입한다.
    /// </summary>
    [CreateAssetMenu(fileName = "RecipeTable", menuName = "InfiniteSupplyDungeon/Recipe Table")]
    public class RecipeTable : ScriptableObject
    {
        [SerializeField] List<RecipeDefinition> recipes = new();

        public RecipeDefinition Get(ItemId material)
        {
            foreach (var recipe in recipes)
            {
                if (recipe != null && recipe.material == material) return recipe;
            }
            throw new KeyNotFoundException($"RecipeTable에 {material} 레시피가 없다.");
        }

        public IReadOnlyList<RecipeDefinition> Recipes => recipes;

#if UNITY_EDITOR
        void OnValidate()
        {
            var seen = new HashSet<ItemId>();
            foreach (var recipe in recipes)
            {
                if (recipe == null) continue;

                if (!seen.Add(recipe.material))
                    Debug.LogWarning($"[RecipeTable] {recipe.material} 레시피가 중복 등록됐다.", this);

                if (!ItemIds.IsMaterial(recipe.material))
                    Debug.LogWarning($"[RecipeTable] {recipe.material}은(는) 재료가 아니다.", this);

                if (!ItemIds.IsProduct(recipe.product))
                    Debug.LogWarning($"[RecipeTable] {recipe.product}은(는) 완제품이 아니다.", this);
            }

            foreach (var material in ItemIds.Materials)
            {
                if (!seen.Contains(material))
                    Debug.LogWarning($"[RecipeTable] {material} 레시피가 빠졌다. (재료 전종 필요)", this);
            }
        }
#endif
    }
}
