namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 재료 1개가 가공되면 어떤 완제품이 되는지 나타내는 값 하나.
    ///
    /// Domain 계층 — RecipeTable(Data, SO)의 순수 struct 변환본. Domain은 SO 대신 이 struct 배열을 받는다.
    /// </summary>
    public readonly struct CraftingRecipe
    {
        public readonly ItemId Material;
        public readonly ItemId Product;

        public CraftingRecipe(ItemId material, ItemId product)
        {
            Material = material;
            Product = product;
        }
    }
}
