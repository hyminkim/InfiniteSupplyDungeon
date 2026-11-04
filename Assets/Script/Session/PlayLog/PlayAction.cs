using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>기록 대상인 "확정" 명령의 종류. 초안(SetBuy 등)은 기록하지 않는다.</summary>
    public enum PlayActionKind { Buy, Craft, Display, CounterNow, Discard, Repair, Research, OpenBusiness, Continue }

    /// <summary>
    /// 성공한 확정 명령 하나(불변). <see cref="GameSession.ActionApplied"/>로 나간다.
    /// <see cref="Day"/>·<see cref="Phase"/>는 명령을 받기 전 값이다(OpenBusiness/Continue는 전이 전 값).
    /// Items의 뜻은 종류마다 다르다: Buy=산 재료 수량, Craft=작업장에 넣은 재료 수량(재료 개수 단위), Display=완제품 4종의 최종 매대 수량,
    /// CounterNow=그 완제품의 최종 매대 수량, Discard=버린 품목·수량. 나머지는 비어 있다.
    /// </summary>
    public sealed class PlayAction
    {
        static readonly IReadOnlyList<ItemAmount> NoItems = System.Array.AsReadOnly(new ItemAmount[0]);

        public PlayActionKind Kind { get; }
        public int Day { get; }
        public GamePhase Phase { get; }
        public IReadOnlyList<ItemAmount> Items { get; }
        /// <summary>Research일 때만 값이 있다.</summary>
        public ResearchId? Research { get; }
        /// <summary>Buy=총 매입비, Repair=수리비. 그 밖에는 0.</summary>
        public long Cost { get; }

        public PlayAction(PlayActionKind kind, int day, GamePhase phase, IReadOnlyList<ItemAmount> items, ResearchId? research, long cost)
        {
            Kind = kind;
            Day = day;
            Phase = phase;
            Items = items ?? NoItems;
            Research = research;
            Cost = cost;
        }
    }
}
