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
    }
}
