namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 효과 대상. 품목이면 <see cref="Scope"/> = Item 이고 <see cref="Item"/>이 의미를 가진다.
    /// 품목이 아니면(원정/던전/모험가/길드) <see cref="Scope"/>만 본다. 마석은 ItemId.ManaStone이라 품목 대상이다.
    /// </summary>
    public readonly struct EffectTarget
    {
        public EffectScope Scope { get; }
        public ItemId Item { get; }

        EffectTarget(EffectScope scope, ItemId item) { Scope = scope; Item = item; }

        public static EffectTarget OfItem(ItemId item) => new EffectTarget(EffectScope.Item, item);
        public static EffectTarget OfScope(EffectScope scope) => new EffectTarget(scope, default);

        public bool IsItem => Scope == EffectScope.Item;

        public override string ToString() => IsItem ? Item.ToString() : Scope.ToString();
    }
}
