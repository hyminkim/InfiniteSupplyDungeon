using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>품목 하나와 수량. 습격 손실 같은 "품목별 숫자" 목록의 한 줄.</summary>
    public readonly struct ItemAmount
    {
        public ItemId Item { get; }
        public int Quantity { get; }

        public ItemAmount(ItemId item, int quantity)
        {
            Item = item;
            Quantity = quantity;
        }
    }
}
