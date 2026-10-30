using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 플레이어 UI가 거래·정산 표로 보여 주는 품목 목록. 마석(<see cref="ItemId.ManaStone"/>)은 R&amp;D 연구비라서 플레이어가 직접 사들인다 —
    /// 그래서 매입 초안 줄과 결산 매입 표에도 마석이 들어간다(맨 마지막). 가공(제작) 대상은 레시피가 있는 4종뿐이다(<see cref="CraftMaterials"/>).
    /// </summary>
    public static class ShopCatalog
    {
        /// <summary>거래 탭·매입 초안·결산 매입 표의 원재료 5종. 철광석·가죽·약초·식재료 뒤에 마석이 맨 마지막이다.</summary>
        public static readonly System.Collections.Generic.IReadOnlyList<ItemId> TradeMaterials = System.Array.AsReadOnly(Build(true));

        /// <summary>레시피가 있어 가공할 수 있는 원재료 4종(<see cref="TradeMaterials"/>에서 마석을 뺀 것). 제작 탭과 가공 로직이 쓴다.</summary>
        public static readonly System.Collections.Generic.IReadOnlyList<ItemId> CraftMaterials = System.Array.AsReadOnly(Build(false));

        static ItemId[] Build(bool includeManaStone)
        {
            var list = new System.Collections.Generic.List<ItemId>();
            foreach (var material in ItemIds.Materials)
                if (material != ItemId.ManaStone) list.Add(material);
            if (includeManaStone) list.Add(ItemId.ManaStone); // 마석은 항상 마지막
            return list.ToArray();
        }
    }
}
