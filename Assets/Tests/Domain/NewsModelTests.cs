using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class NewsModelTests
    {
        static CombatOutcome Outcome(bool succeeded)
            => new CombatOutcome(succeeded, 0, ItemTally.Empty, raidTriggered: !succeeded, partyPower: 0, dungeonRisk: 1, successChancePercent: 50);

        static RaidLoss QuietRaid() => default; // IsQuiet == true

        static RaidLoss ActualRaid()
        {
            var builder = new ItemTally.Builder();
            builder.Add(ItemId.IronOre, 1);
            return new RaidLoss(builder.Build(), ItemTally.Empty, 0, 0);
        }

        // Next 호출 횟수를 세는 Random. 빈 풀일 때 rng를 부르지 않는지 검증하는 데 쓴다.
        sealed class CountingRandom : Random
        {
            public int CallCount { get; private set; }
            public override int Next(int maxValue)
            {
                CallCount++;
                return base.Next(maxValue);
            }
        }

        #region 빈 풀

        [Test]
        public void SelectPhrase_EmptyPool_ReturnsNoPhrase()
        {
            var news = new NewsModel(Array.Empty<NewsPhraseEntry>());
            var rng = new CountingRandom();

            int result = news.SelectPhrase(Outcome(true), QuietRaid(), rng);

            Assert.AreEqual(NewsModel.NoPhrase, result);
        }

        [Test]
        public void SelectPhrase_EmptyPool_DoesNotCallRng()
        {
            var news = new NewsModel(Array.Empty<NewsPhraseEntry>());
            var rng = new CountingRandom();

            news.SelectPhrase(Outcome(true), QuietRaid(), rng);

            Assert.AreEqual(0, rng.CallCount);
        }

        [Test]
        public void SelectPhrase_NullPool_ReturnsNoPhrase()
        {
            var news = new NewsModel(null);
            var rng = new CountingRandom();

            int result = news.SelectPhrase(Outcome(true), QuietRaid(), rng);

            Assert.AreEqual(NewsModel.NoPhrase, result);
            Assert.AreEqual(0, rng.CallCount);
        }

        [Test]
        public void SelectPhrase_NoMatchingTopic_ReturnsNoPhraseAndDoesNotCallRng()
        {
            // CombatSuccess 문구만 있는데 오늘은 실패 토픽이다 → 후보 0개.
            var phrases = new[] { new NewsPhraseEntry(0, NewsTopic.CombatSuccess) };
            var news = new NewsModel(phrases);
            var rng = new CountingRandom();

            int result = news.SelectPhrase(Outcome(false), QuietRaid(), rng);

            Assert.AreEqual(NewsModel.NoPhrase, result);
            Assert.AreEqual(0, rng.CallCount);
        }

        #endregion

        #region TopicOf 우선순위

        [Test]
        public void TopicOf_RaidBeatsEverything_EvenOnCombatSuccess()
        {
            var topic = NewsModel.TopicOf(Outcome(true), ActualRaid());
            Assert.AreEqual(NewsTopic.Raid, topic);
        }

        [Test]
        public void TopicOf_RaidBeatsCombatFailure()
        {
            var topic = NewsModel.TopicOf(Outcome(false), ActualRaid());
            Assert.AreEqual(NewsTopic.Raid, topic);
        }

        [Test]
        public void TopicOf_NoRaid_FailureWins()
        {
            var topic = NewsModel.TopicOf(Outcome(false), QuietRaid());
            Assert.AreEqual(NewsTopic.CombatFailure, topic);
        }

        [Test]
        public void TopicOf_NoRaid_NoFailure_Success()
        {
            var topic = NewsModel.TopicOf(Outcome(true), QuietRaid());
            Assert.AreEqual(NewsTopic.CombatSuccess, topic);
        }

        #endregion

        #region 선택

        [Test]
        public void SelectPhrase_OnlyMatchingTopicCandidatesAreChosen()
        {
            var phrases = new[]
            {
                new NewsPhraseEntry(0, NewsTopic.CombatSuccess),
                new NewsPhraseEntry(1, NewsTopic.CombatFailure),
                new NewsPhraseEntry(2, NewsTopic.Raid),
            };
            var news = new NewsModel(phrases);
            var rng = new Random(1);

            for (int i = 0; i < 50; i++)
            {
                int result = news.SelectPhrase(Outcome(false), QuietRaid(), rng);
                Assert.AreEqual(1, result, "CombatFailure 토픽에서는 id 1만 나와야 한다.");
            }
        }

        [Test]
        public void SelectPhrase_MultipleCandidates_SameSeedGivesSameChoice()
        {
            var phrases = new[]
            {
                new NewsPhraseEntry(10, NewsTopic.CombatSuccess),
                new NewsPhraseEntry(11, NewsTopic.CombatSuccess),
                new NewsPhraseEntry(12, NewsTopic.CombatSuccess),
            };

            var newsA = new NewsModel(phrases);
            var newsB = new NewsModel(phrases);

            var results1 = new int[20];
            var results2 = new int[20];

            var rngA = new Random(42);
            var rngB = new Random(42);

            for (int i = 0; i < 20; i++) results1[i] = newsA.SelectPhrase(Outcome(true), QuietRaid(), rngA);
            for (int i = 0; i < 20; i++) results2[i] = newsB.SelectPhrase(Outcome(true), QuietRaid(), rngB);

            CollectionAssert.AreEqual(results1, results2);
        }

        [Test]
        public void SelectPhrase_MultipleCandidates_VariesAcrossDraws()
        {
            var phrases = new[]
            {
                new NewsPhraseEntry(10, NewsTopic.CombatSuccess),
                new NewsPhraseEntry(11, NewsTopic.CombatSuccess),
                new NewsPhraseEntry(12, NewsTopic.CombatSuccess),
            };
            var news = new NewsModel(phrases);
            var rng = new Random(7);

            bool sawDifferent = false;
            int first = news.SelectPhrase(Outcome(true), QuietRaid(), rng);
            for (int i = 0; i < 30; i++)
            {
                int result = news.SelectPhrase(Outcome(true), QuietRaid(), rng);
                if (result != first) sawDifferent = true;
            }

            Assert.IsTrue(sawDifferent, "후보가 여러 개면 rng로 갈려야 한다.");
        }

        [Test]
        public void SelectPhrase_EntryWithTwoFlags_IsPickedInBothSituations()
        {
            var phrases = new[]
            {
                new NewsPhraseEntry(0, NewsTopic.CombatFailure | NewsTopic.Raid),
            };
            var news = new NewsModel(phrases);
            var rng = new Random(3);

            int failureResult = news.SelectPhrase(Outcome(false), QuietRaid(), rng);
            int raidResult = news.SelectPhrase(Outcome(true), ActualRaid(), rng);

            Assert.AreEqual(0, failureResult);
            Assert.AreEqual(0, raidResult);
        }

        #endregion

        #region Stage 7 5단계 — 이벤트 문구 풀 경로

        [Test]
        public void SelectPhrase_EventPoolNonEmpty_ReturnsFromEventPoolNeverFromCombatTopics()
        {
            // 전투 후보(0,1,2)와 이벤트 풀(100,101,102)이 서로소여야 "이벤트 풀에서 나왔다"는
            // 주장이 의미가 있다 — 겹치면 우연히 값이 같아도 어느 경로에서 나왔는지 구분이 안 된다.
            var phrases = new[]
            {
                new NewsPhraseEntry(0, NewsTopic.CombatSuccess),
                new NewsPhraseEntry(1, NewsTopic.CombatFailure),
                new NewsPhraseEntry(2, NewsTopic.Raid),
            };
            var news = new NewsModel(phrases);
            var eventPool = new[] { 100, 101, 102 };
            var rng = new Random(11);

            for (int i = 0; i < 50; i++)
            {
                int result = news.SelectPhrase(Outcome(true), QuietRaid(), rng, eventPool);
                CollectionAssert.Contains(eventPool, result, "이벤트 풀이 있으면 그 풀에서만 골라야 한다.");
            }
        }

        [Test]
        public void SelectPhrase_EventPoolNull_MatchesPreChangeBehaviour()
        {
            // eventPhraseIds를 명시하지 않는 것(기본값 null)이 Stage 7 5단계 이전의 4-인자 호출과
            // 완전히 같은 결과를 내야 한다 — 같은 시드로 두 방식을 나란히 돌려 값이 갈리지 않는지 확인한다.
            var phrases = new[]
            {
                new NewsPhraseEntry(10, NewsTopic.CombatSuccess),
                new NewsPhraseEntry(11, NewsTopic.CombatSuccess),
                new NewsPhraseEntry(12, NewsTopic.CombatSuccess),
            };
            var newsA = new NewsModel(phrases);
            var newsB = new NewsModel(phrases);
            var rngA = new Random(99);
            var rngB = new Random(99);

            for (int i = 0; i < 20; i++)
            {
                int withoutPool = newsA.SelectPhrase(Outcome(true), QuietRaid(), rngA);
                int withNullPool = newsB.SelectPhrase(Outcome(true), QuietRaid(), rngB, null);
                Assert.AreEqual(withoutPool, withNullPool);
            }
        }

        [Test]
        public void SelectPhrase_FiredEventHasEmptyPhrasePool_FallsBackToCombatTopicAndReturnsRealPhrase()
        {
            // ★ 이벤트가 발동했다는 사실(풀을 넘겼다는 것) 자체가 아니라, 그 풀이 비어 있는지가
            // 분기를 결정한다. 빈 리스트를 넘기면 (1)이 아니라 (2)/(3)로 떨어져야 한다.
            var phrases = new[] { new NewsPhraseEntry(5, NewsTopic.CombatFailure) };
            var news = new NewsModel(phrases);
            var rng = new Random(1);

            int result = news.SelectPhrase(Outcome(false), QuietRaid(), rng, Array.Empty<int>());

            Assert.AreEqual(5, result, "이벤트 풀이 비어 있으면 전투 토픽 경로로 떨어져 NoPhrase가 아닌 실제 문구를 돌려줘야 한다.");
        }

        [Test]
        public void SelectPhrase_TwoDifferentEventsSharingAPhraseId_BothCanProduceIt()
        {
            // §7 모호성 성질: Supply 이벤트와 Risk 이벤트가 phraseId 42를 공유하면, 어느 쪽이
            // 발동했든 같은 문구가 나올 수 있다 — 즉 문구만 보고는 어느 사건인지 알 수 없다.
            var news = new NewsModel(Array.Empty<NewsPhraseEntry>());
            var sharedPhraseId = 42;
            var supplyEventPool = new[] { sharedPhraseId };
            var riskEventPool = new[] { sharedPhraseId };
            var rng = new Random(5);

            int fromSupplyEvent = news.SelectPhrase(Outcome(true), QuietRaid(), rng, supplyEventPool);
            int fromRiskEvent = news.SelectPhrase(Outcome(true), QuietRaid(), rng, riskEventPool);

            Assert.AreEqual(sharedPhraseId, fromSupplyEvent);
            Assert.AreEqual(sharedPhraseId, fromRiskEvent);
            Assert.AreEqual(fromSupplyEvent, fromRiskEvent, "같은 문구가 서로 다른 두 사건에서 똑같이 나올 수 있어야 한다.");
        }

        [Test]
        public void SelectPhrase_EventPoolNonEmpty_CallsRngExactlyOnce()
        {
            var news = new NewsModel(Array.Empty<NewsPhraseEntry>());
            var rng = new CountingRandom();

            news.SelectPhrase(Outcome(true), QuietRaid(), rng, new[] { 100, 101 });

            Assert.AreEqual(1, rng.CallCount, "경우 (1): 이벤트 풀이 있으면 정확히 1회만 뽑아야 한다.");
        }

        [Test]
        public void SelectPhrase_EventPoolEmptyButCombatCandidatesExist_CallsRngExactlyOnce()
        {
            var phrases = new[] { new NewsPhraseEntry(0, NewsTopic.CombatSuccess) };
            var news = new NewsModel(phrases);
            var rng = new CountingRandom();

            news.SelectPhrase(Outcome(true), QuietRaid(), rng, Array.Empty<int>());

            Assert.AreEqual(1, rng.CallCount, "경우 (2): 이벤트 풀이 비었고 전투 후보가 있으면 정확히 1회만 뽑아야 한다.");
        }

        [Test]
        public void SelectPhrase_EventPoolEmptyAndNoCombatCandidates_CallsRngZeroTimes()
        {
            var news = new NewsModel(Array.Empty<NewsPhraseEntry>());
            var rng = new CountingRandom();

            int result = news.SelectPhrase(Outcome(true), QuietRaid(), rng, Array.Empty<int>());

            Assert.AreEqual(NewsModel.NoPhrase, result);
            Assert.AreEqual(0, rng.CallCount, "경우 (3): 이벤트 풀도 전투 후보도 없으면 rng를 부르지 않아야 한다.");
        }

        [Test]
        public void SelectPhrase_EventFiredButItsPoolIsEmpty_CallsRngExactlyOnceViaFallback()
        {
            // 경우 (4): "이벤트가 발동했다"는 사실이 있어도(빈 풀을 넘겨받는 형태로 표현) 전투
            // 후보로 떨어지고, 그 경로에서 정확히 1회만 뽑는다.
            var phrases = new[] { new NewsPhraseEntry(0, NewsTopic.CombatFailure) };
            var news = new NewsModel(phrases);
            var rng = new CountingRandom();

            news.SelectPhrase(Outcome(false), QuietRaid(), rng, Array.Empty<int>());

            Assert.AreEqual(1, rng.CallCount, "경우 (4): 발동한 이벤트의 문구 풀이 비어 있으면 (2)/(3)과 같은 호출 횟수를 따라야 한다.");
        }

        #endregion
    }
}
