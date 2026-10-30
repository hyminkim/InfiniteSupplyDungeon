using System;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace Sim.Runner.Bots
{
    /// <summary>
    /// 플레이어 봇. 사람 UI와 똑같이 <see cref="GameSession"/>만으로 움직인다(스냅샷 읽기 + 초안/확정 명령) — 봇이 쓰는 정보는
    /// 플레이어에게 보이는 정보뿐이다. 하루에 두 번 움직인다: 거래 단계(ShopOps: 사고 작업장에 넣고 진열하고 과적을 비운다)와
    /// 정산 단계(Settlement: 영업 중 제작으로 생긴 과적을 비운다). 확장은 ShopOps 전용이라 Trade에서만 한다. 각 메서드가 끝나면 창고 과적이 0이어야 다음 단계로 넘어갈 수 있다.
    /// </summary>
    public interface IBot
    {
        string Name { get; }
        void Trade(GameSession session);
        void Settle(GameSession session);
    }

    /// <summary>봇 공용 도구.</summary>
    public static class BotUtil
    {
        static readonly ItemId[] AllItems = (ItemId[])Enum.GetValues(typeof(ItemId));

        /// <summary>
        /// 창고 과적이 풀릴 때까지 가치가 가장 낮은 품목부터(시세 가격 기준, 동률이면 ItemId가 낮은 쪽) 버린다.
        /// 정확히 초과분만큼만 버린다.
        /// </summary>
        public static void ClearOverflow(GameSession session)
        {
            int guard = ItemIds.Count + 1;
            while (session.Shop.Warehouse.Overflow > 0 && guard-- > 0)
            {
                var shop = session.Shop;
                var quote = session.Quote;

                bool found = false;
                ItemId lowest = default;
                int lowestPrice = int.MaxValue;
                foreach (var item in AllItems) // ItemId 순서: 동률이면 낮은 ItemId가 먼저 잡힌다.
                {
                    if (shop.ItemOf(item).InWarehouse <= 0) continue;
                    int price = quote.RowOf(item).Price;
                    if (!found || price < lowestPrice)
                    {
                        found = true;
                        lowest = item;
                        lowestPrice = price;
                    }
                }
                if (!found) break;

                int qty = Math.Min(shop.Warehouse.Overflow, shop.ItemOf(lowest).InWarehouse);
                Require(session.Discard(lowest, qty), "Discard");
            }

            if (session.Shop.Warehouse.Overflow > 0)
                throw new InvalidOperationException("The bot could not clear the warehouse overflow.");
        }

        /// <summary>
        /// 창고의 재료를 작업장에 넣을 수 있는 만큼 전부 넣는다(재료 순서로 [Max] → 합계가 0보다 클 때만 확정).
        /// 반환: 작업장 자리가 모자라 창고에 투입 수량 이상의 재료가 남았는가("작업장이 제한 요인이었는가").
        /// </summary>
        public static bool CraftAll(GameSession session)
        {
            foreach (var material in ShopCatalog.CraftMaterials)
                Require(session.SetCraftMax(material), "SetCraftMax");

            var draft = session.CraftDraft;
            int total = 0;
            foreach (var line in draft.Lines) total += line.Quantity;
            if (total > 0) Require(session.ConfirmCraft(), "ConfirmCraft");
            else session.ClearCraft();

            bool limited = false;
            foreach (var line in session.CraftDraft.Lines)
                if (line.MaxQuantity == 0 && line.InWarehouse >= line.InputCount) limited = true;
            return limited;
        }

        /// <summary>진열 목표를 정하고 바로 확정한다. 목표가 최대값에 잘려 다른 값이 되거나 확정이 거절되면 초안을 버리고 false.</summary>
        public static bool TryDisplay(GameSession session, ItemId product, int target)
        {
            if (!session.SetDisplay(product, target).Ok) return false;
            if (session.DisplayDraft.LineOf(product).Target != target)
            {
                session.ClearDisplay();
                return false;
            }
            if (session.ConfirmDisplay().Ok) return true;
            session.ClearDisplay();
            return false;
        }

        /// <summary>실패하면 버그다 — 봇은 세션이 열어 준 단계에서만 명령을 부른다.</summary>
        public static void Require(CommandResult result, string command)
        {
            if (!result.Ok) throw new InvalidOperationException($"{command} was rejected: {result.Error}");
        }
    }
}
