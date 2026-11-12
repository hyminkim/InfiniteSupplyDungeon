using System;
using System.Collections.Generic;
using System.Globalization;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace Sim.Runner.Bots
{
    /// <summary>시뮬레이터와 기록이 어긋난 첫 지점.</summary>
    public sealed class ReplayDivergence
    {
        public int Day;
        public string Phase, Field, Expected, Actual;
    }

    /// <summary>
    /// 기록된 실제 플레이(<see cref="PlaySessionLog"/>)를 그대로 다시 실행하는 봇. 아침/정산 값을 기록과 대조하고(기록기와 같은 출처),
    /// 기록된 확정 명령을 로그 순서대로 같은 GameSession 명령으로 되풀이한다. 처음 어긋난 지점만 <see cref="First"/>에 남기고
    /// 그 뒤로는 아무것도 하지 않는다(러너가 First를 보고 루프를 멈춘다).
    /// </summary>
    public sealed class ReplayBot : IBot
    {
        readonly Dictionary<int, PlayerDay> byDay = new Dictionary<int, PlayerDay>();

        public string Name => "replay";
        public ReplayDivergence First { get; private set; }
        /// <summary>대조한 필드 수(어긋남 포함).</summary>
        public int Compared { get; private set; }

        public ReplayBot(PlaySessionLog log)
        {
            if (log == null) throw new ArgumentNullException(nameof(log));
            foreach (var d in log.Days) byDay[d.Day] = d;
        }

        public void Trade(GameSession session)
        {
            if (First != null) return;
            if (!byDay.TryGetValue(session.Day, out var day)) { Diverge(session.Day, "ShopOps", "log.day", "present", "missing"); return; }

            CompareMorning(session, day.Morning);
            if (First != null) return;

            foreach (var act in day.ShopOpsActs)
            {
                if (act.Kind == "OpenBusiness" || act.Kind == "Continue") continue;
                var r = Apply(session, act);
                if (!r.Ok)
                {
                    Diverge(day.Day, "ShopOps", "act." + act.Kind, "ok", "rejected: " + r.Error);
                    return;
                }
            }
        }

        public void Settle(GameSession session)
        {
            if (First != null) return;
            if (!byDay.TryGetValue(session.Day, out var day)) { Diverge(session.Day, "Settlement", "log.day", "present", "missing"); return; }

            CompareResult(session, day.Result);
            if (First != null) return;

            foreach (var act in day.Acts)
            {
                if (act.Phase != "Settlement" || act.Kind == "Continue") continue;
                var r = Apply(session, act);
                if (!r.Ok)
                {
                    Diverge(day.Day, "Settlement", "act." + act.Kind, "ok", "rejected: " + r.Error);
                    return;
                }
            }
        }

        // ── 명령 재생 ────────────────────────────────────────────

        static CommandResult Apply(GameSession session, ActLine act)
        {
            switch (act.Kind)
            {
                case "Buy":
                    foreach (var kv in act.Items) { var r = session.SetBuy(kv.Key, kv.Value); if (!r.Ok) return r; }
                    return session.ConfirmBuy();
                case "Craft":
                    foreach (var kv in act.Items) { var r = session.SetCraft(kv.Key, kv.Value); if (!r.Ok) return r; }
                    return session.ConfirmCraft();
                case "Display":
                    foreach (var kv in act.Items) { var r = session.SetDisplay(kv.Key, kv.Value); if (!r.Ok) return r; }
                    return session.ConfirmDisplay();
                case "CounterNow":
                    foreach (var kv in act.Items) return session.SetCounterNow(kv.Key, kv.Value); // 호출 하나가 곧 확정이다.
                    return CommandResult.Success;
                case "Discard":
                    foreach (var kv in act.Items) return session.Discard(kv.Key, kv.Value);
                    return CommandResult.Success;
                case "Repair":
                    return session.RepairWarehouse();
                case "Research":
                    foreach (var id in ResearchIds.All)
                        if (ResearchIds.Code(id) == act.Research) return session.Research(id);
                    throw new InvalidOperationException("unknown research code in log: " + act.Research);
                case "FuturesOpen":
                    foreach (var kv in act.Items)
                    {
                        var r = session.SetFuturesLeverage(kv.Key, act.Leverage10); if (!r.Ok) return r;
                        r = session.SetFuturesTerm(kv.Key, act.Term); if (!r.Ok) return r;
                        r = session.SetFuturesQuantity(kv.Key, kv.Value); if (!r.Ok) return r;
                        return session.ConfirmFutures(kv.Key);
                    }
                    return CommandResult.Fail(DomainError.InvalidQuantity);
                case "FuturesChoice":
                    if (!Enum.TryParse(act.Choice, out FuturesShortfallChoice choice))
                        throw new InvalidOperationException("unknown futures choice in log: " + act.Choice);
                    return session.ChooseFuturesShortfall(act.ContractId, choice);
                default:
                    throw new InvalidOperationException("unexpected act kind in log: " + act.Kind);
            }
        }

        // ── 대조 ────────────────────────────────────────────────

        void CompareMorning(GameSession session, MorningLine m)
        {
            const string phase = "ShopOps";
            int d = session.Day;
            var shop = session.Shop;
            var wh = shop.Warehouse;
            Check(d, phase, "gold", m.Gold, shop.Gold);
            Check(d, phase, "wh.used", (long)m.WhUsed, (long)wh.Used);
            Check(d, phase, "wh.cap", (long)m.WhCap, (long)wh.EffectiveCapacity);
            Check(d, phase, "wh.base", (long)m.WhBase, (long)wh.BaseCapacity);
            Check(d, phase, "wh.damaged", m.Damaged ? 1L : 0L, wh.Damaged ? 1L : 0L);
            Check(d, phase, "wh.repairCost", m.RepairCost, wh.RepairCost);
            Check(d, phase, "counter.cap", (long)m.CounterCap, (long)shop.Counter.Capacity);
            Check(d, phase, "workshop.used", (long)m.WorkshopUsed, (long)shop.Workshop.Used);
            Check(d, phase, "workshop.cap", (long)m.WorkshopCap, (long)shop.Workshop.Capacity);
            Check(d, phase, "mana", (long)m.Mana, (long)shop.ItemOf(ItemId.ManaStone).InWarehouse);
            foreach (var row in shop.Items)
            {
                if (!m.Items.TryGetValue(row.Item, out var v)) continue;
                Check(d, phase, "items." + row.Item + ".warehouse", (long)v[0], (long)row.InWarehouse);
                Check(d, phase, "items." + row.Item + ".counter", (long)v[1], (long)row.OnCounter);
                Check(d, phase, "items." + row.Item + ".workshop", (long)v[2], (long)row.InWorkshop);
            }
            foreach (var row in session.Quote.Rows)
            {
                if (!m.Quote.TryGetValue(row.Item, out var q)) continue;
                Check(d, phase, "quote." + row.Item + ".price", (long)q.Price, (long)row.Price);
                Check(d, phase, "quote." + row.Item + ".available", (long)q.Available, (long)row.AvailableToBuy);
            }
        }

        void CompareResult(GameSession session, ResultLine r)
        {
            const string phase = "Settlement";
            int d = session.Day;
            if (r == null) { Diverge(d, phase, "log.result", "present", "missing"); return; }
            var s = session.Settlement;
            Check(d, phase, "revenue", r.Revenue, s.Revenue);
            Check(d, phase, "purchaseCost", r.PurchaseCost, s.PurchaseCost);
            Check(d, phase, "upkeepPaid", r.UpkeepPaid, s.UpkeepPaid);
            Check(d, phase, "upkeepUnpaid", r.UpkeepUnpaid, s.UpkeepUnpaid);
            Check(d, phase, "otherCost", r.OtherCost, s.OtherCost);
            Check(d, phase, "gold", r.Gold, s.GoldNow);
            if (r.Sold.Count > 0)
                foreach (var row in s.Sales)
                    if (r.Sold.TryGetValue(row.Product, out int exp)) Check(d, phase, "sold." + row.Product, (long)exp, (long)row.Quantity);
            if (r.Crafted.Count > 0 || r.Sold.Count > 0) // 새 형식 기록: 기록에 없는 품목은 0개다(0개 품목은 줄이 없다).
            {
                var actual = new Dictionary<ItemId, int>();
                foreach (var row in s.Crafted) actual[row.Product] = row.Quantity;
                foreach (var product in ItemIds.Products)
                {
                    r.Crafted.TryGetValue(product, out int exp);
                    actual.TryGetValue(product, out int got);
                    Check(d, phase, "crafted." + product, (long)exp, (long)got);
                }
            }
        }

        void Check(int day, string phase, string field, long expected, long actual)
        {
            Compared++;
            if (First != null || expected == actual) return;
            Diverge(day, phase, field, expected.ToString(CultureInfo.InvariantCulture), actual.ToString(CultureInfo.InvariantCulture));
        }

        void Diverge(int day, string phase, string field, string expected, string actual)
        {
            if (First == null) First = new ReplayDivergence { Day = day, Phase = phase, Field = field, Expected = expected, Actual = actual };
        }
    }
}
