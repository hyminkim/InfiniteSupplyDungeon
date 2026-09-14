using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation;
using System.Text;
using UnityEngine;

namespace InfiniteSupplyDungeon.App.Phases
{
    /// <summary>
    /// ②오전 공시. 오늘 시세표를 알린다.
    ///
    /// 지금은 `Debug.Log` 한 줄로만 알린다 — 시세표 UI는 Stage 5의 몫이다.
    ///
    /// App 계층.
    /// </summary>
    public sealed class PriceFixingPhase : StagingPhase
    {
        readonly UIManager ui;

        public PriceFixingPhase(System.Func<float> durationProvider,
            UIManager ui = null, System.Func<bool> advanceRequested = null) : base(durationProvider, advanceRequested)
        {
            this.ui = ui;
        }

        public override string DisplayName => "오전 공시";

        protected override void OnEnter()
        {
            var quote = Ctx.Quote;
            ui?.ShowQuote(Ctx.Day, quote);

            var sb = new StringBuilder();
            sb.Append($"Day {Ctx.Day} 공시 — ");

            bool first = true;
            foreach (var id in ItemIds.Materials) AppendItem(sb, quote, id, ref first);
            foreach (var id in ItemIds.Products) AppendItem(sb, quote, id, ref first);

            Debug.Log(sb.ToString());
        }

        static void AppendItem(StringBuilder sb, DailyQuote quote, ItemId id, ref bool first)
        {
            if (!first) sb.Append(", ");
            first = false;

            var q = quote[id];
            char arrow = q.Delta > 0 ? '▲' : q.Delta < 0 ? '▼' : '-';
            sb.Append($"{id} {q.Price}G({arrow}{System.Math.Abs(q.Delta)})");
        }
    }
}
