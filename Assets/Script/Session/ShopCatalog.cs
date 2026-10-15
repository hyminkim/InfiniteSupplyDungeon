using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 플레이어 UI가 거래·가공 카드로 보여 주는 품목 목록. 마석(<see cref="ItemId.ManaStone"/>)은 도메인의 원재료지만
    /// 거래 탭에서는 숨긴다(v1.1 구현계획 §2: 마석 카드는 숨기고 시세 공시에서만 보여 준다). 그래서 매입 초안·가공 초안 줄과
    /// 결산 매입 표는 이 4종만 담는다. 세션은 마석 매입 명령 자체는 막지 않는다(도메인이 지원하므로) — UI만 막는다.
    /// </summary>
    public static class ShopCatalog
    {
        /// <summary>거래·가공 탭에 보이는 원재료 4종(철광석·가죽·약초·식재료). <see cref="ItemIds.Materials"/>에서 마석을 뺀 것.</summary>
        public static readonly System.Collections.Generic.IReadOnlyList<ItemId> TradeMaterials = System.Array.AsReadOnly(Build());

        static ItemId[] Build()
        {
            var list = new System.Collections.Generic.List<ItemId>();
            foreach (var material in ItemIds.Materials)
                if (material != ItemId.ManaStone) list.Add(material);
            return list.ToArray();
        }
    }
}
