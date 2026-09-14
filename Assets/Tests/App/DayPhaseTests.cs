using System;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.App.Phases;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.App
{
    // StagingPhase의 시간 경과 + 중복 발행 가드를 검증하는 최소 테스트 이중.
    sealed class TestStagingPhase : StagingPhase
    {
        public TestStagingPhase(Func<float> durationProvider) : base(durationProvider) { }
        public TestStagingPhase(Func<float> durationProvider, Func<bool> advanceRequested)
            : base(durationProvider, advanceRequested) { }
        public override string DisplayName => "테스트";
    }

    // TradingPhase는 TradePanel(MonoBehaviour)을 받으므로 여기서 테스트하지 않는다 — null을
    // 넘겨 만들 수 있는 것(DisplayName)만 확인한다.
    public class DayPhaseTests
    {
        [Test]
        public void StagingPhase가_지정_시간이_지나야_Completed를_올린다()
        {
            var phase = new TestStagingPhase(() => 1f);
            int completedCount = 0;
            phase.Completed += () => completedCount++;

            phase.Enter(AppTestFactory.Context());
            phase.Tick(0.5f);
            Assert.AreEqual(0, completedCount, "지정 시간 전에는 올라오면 안 된다.");

            phase.Tick(0.5f);
            Assert.AreEqual(1, completedCount, "지정 시간이 지나면 올라와야 한다.");
        }

        [Test]
        public void 시간이_0이면_첫_Tick에_즉시_올라온다()
        {
            var phase = new TestStagingPhase(() => 0f);
            int completedCount = 0;
            phase.Completed += () => completedCount++;

            phase.Enter(AppTestFactory.Context());
            phase.Tick(0f);

            Assert.AreEqual(1, completedCount);
        }

        [Test]
        public void Completed는_여러번_Tick해도_한번만_올라온다()
        {
            var phase = new TestStagingPhase(() => 1f);
            int completedCount = 0;
            phase.Completed += () => completedCount++;

            phase.Enter(AppTestFactory.Context());
            phase.Tick(1f);
            phase.Tick(1f);
            phase.Tick(1f);

            Assert.AreEqual(1, completedCount, "중복 발행 가드가 없으면 GameManager가 페이즈를 여러 칸 건너뛴다.");
        }

        [Test]
        public void MorningPhase가_LastResult가_null인_첫날에도_예외없이_지나간다()
        {
            var ctx = AppTestFactory.Context();
            ctx.Initialize();
            Assert.IsNull(ctx.LastResult);

            var phase = new MorningPhase(() => 0f);
            Assert.DoesNotThrow(() => phase.Enter(ctx));
        }

        [Test]
        public void SettlementPhase가_LastResult가_null일때_예외없이_지나간다()
        {
            var ctx = AppTestFactory.Context();
            ctx.Initialize();

            var phase = new SettlementPhase(() => 0f);
            Assert.DoesNotThrow(() => phase.Enter(ctx));
        }

        [Test]
        public void NightPhase가_LastResult가_null일때_예외없이_지나간다()
        {
            var ctx = AppTestFactory.Context();
            ctx.Initialize();

            var phase = new NightPhase(() => 0f);
            Assert.DoesNotThrow(() => phase.Enter(ctx));
        }

        [Test]
        public void 다섯_페이즈의_DisplayName이_전부_비어있지_않다()
        {
            IDayPhase[] phases =
            {
                new MorningPhase(() => 0f),
                new PriceFixingPhase(() => 0f),
                new TradingPhase(null, null, null, null),
                new SettlementPhase(() => 0f),
                new NightPhase(() => 0f),
            };

            foreach (var phase in phases)
                Assert.IsFalse(string.IsNullOrEmpty(phase.DisplayName), $"{phase.GetType().Name}의 DisplayName이 비어있다.");
        }

        [Test]
        public void StagingPhase가_클릭_전에는_시간이_지나도_안_넘어간다()
        {
            var phase = new TestStagingPhase(() => 0f, () => false);
            int completedCount = 0;
            phase.Completed += () => completedCount++;

            phase.Enter(AppTestFactory.Context());
            phase.Tick(1f);
            phase.Tick(1f);
            phase.Tick(1f);

            Assert.AreEqual(0, completedCount, "클릭이 없으면 최소 시간이 아무리 지나도 넘어가면 안 된다.");
        }

        [Test]
        public void StagingPhase가_최소_시간이_지난_뒤_클릭하면_넘어간다()
        {
            bool clicked = true;
            var phase = new TestStagingPhase(() => 1f, () => clicked);
            int completedCount = 0;
            phase.Completed += () => completedCount++;

            phase.Enter(AppTestFactory.Context());
            phase.Tick(0.5f);
            Assert.AreEqual(0, completedCount, "최소 시간이 지나기 전에는 클릭해도 넘어가면 안 된다.");

            phase.Tick(0.5f);
            Assert.AreEqual(1, completedCount, "최소 시간이 지난 뒤 클릭 상태면 넘어가야 한다.");
        }
    }
}
