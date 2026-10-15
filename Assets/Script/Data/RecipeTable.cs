using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>
    /// 레시피 1건: 재료 <see cref="inputCount"/>개 1회 가공 → 완제품 <see cref="outputCount"/>개(명세 v1.1 §4.2). 재료 하나에 완제품 하나가 1:1로 대응한다.
    /// </summary>
    [Serializable]
    public class RecipeDefinition
    {
        public ItemId material;
        [Tooltip("1회 가공에 드는 재료 수(1 이상).")]
        public int inputCount = 1;
        public ItemId product;
        [Tooltip("1회 가공으로 나오는 완제품 수(1 이상). 철검 1 / 갑옷 1 / 포션 2 / 식량 3.")]
        public int outputCount = 1;
    }

    /// <summary>
    /// 재료→완제품 가공 레시피 테이블(가공 재료 4종 전부, 1:1 고정; 마석은 레시피 없음). 기본 내용은 <see cref="RecipeBook.Default"/>와 같고
    /// 목록 순서가 곧 제작 순서(재료 자동 투입 순서)다.
    ///
    /// Data 계층 — Domain에는 이 SO 자체를 넘기지 않는다. App의 <c>RecipeTableConverter</c>가 <see cref="RecipeBook"/>으로
    /// 바꿔 <c>EconomySimulation</c>에 주입한다.
    /// </summary>
    [CreateAssetMenu(fileName = "RecipeTable", menuName = "InfiniteSupplyDungeon/Recipe Table")]
    public class RecipeTable : ScriptableObject
    {
        [SerializeField] List<RecipeDefinition> recipes = new()
        {
            new RecipeDefinition { material = ItemId.IronOre, inputCount = 2, product = ItemId.IronSword, outputCount = 1 },
            new RecipeDefinition { material = ItemId.Leather, inputCount = 3, product = ItemId.LeatherArmor, outputCount = 1 },
            new RecipeDefinition { material = ItemId.Herb, inputCount = 1, product = ItemId.Potion, outputCount = 2 },
            new RecipeDefinition { material = ItemId.Foodstuff, inputCount = 1, product = ItemId.Rations, outputCount = 3 },
        };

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

                if (recipe.inputCount < 1)
                    Debug.LogWarning($"[RecipeTable] {recipe.material} 레시피의 inputCount가 1 미만이다({recipe.inputCount}).", this);

                if (recipe.outputCount < 1)
                    Debug.LogWarning($"[RecipeTable] {recipe.material} 레시피의 outputCount가 1 미만이다({recipe.outputCount}).", this);
            }

            foreach (var material in ItemIds.Materials)
            {
                if (material == ItemId.ManaStone) continue; // 마석은 비가공 특수재 — 레시피가 없다.
                if (!seen.Contains(material))
                    Debug.LogWarning($"[RecipeTable] {material} 레시피가 빠졌다. (가공 재료 4종 필요)", this);
            }
        }
#endif
    }
}
