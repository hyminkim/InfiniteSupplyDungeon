using System;
using System.Collections.Generic;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class NewsModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;
        static readonly int[] None = new int[0];

        // 기본 맥락: 공급 변화 없음, 1인당 현금 80(AvgCost 43.25의 1~3배 사이 → 현금 토픽 없음), 결핍 0 → SupplySteady | Calm.
        static NewsContext Context(long today = 100, long yesterday = 100, long cash = 8000, int population = 100, double deficit = 0.0)
            => new NewsContext
            {
                TodaySupplyTotal = today,
                YesterdaySupplyTotal = yesterday,
                Cash = cash,
                Population = population,
                AvgCost = P.AverageProductValue,
                Deficit = deficit,
            };

        static NewsModel Model(params NewsPhraseEntry[] entries) => new NewsModel(entries, P);

        static NewsPhraseEntry Informant(int id, NewsTopic topics) => new NewsPhraseEntry(id, RumourSource.GuildInformant, topics);
        static NewsPhraseEntry Tavern(int id, NewsTopic topics) => new NewsPhraseEntry(id, RumourSource.Tavern, topics);

        #region 토픽 판정 (§5)

        [Test]
        public void TopicsOf_SupplyTrend_UsesAFifteenPercentBand()
        {
            Assert.IsTrue(NewsModel.TopicsOf(Context(today: 120, yesterday: 100), P).HasFlag(NewsTopic.SupplyUp));
            Assert.IsTrue(NewsModel.TopicsOf(Context(today: 80, yesterday: 100), P).HasFlag(NewsTopic.SupplyDown));
            Assert.IsTrue(NewsModel.TopicsOf(Context(today: 110, yesterday: 100), P).HasFlag(NewsTopic.SupplySteady));
            Assert.IsTrue(NewsModel.TopicsOf(Context(today: 90, yesterday: 100), P).HasFlag(NewsTopic.SupplySteady));
        }

        [Test]
        public void TopicsOf_SupplyTrend_HandlesZeroYesterday()
        {
            Assert.IsTrue(NewsModel.TopicsOf(Context(today: 0, yesterday: 0), P).HasFlag(NewsTopic.SupplySteady));
            Assert.IsTrue(NewsModel.TopicsOf(Context(today: 50, yesterday: 0), P).HasFlag(NewsTopic.SupplyUp));
        }

        [Test]
        public void TopicsOf_Cash_RichAboveThreeTimesAvgCost_PoorBelowOne_NeitherBetween()
        {
            // AvgCost 43.25 → 부유 ≥ 129.75/인, 빈곤 < 43.25/인
            var rich = NewsModel.TopicsOf(Context(cash: 13000), P);
            var poor = NewsModel.TopicsOf(Context(cash: 4000), P);
            var middle = NewsModel.TopicsOf(Context(cash: 8000), P);

            Assert.IsTrue(rich.HasFlag(NewsTopic.CashRich));
            Assert.IsFalse(rich.HasFlag(NewsTopic.CashPoor));
            Assert.IsTrue(poor.HasFlag(NewsTopic.CashPoor));
            Assert.IsFalse(middle.HasFlag(NewsTopic.CashRich) || middle.HasFlag(NewsTopic.CashPoor));
        }

        [Test]
        public void TopicsOf_Threat_OnlyAboveTwentyPercentDeficit()
        {
            Assert.IsTrue(NewsModel.TopicsOf(Context(deficit: 0.3), P).HasFlag(NewsTopic.Threat));
            var edge = NewsModel.TopicsOf(Context(deficit: 0.2), P);
            Assert.IsTrue(edge.HasFlag(NewsTopic.Calm));
            Assert.IsFalse(edge.HasFlag(NewsTopic.Threat));
        }

        [Test]
        public void TopicsOf_ZeroPopulation_DoesNotDivideByZero()
        {
            Assert.DoesNotThrow(() => NewsModel.TopicsOf(Context(population: 0), P));
        }

        #endregion

        #region 소문 고르기

        [Test]
        public void SelectRumours_EmptyPool_ReturnsNothingAndDrawsNothing()
        {
            var rng = new DrawCountingRandom(1);

            var rumours = Model().SelectRumours(Context(), rng, None, None);

            Assert.AreEqual(0, rumours.Count);
            Assert.AreEqual(0, rng.Draws, "후보가 없으면 rng를 부르지 않는다");
        }

        [Test]
        public void SelectRumours_NullPool_IsTreatedAsEmpty()
        {
            var news = new NewsModel(null, P);

            Assert.AreEqual(0, news.SelectRumours(Context(), new Random(1), null, null).Count);
        }

        [Test]
        public void SelectRumours_NoEvent_InformantAndTavernEachDrawOnce()
        {
            var news = Model(Informant(1, NewsTopic.SupplySteady), Tavern(2, NewsTopic.Calm));
            var rng = new DrawCountingRandom(1);

            var rumours = news.SelectRumours(Context(), rng, None, None);

            Assert.AreEqual(2, rumours.Count);
            Assert.AreEqual(RumourSource.GuildInformant, rumours[0].Source);
            Assert.AreEqual(1, rumours[0].PhraseId);
            Assert.AreEqual(RumourSource.Tavern, rumours[1].Source);
            Assert.AreEqual(2, rumours[1].PhraseId);
            Assert.AreEqual(2, rng.Draws);
        }

        [Test]
        public void SelectRumours_OnlyThatSourcesCandidatesWithAMatchingTopicAreEligible()
        {
            var news = Model(
                Informant(10, NewsTopic.SupplyUp),          // 오늘은 Steady — 제외
                Informant(11, NewsTopic.SupplySteady),
                Tavern(20, NewsTopic.CashRich),             // 오늘은 부유하지 않다 — 제외
                Tavern(21, NewsTopic.Calm | NewsTopic.Threat),
                Tavern(22, NewsTopic.SupplySteady));        // 술집 문구에 공급 토픽이 걸려도 오늘 Steady면 대상

            for (int seed = 0; seed < 40; seed++)
            {
                var rumours = news.SelectRumours(Context(), new Random(seed), None, None);

                Assert.AreEqual(2, rumours.Count, $"seed {seed}");
                Assert.AreEqual(11, rumours[0].PhraseId, $"seed {seed}");
                Assert.Contains(rumours[1].PhraseId, new[] { 21, 22 }, $"seed {seed}");
            }
        }

        [Test]
        public void SelectRumours_TavernWithoutCandidates_DrawsNothingForIt()
        {
            var news = Model(Informant(1, NewsTopic.SupplySteady), Tavern(2, NewsTopic.CashRich));
            var rng = new DrawCountingRandom(1);

            var rumours = news.SelectRumours(Context(), rng, None, None);

            Assert.AreEqual(1, rumours.Count);
            Assert.AreEqual(1, rng.Draws);
        }

        [Test]
        public void SelectRumours_SameSeed_SameRumours()
        {
            var news = Model(Informant(1, NewsTopic.SupplySteady), Informant(2, NewsTopic.SupplySteady), Informant(3, NewsTopic.SupplySteady),
                             Tavern(4, NewsTopic.Calm), Tavern(5, NewsTopic.Calm), Tavern(6, NewsTopic.Calm));

            var a = news.SelectRumours(Context(), new Random(9), None, None);
            var b = news.SelectRumours(Context(), new Random(9), None, None);

            Assert.AreEqual(a[0].PhraseId, b[0].PhraseId);
            Assert.AreEqual(a[1].PhraseId, b[1].PhraseId);
        }

        #endregion

        #region 이벤트 · 모호도

        [Test]
        public void SelectRumours_EventFired_InformantDrawsTwice_AmbiguityRollThenPick()
        {
            var news = Model(Tavern(2, NewsTopic.Calm));
            var rng = new DrawCountingRandom(1);

            var rumours = news.SelectRumours(Context(), rng, new[] { 5, 6 }, new[] { 7, 8 });

            Assert.AreEqual(2, rumours.Count);
            Assert.AreEqual(RumourSource.GuildInformant, rumours[0].Source);
            Assert.AreEqual(3, rng.Draws, "모호도 굴림 1 + 문구 추첨 1 + 술집 추첨 1");
        }

        [Test]
        public void SelectRumours_LowAmbiguityRoll_UsesTheAmbiguousPool_HighRollUsesTheOrdinaryPool()
        {
            var news = Model();

            var ambiguous = news.SelectRumours(Context(), new ScriptedRandom(0.1), new[] { 5, 6 }, new[] { 7, 8 });
            var ordinary = news.SelectRumours(Context(), new ScriptedRandom(0.9), new[] { 5, 6 }, new[] { 7, 8 });

            Assert.AreEqual(7, ambiguous[0].PhraseId, "0.1 < AmbiguityHighChance(0.5)");
            Assert.AreEqual(5, ordinary[0].PhraseId);
        }

        [Test]
        public void SelectRumours_EmptyAmbiguousPool_FallsBackToTheOrdinaryPool()
        {
            var news = Model();

            var rumours = news.SelectRumours(Context(), new ScriptedRandom(0.1), new[] { 5, 6 }, None);

            Assert.AreEqual(5, rumours[0].PhraseId);
        }

        [Test]
        public void SelectRumours_OnlyAmbiguousPoolAuthored_UsesItRegardlessOfTheRoll()
        {
            var news = Model();

            var rumours = news.SelectRumours(Context(), new ScriptedRandom(0.9), None, new[] { 7 });

            Assert.AreEqual(7, rumours[0].PhraseId);
        }

        [Test]
        public void SelectRumours_EventFiredButNoPhrasesAuthored_FallsThroughToTopicPath()
        {
            var news = Model(Informant(1, NewsTopic.SupplySteady));
            var rng = new DrawCountingRandom(1);

            var rumours = news.SelectRumours(Context(), rng, None, None);

            Assert.AreEqual(1, rumours.Count);
            Assert.AreEqual(1, rumours[0].PhraseId);
            Assert.AreEqual(1, rng.Draws, "모호도 굴림은 이벤트 풀이 있을 때만");
        }

        [Test]
        public void SelectRumours_AcceptsTheSchedulersReusableBuffers()
        {
            var defs = new[] { new EventDefinitionData(0, ShockVariable.Supply, ItemId.IronOre, -30, 3, new[] { 3, 4 }, new[] { 8 }) };
            var events = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), defs);
            events.Advance(FixedRandom.AlwaysRoll(0));

            var rumours = Model().SelectRumours(Context(), new ScriptedRandom(0.9), events.FiredPhraseIds, events.FiredAmbiguousPhraseIds);

            Assert.AreEqual(1, rumours.Count);
            Assert.Contains(rumours[0].PhraseId, new List<int> { 3, 4 });
        }

        #endregion

        [Test]
        public void NewsPhraseEntry_NegativeId_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new NewsPhraseEntry(-1, RumourSource.Tavern, NewsTopic.Calm));
        }
    }
}
