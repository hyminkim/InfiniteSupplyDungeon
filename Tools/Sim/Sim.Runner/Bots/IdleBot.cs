using InfiniteSupplyDungeon.Session;

namespace Sim.Runner.Bots
{
    /// <summary>아무것도 사지도 진열하지도 않는다. 과적이 생기면 비우기만 한다(기준선: 가만히 있으면 어떻게 되는가).</summary>
    public sealed class IdleBot : IBot
    {
        public string Name => "idle";

        public void Trade(GameSession session) => BotUtil.ClearOverflow(session);

        public void Settle(GameSession session) => BotUtil.ClearOverflow(session);
    }
}
