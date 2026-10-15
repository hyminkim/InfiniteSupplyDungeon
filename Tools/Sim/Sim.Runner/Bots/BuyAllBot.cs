using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace Sim.Runner.Bots
{
    /// <summary>
    /// 길드 할당 전량을 살 수 있는 만큼 사고(ItemId 순서로 골드·창고 빈 자리가 닿는 데까지), 재료를 작업장에 넣을 수 있는 만큼 넣고,
    /// 가진 완제품을 매대 용량까지 전부 진열한다.
    /// 가격도 수요도 보지 않는 무지성 기준선이다. 초안 하나에 [Max]를 줄줄이 누르고 한 번에 확정한다(UI의 일괄 거래와 같다).
    /// </summary>
    public sealed class BuyAllBot : IBot
    {
        public string Name => "buyall";

        public void Trade(GameSession session)
        {
            // [Max]를 재료 순서로 누르면 앞 줄 비용이 뒤 줄 한도에서 빠진다 — 줄마다 골드를 순서대로 쓰는 것과 같다.
            foreach (var material in ShopCatalog.TradeMaterials)
                BotUtil.Require(session.SetBuyMax(material), "SetBuyMax");
            if (session.BuyDraft.TotalUnits > 0)
                BotUtil.Require(session.ConfirmBuy(), "ConfirmBuy");
            BotUtil.CraftAll(session);

            foreach (var product in ItemIds.Products)
                BotUtil.Require(session.SetDisplayMax(product), "SetDisplayMax");
            if (session.DisplayDraft.CanConfirm.Ok)
                BotUtil.Require(session.ConfirmDisplay(), "ConfirmDisplay");
            else
                session.ClearDisplay();

            BotUtil.ClearOverflow(session);
        }

        public void Settle(GameSession session) => BotUtil.ClearOverflow(session);
    }
}
