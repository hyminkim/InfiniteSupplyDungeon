using System;
using System.Linq;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using NUnit.Framework;
using UnityEngine;

namespace InfiniteSupplyDungeon.Tests.App
{
    public class EventTableConverterTests
    {
        EventTable table;

        [SetUp]
        public void SetUp() => table = ScriptableObject.CreateInstance<EventTable>();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(table);

        [Test]
        public void DefaultTable_ConvertsPhrases_WithIndexAsPhraseId()
        {
            var phrases = EventTableConverter.ToNewsPhrases(table);

            Assert.AreEqual(25, phrases.Length);
            for (int i = 0; i < phrases.Length; i++)
            {
                Assert.AreEqual(i, phrases[i].PhraseId);
                Assert.AreEqual(table.Phrases[i].source, phrases[i].Source, $"[{i}].Source");
                Assert.AreEqual(table.Phrases[i].topics, phrases[i].Topics, $"[{i}].Topics");
            }

            // 눈으로 확인하는 표본.
            Assert.AreEqual(RumourSource.GuildInformant, phrases[0].Source);
            Assert.AreEqual(NewsTopic.SupplyUp, phrases[0].Topics);
            Assert.AreEqual(NewsTopic.SupplyUp | NewsTopic.SupplyDown, phrases[6].Topics);
            Assert.AreEqual(RumourSource.Tavern, phrases[7].Source);
            Assert.AreEqual(NewsTopic.CashPoor | NewsTopic.Threat, phrases[13].Topics);
            Assert.AreEqual(NewsTopic.None, phrases[15].Topics, "이벤트 전용 문구는 토픽이 없다.");
        }

        [Test]
        public void DefaultTable_ConvertsEvents_WithResolvedPhraseIndices()
        {
            var events = EventTableConverter.ToEventDefinitions(table);

            Assert.AreEqual(7, events.Length);
            for (int i = 0; i < events.Length; i++) Assert.AreEqual(i, events[i].EventId);

            var collapse = events[0];
            Assert.AreEqual(ShockVariable.Supply, collapse.Variable);
            Assert.AreEqual(ItemId.IronOre, collapse.TargetItem);
            Assert.AreEqual(-40, collapse.IntensityPercent);
            Assert.AreEqual(3, collapse.DurationTurns);
            CollectionAssert.AreEqual(new[] { 15 }, collapse.PhraseIds);
            CollectionAssert.AreEqual(new[] { 22 }, collapse.AmbiguousPhraseIds);

            Assert.AreEqual(0, events[3].AmbiguousPhraseIds.Length, "약초 만개에는 모호한 문구가 없다.");
            Assert.AreEqual(ShockVariable.Demand, events[4].Variable);
            Assert.AreEqual(ShockVariable.Risk, events[5].Variable);
            Assert.AreEqual(ShockVariable.Risk, events[6].Variable);
        }

        [Test]
        public void EveryEventPhrase_IsAValidIndex()
        {
            int phraseCount = table.Phrases.Count;
            foreach (var evt in EventTableConverter.ToEventDefinitions(table))
                foreach (int id in evt.PhraseIds.Concat(evt.AmbiguousPhraseIds))
                    Assert.That(id, Is.InRange(0, phraseCount - 1), $"event {evt.EventId}");
        }

        [Test]
        public void UnknownPhraseId_Throws_NamingEventAndPhrase()
        {
            table.Events[2].phraseIds.Add("no_such_phrase");

            var e = Assert.Throws<ArgumentException>(() => EventTableConverter.ToEventDefinitions(table));
            StringAssert.Contains("hunt_ban", e.Message);
            StringAssert.Contains("no_such_phrase", e.Message);
        }

        [Test]
        public void UnknownAmbiguousPhraseId_Throws()
        {
            table.Events[0].ambiguousPhraseIds.Add("no_such_phrase");

            Assert.Throws<ArgumentException>(() => EventTableConverter.ToEventDefinitions(table));
        }

        [Test]
        public void DefaultPhrases_CoverEverySituation()
        {
            var phrases = EventTableConverter.ToNewsPhrases(table);

            foreach (var topic in new[] { NewsTopic.SupplyUp, NewsTopic.SupplyDown, NewsTopic.SupplySteady })
                Assert.IsTrue(phrases.Any(p => p.Source == RumourSource.GuildInformant && (p.Topics & topic) != 0), $"길드 정보원에 {topic} 문구가 없다.");
            foreach (var topic in new[] { NewsTopic.Threat, NewsTopic.Calm })
                Assert.IsTrue(phrases.Any(p => p.Source == RumourSource.Tavern && (p.Topics & topic) != 0), $"주점에 {topic} 문구가 없다.");
        }

        [Test]
        public void PhraseTextOf_ReturnsTextOrPlaceholder()
        {
            Assert.AreEqual("땅이 흔들립니다.", table.PhraseTextOf(22));
            Assert.AreEqual("#99", table.PhraseTextOf(99));
            Assert.AreEqual("#-1", table.PhraseTextOf(-1));
        }

        [Test]
        public void NullTable_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => EventTableConverter.ToNewsPhrases(null));
            Assert.Throws<ArgumentNullException>(() => EventTableConverter.ToEventDefinitions(null));
        }
    }
}
