using System;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // Domain 테스트의 공용 픽스처. 준비 코드가 검증하려는 조건을 가리지 않게, 자주 흔드는 값만 선택 인자로 열어 둔다.
    //
    // 이 어셈블리는 Domain과 달리 noEngineReferences를 쓸 수 없다 — UnityEngine.TestRunner가
    // UnityEngine을 참조하기 때문이다. Domain.asmdef 자신은 계속 true이므로
    // "Domain 폴더만 떼어내 콘솔 프로젝트에서 컴파일된다"(스크립트_구조.md §③)는 기준은 그대로다.
    internal static class DomainTestFactory
    {
        /// <summary>사실상 기한 없음. 일반 테스트가 마을 멸망에 걸리지 않게 하는 값.</summary>
        public const int NoDeadline = 100000;

        // 명세 v1.1 §7.1 기본값 그대로의 파라미터(검증을 거친다). 단 전투 노이즈와 거짓 소문은 꺼 둔다 —
        // 기존 검증은 "정해진 입력 → 정해진 결과"를 전제로 쓰였고, 두 확률 요소는 전용 테스트가 따로 다룬다.
        public static SimulationParameters Params()
        {
            // 던전 노르마: 기한(마을 멸망)과 수리비 패배 종료는 꺼 둔다 — 장기 시뮬레이션·원장 검증은 게임 오버와 무관하게 며칠이든 돌려야 하고,
            // 게임 오버 규칙은 그것만 다루는 전용 테스트가 켠 파라미터로 따로 검증한다.
            var p = new SimulationParameters { CombatNoise = 0, RumourFalseRate = 0, DungeonDeadlineDays = NoDeadline, RepairDefeatEndsGame = false };
            p.Validate();
            return p;
        }

        // 기본값은 "어느 한도에도 먼저 걸리지 않는" 넉넉한 상점이다. 한도를 검증하는 테스트가 그 한도만 좁혀 쓴다.
        public static PlayerShop Shop(long gold = 100000, int craftCapacity = 20, int counterCapacity = 30,
            int warehouseCapacity = 100, SimulationParameters p = null)
            => new PlayerShop(p ?? SimulationParameters.Default, gold, craftCapacity, counterCapacity, warehouseCapacity);

        // 모든 품목이 같은 가격 · 같은 시장 물량인 시세표.
        public static DailyQuote Quote(int day = 1, int price = 10, int delta = 0, int marketStock = 1000)
            => QuoteBuilder.Default(day, price, delta, marketStock).Build();

        // 초기화까지 끝낸 오케스트레이터(1일 차 아침). 시드로 EndDay의 난수를 고정한다.
        // keepStartStock가 false(기본)면 플레이어의 시작 재고를 버려 빈 창고에서 시작한다(옛 검증의 전제). 통화는 움직이지 않는다.
        public static EconomySimulation Sim(int seed = 1, SimulationParameters p = null, IEffectModifiers effects = null, bool keepStartStock = false)
        {
            var sim = new EconomySimulation(p ?? Params(), new Random(seed), null, effects);
            sim.Initialize();
            if (!keepStartStock) ClearStartStock(sim);
            return sim;
        }

        public static void ClearStartStock(EconomySimulation sim)
        {
            foreach (var product in ItemIds.Products)
            {
                int held = sim.Shop.WarehouseOf(product);
                if (held > 0) sim.Discard(product, held);
            }
        }

        public static ItemTally Tally(params (ItemId id, int qty)[] entries)
        {
            var builder = new ItemTally.Builder();
            foreach (var (id, qty) in entries) builder.Add(id, qty);
            return builder.Build();
        }
    }

    // Next(int maxValue)를 고정값으로 override한다. EventScheduler는 Next(int) 두 번만 부르므로,
    // 이 값 하나로 발동/미발동을 시드 뽑기 없이 확정할 수 있다.
    internal sealed class FixedRandom : Random
    {
        readonly int value;

        FixedRandom(int value)
        {
            this.value = value;
        }

        public override int Next(int maxValue) => value;

        public static Random AlwaysRoll(int value) => new FixedRandom(value);
    }

    // FixedRandom과 같은 모양이지만, Next(int) 호출 횟수를 센다. EventScheduler.Advance가
    // 분기(발동/미발동/상한 도달)와 무관하게 항상 rng를 정확히 2회 부르는지(★ 결정성 불변식)
    // 검증하는 데 쓴다.
    internal sealed class CountingRandom : Random
    {
        readonly int value;

        public int CallCount { get; private set; }

        CountingRandom(int value)
        {
            this.value = value;
        }

        public override int Next(int maxValue)
        {
            CallCount++;
            return value;
        }

        public static CountingRandom AlwaysRoll(int value) => new CountingRandom(value);
    }

    // 모든 추첨 경로(Next() / Next(int) / NextDouble())의 호출 횟수를 세는 Random. 실제 난수는 시드 Random에 위임한다.
    // "정확히 N번 뽑는다"는 결정성 불변식을 분기와 무관하게 검증하는 데 쓴다.
    internal sealed class DrawCountingRandom : Random
    {
        readonly Random inner;

        public int Draws { get; private set; }

        public DrawCountingRandom(int seed)
        {
            inner = new Random(seed);
        }

        public override int Next() { Draws++; return inner.Next(); }
        public override int Next(int maxValue) { Draws++; return inner.Next(maxValue); }
        public override int Next(int minValue, int maxValue) { Draws++; return inner.Next(minValue, maxValue); }
        public override double NextDouble() { Draws++; return inner.NextDouble(); }
        protected override double Sample() { Draws++; return inner.NextDouble(); }
    }

    // NextDouble()이 주어진 값을 순서대로 돌려주는 Random(소진되면 마지막 값 반복). 확률 경계를 시드 뽑기 없이 찌르는 데 쓴다.
    internal sealed class ScriptedRandom : Random
    {
        readonly double[] doubles;
        int index;

        public ScriptedRandom(params double[] doubles)
        {
            this.doubles = doubles;
        }

        public override double NextDouble() => doubles[Math.Min(index++, doubles.Length - 1)];
        protected override double Sample() => NextDouble();
        public override int Next() => 12345;
        public override int Next(int maxValue) => 0;
    }

    // 품목별로 가격·물량을 달리 줘야 할 때 쓴다. 체이닝.
    //   QuoteBuilder.Default().Price(ItemId.IronOre, 5).Stock(ItemId.Leather, 3).Build()
    // ItemQuote는 readonly struct이고 세터가 없으므로, prices/deltas/stocks 3개 배열을
    // 따로 들고 Build()에서 ItemQuote를 한꺼번에 만든다.
    internal sealed class QuoteBuilder
    {
        readonly int day;
        readonly int[] prices;
        readonly int[] deltas;
        readonly int[] stocks;

        QuoteBuilder(int day, int price, int delta, int marketStock)
        {
            this.day = day;
            prices = new int[ItemIds.Count];
            deltas = new int[ItemIds.Count];
            stocks = new int[ItemIds.Count];
            for (int i = 0; i < ItemIds.Count; i++)
            {
                prices[i] = price;
                deltas[i] = delta;
                stocks[i] = marketStock;
            }
        }

        public static QuoteBuilder Default(int day = 1, int price = 10, int delta = 0, int marketStock = 1000)
            => new QuoteBuilder(day, price, delta, marketStock);

        public QuoteBuilder Price(ItemId id, int price)
        {
            prices[(int)id] = price;
            return this;
        }

        public QuoteBuilder Delta(ItemId id, int delta)
        {
            deltas[(int)id] = delta;
            return this;
        }

        public QuoteBuilder Stock(ItemId id, int marketStock)
        {
            stocks[(int)id] = marketStock;
            return this;
        }

        public DailyQuote Build()
        {
            var quotes = new ItemQuote[ItemIds.Count];
            for (int i = 0; i < ItemIds.Count; i++)
                quotes[i] = new ItemQuote(prices[i], deltas[i], stocks[i]);
            return new DailyQuote(day, quotes);
        }
    }

    // 효과 배율을 품목별로 직접 꽂는 IEffectModifiers 테스트 대역. 안 정한 값은 1.0이다.
    internal sealed class StubEffects : IEffectModifiers
    {
        public readonly double[] MiningBy = Ones();
        public readonly double[] OutputBy = Ones();
        public readonly double[] BreakBy = Ones();
        public readonly double[] InflowBy = Ones();
        public double FatigueValue = 1.0;

        static double[] Ones()
        {
            var a = new double[ItemIds.Count];
            for (int i = 0; i < a.Length; i++) a[i] = 1.0;
            return a;
        }

        public double Mining(ItemId raw) => MiningBy[(int)raw];
        public double GuildOutput(ItemId raw) => OutputBy[(int)raw];
        public double Break(ItemId equipment) => BreakBy[(int)equipment];
        public double Fatigue() => FatigueValue;
        public double Inflow(ItemId product) => InflowBy[(int)product];
    }

    // ItemId 인덱스 배열을 짧게 만드는 헬퍼.
    internal static class Arr
    {
        public static int[] Ints(params (ItemId id, int value)[] entries)
        {
            var a = new int[ItemIds.Count];
            foreach (var (id, v) in entries) a[(int)id] = v;
            return a;
        }

        public static double[] Doubles(double fill, params (ItemId id, double value)[] entries)
        {
            var a = new double[ItemIds.Count];
            for (int i = 0; i < a.Length; i++) a[i] = fill;
            foreach (var (id, v) in entries) a[(int)id] = v;
            return a;
        }
    }
}
