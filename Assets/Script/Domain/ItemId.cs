using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 취급 품목. 재료 5종(마석 포함) + 완제품 4종(도메인_모델.md §1).
    /// 재료:상품 짝과 투입량은 여기 없다 — <see cref="RecipeBook"/>의 몫이다.
    ///
    /// Domain 계층 — 창고 배열의 인덱스이자 재료/완제품 판정의 기준이므로 도메인의 핵심 어휘다.
    /// (Data에 두면 Domain이 ScriptableObject 계층에 전이 의존하게 되어 "Domain 폴더만 떼어내
    ///  콘솔 프로젝트에서 컴파일된다"는 합격 기준이 깨진다. — 스크립트_구조.md §③)
    ///
    /// ⚠️ **이 enum은 append-only다.** 정수값이 세 가지를 동시에 짊어지고 있다:
    ///   ① 재고 배열의 인덱스   ② 재료/완제품 판정   ③ ItemTable.asset에 직렬화된 값
    /// 중간에 끼워 넣으면 뒤의 번호가 전부 밀려 **저장된 에셋이 조용히 재매핑된다**
    /// (예: IronSword 3 → 새 품목). 컴파일 에러도 OnValidate 경고도 뜨지 않는다.
    /// **새 품목은 반드시 끝에 추가하고 <see cref="ItemIds.Materials"/> 또는
    /// <see cref="ItemIds.Products"/> 에도 등록한다.**
    /// </summary>
    public enum ItemId
    {
        // 재료
        IronOre = 0,      // 철광석
        Leather = 1,      // 가죽
        Herb = 2,         // 약초

        // 완제품
        IronSword = 3,    // 철검
        LeatherArmor = 4, // 가죽 갑옷 (기획서의 "철 갑옷")
        Potion = 5,       // 체력 포션

        // 후속 추가(기획서 §4.1-4의 식량/보급품 축)
        Foodstuff = 6,    // 식재료 (재료)
        Rations = 7,      // 보급 식량 (완제품)

        // v1.1(명세 §4.1) 원재료 5종째. 비가공 특수재 — 레시피가 없다(왕국 납품·R&D 전용).
        ManaStone = 8,    // 마석 (재료)
    }

    /// <summary>완제품 분류. 모험가 구매 티어와 전투력 계산이 이 분류로 갈린다.</summary>
    public enum ProductCategory
    {
        Weapon,
        Armor,
        Potion,
        Rations,
    }

    public static class ItemIds
    {
        /// <summary>
        /// 재료 목록. 새 재료는 여기에 등록해야 <see cref="IsMaterial"/>이 인식한다.
        /// Foodstuff는 명세 v1.1의 '고기'다. 마석(ManaStone)은 enum 번호 순서대로 맨 끝에 등록한다.
        /// </summary>
        public static readonly ItemId[] Materials = { ItemId.IronOre, ItemId.Leather, ItemId.Herb, ItemId.Foodstuff, ItemId.ManaStone };

        /// <summary>완제품 목록. 새 완제품은 여기에 등록해야 <see cref="IsProduct"/>가 인식한다.</summary>
        public static readonly ItemId[] Products = { ItemId.IronSword, ItemId.LeatherArmor, ItemId.Potion, ItemId.Rations };

        /// <summary>enum에서 파생된다. 품목을 추가해도 이 값을 손댈 필요가 없다.</summary>
        public static readonly int Count = Enum.GetValues(typeof(ItemId)).Length;

        // 위치(정수값) 비교 대신 등록 여부로 판정한다. 그래야 enum 번호와 분류가 독립적으로 움직인다.
        static readonly bool[] materialLookup;
        static readonly bool[] productLookup;

        static ItemIds()
        {
            materialLookup = new bool[Count];
            productLookup = new bool[Count];

            foreach (var id in Materials) materialLookup[(int)id] = true;
            foreach (var id in Products) productLookup[(int)id] = true;
        }

        public static bool IsMaterial(ItemId id) => materialLookup[(int)id];
        public static bool IsProduct(ItemId id) => productLookup[(int)id];

        /// <summary>완제품의 분류. 재료를 넘기면 ArgumentException.</summary>
        public static ProductCategory CategoryOf(ItemId product)
        {
            switch (product)
            {
                case ItemId.IronSword: return ProductCategory.Weapon;
                case ItemId.LeatherArmor: return ProductCategory.Armor;
                case ItemId.Potion: return ProductCategory.Potion;
                case ItemId.Rations: return ProductCategory.Rations;
                default: throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
            }
        }
    }
}
