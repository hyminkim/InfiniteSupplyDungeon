using System;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// 하루 사이클(①아침 → ②오전 공시 → ③영업 → ④결산 → ⑤밤)이 공유하는 순수 C# 상태 묶음.
    /// `GameManager`가 유일하게 만들고, 5개 <see cref="IDayPhase"/>가 이걸 통해서만 게임 상태를 본다.
    ///
    /// App 계층 — Domain(EconomySimulation·ShopState·PlayerOrder)을 조립하는 지점.
    ///
    /// ★ Domain을 부르는 지점은 <see cref="ResolveDay"/> 하나뿐이다. 페이즈들이 각자
    /// `Simulation.AdvanceDay`를 부르게 두면 하루가 두 번 진행되는 사고가 난다.
    /// </summary>
    public sealed class GameContext
    {
        public ShopState Shop { get; }
        public PlayerOrder Order { get; }
        public EconomySimulation Simulation { get; }

        public DailyQuote Quote => Simulation.CurrentQuote;
        public int Day => Simulation.Day;

        /// <summary>어제 하루의 결과. 첫날 아침에는 null이다 — 아직 지나간 밤이 없다.</summary>
        public DayResult LastResult { get; private set; }

        /// <summary>②공시가 갱신됐다.</summary>
        public event Action QuoteChanged;
        /// <summary>③확정이 끝나 LastResult가 준비됐다.</summary>
        public event Action DayResolved;
        /// <summary>슬라이더가 움직였다.</summary>
        public event Action OrderChanged;

        public GameContext(EconomySimulation simulation, ShopState shop, PlayerOrder order)
        {
            Simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            Shop = shop ?? throw new ArgumentNullException(nameof(shop));
            Order = order ?? throw new ArgumentNullException(nameof(order));
        }

        /// <summary>Day 1 시세를 공시한다. `Simulation.Initialize()` 후 `QuoteChanged`를 발행한다.</summary>
        public DailyQuote Initialize()
        {
            var quote = Simulation.Initialize();
            QuoteChanged?.Invoke();
            return quote;
        }

        /// <summary>
        /// 하루를 진행한다. Domain을 부르는 지점은 이 메서드 하나뿐이다 — 페이즈들이 각자
        /// `AdvanceDay`를 부르면 하루가 두 번 진행되는 사고가 난다.
        ///
        /// `AdvanceDay`가 ③영업 확정 → ④저녁 판매·결산 → ⑤밤을 전부 한 번에 끝내므로,
        /// ④결산 페이즈와 ⑤밤 페이즈는 여기서 이미 나온 <see cref="LastResult"/>를
        /// 재생만 한다(로드맵 §3 Stage 4-2).
        /// </summary>
        public void ResolveDay()
        {
            LastResult = Simulation.AdvanceDay(Order);
            DayResolved?.Invoke();
            QuoteChanged?.Invoke(); // AdvanceDay가 내일 시세까지 만들어 두므로 여기서 같이 알린다.
        }

        /// <summary>슬라이더가 움직였음을 구독자에게 알린다.</summary>
        public void NotifyOrderChanged()
        {
            OrderChanged?.Invoke();
        }
    }
}
