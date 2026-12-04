using System;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// <see cref="GameSession"/>에 붙어 플레이어의 확정 명령과 하루의 흐름을 JSONL 줄로 <see cref="IPlayLogSink"/>에 낸다.
    /// 줄 종류: header(1회) / morning(ShopOps 진입마다) / act(확정 명령) / result(Settlement 진입) / night(Night 진입) / end(<see cref="WriteEnd"/>).
    /// ★ 스냅샷이 보여 주는 값만 쓴다 — 위험도·인구·길드 같은 숨은 값은 기록하지 않는다(필요하면 시드로 시뮬레이터에서 다시 계산한다).
    /// 시계(<c>clockMs</c>)는 주입한다 — act의 ms는 "그 단계에 들어온 뒤 경과 ms"(플레이어의 고민 시간)이고 테스트는 가짜 시계를 쓴다.
    /// </summary>
    public sealed class PlayLogRecorder : IDisposable
    {
        readonly GameSession session;
        readonly IPlayLogSink sink;
        readonly Func<long> clockMs;

        GamePhase lastPhase;
        long phaseStartMs;
        bool disposed;

        public PlayLogRecorder(GameSession session, PlayLogHeader header, IPlayLogSink sink, Func<long> clockMs)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.sink = sink ?? throw new ArgumentNullException(nameof(sink));
            this.clockMs = clockMs ?? throw new ArgumentNullException(nameof(clockMs));
            if (header == null) throw new ArgumentNullException(nameof(header));

            sink.Append(new PlayLogJson()
                .Str("t", "header")
                .Int("v", PlayLogKeys.FormatVersion)
                .Str("installId", header.InstallId)
                .Str("sessionId", header.SessionId)
                .Str("build", header.Build)
                .Str("platform", header.Platform)
                .Int("seed", header.Seed)
                .Str("paramsHash", header.ParamsHash)
                .Str("startedUtc", header.StartedUtc)
                .ToString());

            lastPhase = session.Phase;
            phaseStartMs = clockMs();
            if (lastPhase == GamePhase.ShopOps) WriteMorning();

            session.ActionApplied += OnAction;
            session.Changed += OnChanged;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            session.ActionApplied -= OnAction;
            session.Changed -= OnChanged;
        }

        /// <summary>판이 끝났음을 알리는 마지막 줄을 쓰고 비운다(reason 예: "completed", "quit").</summary>
        public void WriteEnd(string reason)
        {
            sink.Append(new PlayLogJson()
                .Str("t", "end")
                .Int("day", session.Day)
                .Str("phase", session.Phase.ToString())
                .Str("reason", reason)
                .ToString());
            sink.Flush();
        }

        // ── 이벤트 ───────────────────────────────────────────────

        void OnAction(PlayAction action)
        {
            var json = new PlayLogJson()
                .Str("t", "act")
                .Int("day", action.Day)
                .Str("phase", action.Phase.ToString())
                .Str("k", action.Kind.ToString())
                .Obj("items", o => { foreach (var line in action.Items) o.Int(line.Item.ToString(), line.Quantity); })
                .Int("cost", action.Cost);
            if (action.Research.HasValue) json.Str("research", ResearchIds.Code(action.Research.Value));
            if (action.Kind == PlayActionKind.FuturesOpen) json.Int("lev", action.Leverage10).Int("term", action.Term);
            if (action.Kind == PlayActionKind.FuturesChoice && action.Choice.HasValue)
                json.Int("cid", action.ContractId).Str("choice", action.Choice.Value.ToString());
            json.Int("ms", Math.Max(0, clockMs() - phaseStartMs));
            sink.Append(json.ToString());
        }

        void OnChanged()
        {
            var now = session.Phase;
            if (now == lastPhase) return;
            lastPhase = now;
            phaseStartMs = clockMs();

            switch (now)
            {
                case GamePhase.ShopOps: WriteMorning(); break;
                case GamePhase.Settlement: WriteResult(); break;
                case GamePhase.Night:
                    WriteNight();
                    sink.Flush();
                    break;
            }
        }

        // ── 줄 쓰기 ──────────────────────────────────────────────

        void WriteMorning()
        {
            var shop = session.Shop;
            var quote = session.Quote;
            var wh = shop.Warehouse;
            sink.Append(new PlayLogJson()
                .Str("t", "morning")
                .Int("day", session.Day)
                .Int("gold", shop.Gold)
                .Obj("wh", o => o.Int("used", wh.Used).Int("cap", wh.EffectiveCapacity).Int("base", wh.BaseCapacity)
                    .Bool("damaged", wh.Damaged).Int("repairCost", wh.RepairCost))
                .Obj("counter", o => o.Int("used", shop.Counter.Used).Int("cap", shop.Counter.Capacity))
                .Obj("workshop", o => o.Int("used", shop.Workshop.Used).Int("cap", shop.Workshop.Capacity))
                .Obj("items", o =>
                {
                    foreach (var row in shop.Items)
                        o.Raw(row.Item.ToString(), "[" + row.InWarehouse + "," + row.OnCounter + "," + row.InWorkshop + "]");
                })
                .Obj("quote", o =>
                {
                    foreach (var row in quote.Rows)
                        o.Raw(row.Item.ToString(), "[" + row.Price + "," + row.AvailableToBuy + "]");
                })
                .Int("mana", shop.ItemOf(ItemId.ManaStone).InWarehouse)
                .ToString());
        }

        void WriteResult()
        {
            var report = session.Settlement;
            if (report == null) return;
            sink.Append(new PlayLogJson()
                .Str("t", "result")
                .Int("day", report.Day)
                .Int("revenue", report.Revenue)
                .Int("purchaseCost", report.PurchaseCost)
                .Int("upkeepPaid", report.UpkeepPaid)
                .Int("upkeepUnpaid", report.UpkeepUnpaid)
                .Int("otherCost", report.OtherCost)
                .Int("gold", report.GoldNow)
                .Obj("sold", o => { foreach (var row in report.Sales) o.Int(row.Product.ToString(), row.Quantity); })
                .Obj("crafted", o => { foreach (var row in report.Crafted) o.Int(row.Product.ToString(), row.Quantity); })
                .ToString());
        }

        void WriteNight()
        {
            var night = session.Night;
            if (night == null) return;
            var json = new PlayLogJson()
                .Str("t", "night")
                .Int("day", night.Day)
                .Str("grade", night.Grade.ToString());
            var pending = session.PendingMorningForLog;
            if (pending != null)
                json.Bool("cleared", pending.DungeonCleared).Str("defeat", pending.Defeat.ToString());
            sink.Append(json.ToString());
        }
    }
}
