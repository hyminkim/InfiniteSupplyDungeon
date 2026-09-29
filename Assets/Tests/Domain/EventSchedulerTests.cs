using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class EventSchedulerTests
    {
        // FixedRandom.AlwaysRoll(0) → roll = 0. eventDailyChancePerMyriad > 0이면 항상 0 < chance라 발동한다.
        // FixedRandom.AlwaysRoll(9999) → roll = 9999. chance가 9999 이하일 때만 미발동이다.
        // ⚠️ chance = 10000이면 9999 < 10000이라 **발동한다.** 게다가 FixedRandom은 maxValue를
        //    무시하므로 pick도 9999가 되어 definitions[9999]에서 터진다 — "미발동"을 노리는
        //    테스트는 chance를 10000 미만으로 두어야 한다.
        static EventDefinitionData SupplyEvent(int eventId, ItemId material, int intensityPercent, int durationTurns = 3, int[] phraseIds = null)
            => new EventDefinitionData(eventId, ShockVariable.Supply, material, intensityPercent, durationTurns, phraseIds);

        static EventDefinitionData DemandEvent(int eventId, ItemId product, int intensityPercent, int durationTurns = 3)
            => new EventDefinitionData(eventId, ShockVariable.Demand, product, intensityPercent, durationTurns, null);

        static EventDefinitionData RiskEvent(int eventId, int intensityPercent, int durationTurns = 3)
            => new EventDefinitionData(eventId, ShockVariable.Risk, ItemId.IronOre, intensityPercent, durationTurns, null);

        #region 빈 정의 목록

        [Test]
        public void Advance_EmptyDefinitions_NeverFires()
        {
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), null);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            Assert.AreEqual(EventScheduler.NoEvent, scheduler.FiredEventId);
        }

        [Test]
        public void SupplyMultiplierPercent_EmptyDefinitions_IsAlways100()
        {
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), null);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            foreach (var id in ItemIds.Materials)
                Assert.AreEqual(100, scheduler.SupplyMultiplierPercent(id));
        }

        [Test]
        public void Advance_EmptyDefinitions_ConsumesNoRngDraws()
        {
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), null);
            var rng = CountingRandom.AlwaysRoll(0);

            scheduler.Advance(rng);

            Assert.AreEqual(0, rng.CallCount,
                "아직 이벤트를 하나도 authoring하지 않은 테이블은 rng를 전혀 소비하면 안 된다 — " +
                "그렇지 않으면 나중에 이벤트를 채워 넣는 순간 그 전까지의 모든 시드 기반 결정성 결과가 바뀐다.");
        }

        #endregion

        #region 발동 확률

        [Test]
        public void Advance_ZeroChance_NeverFires()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, -30) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 0), defs);

            scheduler.Advance(FixedRandom.AlwaysRoll(0)); // roll = 0이어도 chance가 0이라 0 < 0은 거짓

            Assert.AreEqual(EventScheduler.NoEvent, scheduler.FiredEventId);
        }

        [Test]
        public void Advance_ChanceIsMax_FiresAndReportsEventId()
        {
            var defs = new[] { SupplyEvent(7, ItemId.IronOre, -30) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), defs);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            Assert.AreEqual(7, scheduler.FiredEventId);
        }

        #endregion

        #region ★ rng 호출 횟수 (결정성)

        [Test]
        public void Advance_WhenNothingFires_ConsumesExactlyTwoRngDraws()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, -30) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 0), defs);
            var rng = CountingRandom.AlwaysRoll(0);

            scheduler.Advance(rng);

            Assert.AreEqual(2, rng.CallCount,
                "발동 여부와 무관하게 Advance는 매일 정확히 2회 rng를 소비해야 한다 — 그렇지 않으면 같은 시드로도 이후 난수열이 갈라진다.");
        }

        [Test]
        public void Advance_WhenAnEventFires_ConsumesExactlyTwoRngDraws()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, -30) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), defs);
            var rng = CountingRandom.AlwaysRoll(0);

            scheduler.Advance(rng);

            Assert.AreEqual(2, rng.CallCount,
                "발동 여부와 무관하게 Advance는 매일 정확히 2회 rng를 소비해야 한다 — 그렇지 않으면 같은 시드로도 이후 난수열이 갈라진다.");
        }

        [Test]
        public void Advance_WhenConcurrentCapBlocksFiring_ConsumesExactlyTwoRngDraws()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, -30, durationTurns: 5) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000, maxConcurrentEvents: 1), defs);

            // 1일차: 상한(1) 도달할 때까지 발동시켜 둔다.
            scheduler.Advance(FixedRandom.AlwaysRoll(0));
            Assert.AreEqual(1, scheduler.ActiveCount);

            // 2일차: 상한에 막혀 발동하지 못해야 하지만, rng 호출 횟수는 여전히 2회여야 한다.
            var rng = CountingRandom.AlwaysRoll(0);
            scheduler.Advance(rng);

            Assert.AreEqual(EventScheduler.NoEvent, scheduler.FiredEventId);
            Assert.AreEqual(2, rng.CallCount,
                "발동 여부와 무관하게 Advance는 매일 정확히 2회 rng를 소비해야 한다 — 그렇지 않으면 같은 시드로도 이후 난수열이 갈라진다.");
        }

        #endregion

        #region 중첩 합산

        [Test]
        public void SupplyMultiplierPercent_TwoOverlappingEvents_SumsInPercentagePoints()
        {
            var defs = new[]
            {
                SupplyEvent(0, ItemId.IronOre, -30),
                SupplyEvent(1, ItemId.IronOre, -20),
            };
            var p = DomainTestFactory.Params(eventDailyChancePerMyriad: 10000, maxConcurrentEvents: 2);
            var scheduler = new EventScheduler(p, defs);

            // pick은 정의 배열에서 균등 추첨되므로, 둘 다 활성화되도록 이틀 연속 발동시킨다.
            scheduler.Advance(new SequenceRandom(0, 0)); // roll=0(발동), pick=0 → 이벤트 0
            scheduler.Advance(new SequenceRandom(0, 1)); // roll=0(발동), pick=1 → 이벤트 1

            Assert.AreEqual(2, scheduler.ActiveCount);
            // -30 + -20 = -50 → 100 - 50 = 50. (0.7 × 0.8 = 56%가 아니다 — 곱셈이 아니라 덧셈이다.)
            Assert.AreEqual(50, scheduler.SupplyMultiplierPercent(ItemId.IronOre));
        }

        [Test]
        public void SupplyMultiplierPercent_UnrelatedMaterial_StaysAt100()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, -30) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), defs);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            Assert.AreEqual(70, scheduler.SupplyMultiplierPercent(ItemId.IronOre));
            Assert.AreEqual(100, scheduler.SupplyMultiplierPercent(ItemId.Leather));
            Assert.AreEqual(100, scheduler.SupplyMultiplierPercent(ItemId.Herb));
        }

        #endregion

        #region 클램프

        [Test]
        public void SupplyMultiplierPercent_ClampsAtFloor()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, -1000) };
            var p = DomainTestFactory.Params(eventDailyChancePerMyriad: 10000);
            var scheduler = new EventScheduler(p, defs);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            Assert.AreEqual(p.EventSupplyFloorPercent, scheduler.SupplyMultiplierPercent(ItemId.IronOre));
        }

        [Test]
        public void SupplyMultiplierPercent_ClampsAtCeiling()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, 1000) };
            var p = DomainTestFactory.Params(eventDailyChancePerMyriad: 10000);
            var scheduler = new EventScheduler(p, defs);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            Assert.AreEqual(p.EventSupplyCeilingPercent, scheduler.SupplyMultiplierPercent(ItemId.IronOre));
        }

        #endregion

        #region 수요

        [Test]
        public void DemandMultiplierPercent_WorksIndependentlyOfSupply()
        {
            var defs = new[]
            {
                SupplyEvent(0, ItemId.IronOre, -30),
                DemandEvent(1, ItemId.IronSword, 25),
            };
            var p = DomainTestFactory.Params(eventDailyChancePerMyriad: 10000, maxConcurrentEvents: 2);
            var scheduler = new EventScheduler(p, defs);

            scheduler.Advance(new SequenceRandom(0, 0));
            scheduler.Advance(new SequenceRandom(0, 1));

            Assert.AreEqual(70, scheduler.SupplyMultiplierPercent(ItemId.IronOre));
            Assert.AreEqual(125, scheduler.DemandMultiplierPercent(ItemId.IronSword));
            Assert.AreEqual(100, scheduler.DemandMultiplierPercent(ItemId.LeatherArmor));
        }

        #endregion

        #region 위험도

        [Test]
        public void EffectiveRisk_NoActiveEvents_ReturnsInputUnchanged()
        {
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 0), null);

            scheduler.Advance(FixedRandom.AlwaysRoll(9999));

            Assert.AreEqual(500, scheduler.EffectiveRisk(500));
        }

        [Test]
        public void EffectiveRisk_IsCappedByEventRiskBonusCap()
        {
            var defs = new[] { RiskEvent(0, 100000) }; // 극단적으로 큰 intensity로 캡을 반드시 넘기게 한다
            var p = DomainTestFactory.Params(eventDailyChancePerMyriad: 10000);
            var scheduler = new EventScheduler(p, defs);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            int riskLevel = 1000000;
            int expected = riskLevel + p.EventRiskBonusCap;
            Assert.AreEqual(expected, scheduler.EffectiveRisk(riskLevel));
        }

        [Test]
        public void EffectiveRisk_IsPure_CallingTwiceGivesSameAnswer()
        {
            var defs = new[] { RiskEvent(0, 50) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), defs);
            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            int first = scheduler.EffectiveRisk(300);
            int second = scheduler.EffectiveRisk(300);

            Assert.AreEqual(first, second);
        }

        #endregion

        #region ★ 지속 턴

        [Test]
        public void Advance_DurationThreeTurns_AffectsExactlyThreeDaysThenExpires()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, -30, durationTurns: 3) };
            // chance를 5000으로 둔다 — roll 0이면 발동(0 < 5000), roll 9999면 미발동(9999 >= 5000)이라
            // 발동일과 미발동일을 같은 스케줄러에서 확정적으로 만들 수 있다. 10000으로 두면 roll 9999도
            // 발동 조건을 통과해 버린다(위 헤더 주석 참조).
            var p = DomainTestFactory.Params(eventDailyChancePerMyriad: 5000, maxConcurrentEvents: 1);
            var scheduler = new EventScheduler(p, defs);

            // 1일차: 발동. 이날부터 영향을 받는다.
            scheduler.Advance(FixedRandom.AlwaysRoll(0));
            Assert.AreEqual(70, scheduler.SupplyMultiplierPercent(ItemId.IronOre), "1일차(발동일)");

            // 2~4일차: roll 9999로 미발동을 강제한다. 새 발동 없이 이미 활성화된 이벤트의 지속만 본다.
            scheduler.Advance(FixedRandom.AlwaysRoll(9999));
            Assert.AreEqual(70, scheduler.SupplyMultiplierPercent(ItemId.IronOre), "2일차");

            scheduler.Advance(FixedRandom.AlwaysRoll(9999));
            Assert.AreEqual(70, scheduler.SupplyMultiplierPercent(ItemId.IronOre), "3일차(마지막 유효일)");

            // 4일차: 3턴을 다 썼으니 만료되어 원래대로 돌아간다.
            scheduler.Advance(FixedRandom.AlwaysRoll(9999));
            Assert.AreEqual(100, scheduler.SupplyMultiplierPercent(ItemId.IronOre), "4일차(만료 후 첫날)");
            Assert.AreEqual(0, scheduler.ActiveCount);
        }

        #endregion

        #region 동시 상한

        [Test]
        public void MaxConcurrentEvents_IsRespected()
        {
            var defs = new[]
            {
                SupplyEvent(0, ItemId.IronOre, -10, durationTurns: 10),
                SupplyEvent(1, ItemId.Leather, -10, durationTurns: 10),
                SupplyEvent(2, ItemId.Herb, -10, durationTurns: 10),
            };
            var p = DomainTestFactory.Params(eventDailyChancePerMyriad: 10000, maxConcurrentEvents: 2);
            var scheduler = new EventScheduler(p, defs);

            scheduler.Advance(new SequenceRandom(0, 0));
            scheduler.Advance(new SequenceRandom(0, 1));
            Assert.AreEqual(2, scheduler.ActiveCount);

            // 세 번째 발동 시도는 상한(2)에 막혀야 한다.
            scheduler.Advance(new SequenceRandom(0, 2));
            Assert.AreEqual(2, scheduler.ActiveCount);
            Assert.AreEqual(EventScheduler.NoEvent, scheduler.FiredEventId);
        }

        #endregion

        #region 문구

        [Test]
        public void FiredPhraseIds_WhenNothingFires_IsEmpty()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, -30, phraseIds: new[] { 1, 2 }) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 0), defs);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            Assert.AreEqual(0, scheduler.FiredPhraseIds.Count);
        }

        [Test]
        public void FiredPhraseIds_WhenEventFires_MatchesItsPhrasePool()
        {
            var defs = new[] { SupplyEvent(0, ItemId.IronOre, -30, phraseIds: new[] { 3, 4 }) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), defs);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            CollectionAssert.AreEqual(new[] { 3, 4 }, scheduler.FiredPhraseIds);
        }

        [Test]
        public void FiredAmbiguousPhraseIds_WhenEventFires_MatchesItsAmbiguousPool()
        {
            var defs = new[] { new EventDefinitionData(0, ShockVariable.Supply, ItemId.IronOre, -30, 3, new[] { 3, 4 }, new[] { 8, 9 }) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000), defs);

            scheduler.Advance(FixedRandom.AlwaysRoll(0));

            CollectionAssert.AreEqual(new[] { 8, 9 }, scheduler.FiredAmbiguousPhraseIds);
            CollectionAssert.AreEqual(new[] { 3, 4 }, scheduler.FiredPhraseIds);
        }

        [Test]
        public void FiredAmbiguousPhraseIds_DefaultsToEmpty_AndClearsWhenNothingFires()
        {
            var defs = new[] { new EventDefinitionData(0, ShockVariable.Supply, ItemId.IronOre, -30, 3, new[] { 3 }, new[] { 8 }) };
            var scheduler = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 5000, maxConcurrentEvents: 1), defs);
            Assert.AreEqual(0, scheduler.FiredAmbiguousPhraseIds.Count, "Advance 전에는 비어 있다");

            scheduler.Advance(FixedRandom.AlwaysRoll(0));
            Assert.AreEqual(1, scheduler.FiredAmbiguousPhraseIds.Count);

            scheduler.Advance(FixedRandom.AlwaysRoll(9999)); // 미발동
            Assert.AreEqual(0, scheduler.FiredAmbiguousPhraseIds.Count, "다음 Advance에서 미발동이면 비워진다");
        }

        [Test]
        public void EventDefinitionData_OmittedAmbiguousPhraseIds_IsEmptyArray()
        {
            var def = new EventDefinitionData(0, ShockVariable.Supply, ItemId.IronOre, -10, 1, new[] { 1 });

            Assert.AreEqual(0, def.AmbiguousPhraseIds.Length);
        }

        #endregion

        #region 생성자 검증

        [Test]
        public void EventDefinitionData_NegativeEventId_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new EventDefinitionData(-1, ShockVariable.Supply, ItemId.IronOre, -10, 1, null));
        }

        [Test]
        public void EventDefinitionData_DurationBelowOne_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new EventDefinitionData(0, ShockVariable.Supply, ItemId.IronOre, -10, 0, null));
        }

        [Test]
        public void EventDefinitionData_NullPhraseIds_BecomesEmptyArray()
        {
            var def = new EventDefinitionData(0, ShockVariable.Supply, ItemId.IronOre, -10, 1, null);

            Assert.AreEqual(0, def.PhraseIds.Length);
        }

        #endregion

        // pick 값을 순서대로 지정하고 싶을 때 쓴다: 첫 Next(10000) 호출은 roll, 두 번째 Next(int)
        // 호출은 pick이라는 EventScheduler.Advance의 호출 순서에 기대는 테스트 전용 rng다.
        sealed class SequenceRandom : Random
        {
            readonly int rollValue;
            readonly int pickValue;
            int calls;

            public SequenceRandom(int rollValue, int pickValue)
            {
                this.rollValue = rollValue;
                this.pickValue = pickValue;
            }

            public override int Next(int maxValue)
            {
                calls++;
                return calls == 1 ? rollValue : pickValue;
            }
        }
    }
}
