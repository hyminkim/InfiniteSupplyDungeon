using InfiniteSupplyDungeon.App;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.App
{
    // GameContext가 EconomySimulation을 부르는 유일한 지점(ResolveDay)이라는 계약과
    // 이벤트 발행 횟수를 검증한다.
    public class GameContextTests
    {
        [Test]
        public void Initialize_Day1시세를_주고_QuoteChanged가_한번_발행된다()
        {
            var ctx = AppTestFactory.Context();
            int quoteChangedCount = 0;
            ctx.QuoteChanged += () => quoteChangedCount++;

            var quote = ctx.Initialize();

            Assert.AreEqual(1, quote.Day);
            Assert.AreEqual(1, ctx.Day);
            Assert.AreEqual(1, quoteChangedCount);
        }

        [Test]
        public void ResolveDay가_LastResult를_채우고_DayResolved와_QuoteChanged를_각각_한번씩_발행한다()
        {
            var ctx = AppTestFactory.Context();
            ctx.Initialize();

            int dayResolvedCount = 0;
            int quoteChangedCount = 0;
            ctx.DayResolved += () => dayResolvedCount++;
            ctx.QuoteChanged += () => quoteChangedCount++;

            ctx.ResolveDay();

            Assert.IsNotNull(ctx.LastResult);
            Assert.AreEqual(1, dayResolvedCount);
            Assert.AreEqual(1, quoteChangedCount);
        }

        [Test]
        public void ResolveDay_전에는_LastResult가_null이다()
        {
            var ctx = AppTestFactory.Context();
            ctx.Initialize();

            Assert.IsNull(ctx.LastResult);
        }

        [Test]
        public void NotifyOrderChanged가_OrderChanged를_발행한다()
        {
            var ctx = AppTestFactory.Context();
            int orderChangedCount = 0;
            ctx.OrderChanged += () => orderChangedCount++;

            ctx.NotifyOrderChanged();

            Assert.AreEqual(1, orderChangedCount);
        }

        [Test]
        public void 구독자가_없어도_터지지_않는다()
        {
            var ctx = AppTestFactory.Context();

            Assert.DoesNotThrow(() =>
            {
                ctx.Initialize();
                ctx.NotifyOrderChanged();
                ctx.ResolveDay();
            });
        }
    }
}
