using System;

/// <summary>
/// 취급 품목. 재료 3종 + 완제품 3종.
/// 재료 1 : 상품 1 고정(기획서 §2.1)이므로 재료와 완제품의 순서를 짝이 맞게 늘어놓는다.
/// (IronOre ↔ IronSword, Leather ↔ LeatherArmor, Herb ↔ Potion)
/// </summary>
public enum ItemId
{
    // 재료
    IronOre = 0,      // 철광석
    Leather = 1,      // 가죽
    Herb = 2,         // 약초

    // 완제품
    IronSword = 3,    // 철검
    LeatherArmor = 4, // 가죽 갑옷
    Potion = 5,       // 체력 포션
}

public static class ItemIds
{
    public const int Count = 6;
    public const int MaterialCount = 3;

    public static readonly ItemId[] Materials = { ItemId.IronOre, ItemId.Leather, ItemId.Herb };
    public static readonly ItemId[] Products = { ItemId.IronSword, ItemId.LeatherArmor, ItemId.Potion };

    public static bool IsMaterial(ItemId id) => (int)id < MaterialCount;
    public static bool IsProduct(ItemId id) => (int)id >= MaterialCount;

    /// <summary>재료를 하룻밤 가공했을 때 나오는 완제품.</summary>
    public static ItemId CraftedInto(ItemId material)
    {
        if (!IsMaterial(material))
            throw new ArgumentException($"{material}은(는) 재료가 아니다.", nameof(material));
        return (ItemId)((int)material + MaterialCount);
    }

    /// <summary>완제품을 만드는 데 쓰이는 재료.</summary>
    public static ItemId MaterialOf(ItemId product)
    {
        if (!IsProduct(product))
            throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
        return (ItemId)((int)product - MaterialCount);
    }
}
