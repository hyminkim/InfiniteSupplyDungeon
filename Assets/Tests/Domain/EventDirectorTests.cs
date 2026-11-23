using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 사건 레이어(명세 v1.1 §5.11 선정, §5.12 효과 적용)를 손으로 만든 작은 픽스처로 검증한다.
    // 실제 콘텐츠 표 기반 검증은 Tests/App의 EventDirectorRealDataTests가 맡는다.
    [TestFixture]
    public class EventDirectorTests
    {
        #region 픽스처 도우미

        internal static EventSpec Ev(string id, params EventCondition[] conditions) => new EventSpec(id, EventPriority.High, conditions);

        internal static EventCondition DayIs(int day) => new EventCondition(ConditionVariable.Day, ConditionOp.Equal, day, $"일차 = {day}");

        internal static EffectSpec Eff(string eventId, EffectKind kind, EffectTarget target, double value, int days)
            => new EffectSpec(eventId, kind, target, value < 0 ? EffectDirection.Decrease : EffectDirection.Increase, days, (float)value, "");

        internal static EffectSpec Mine(string eventId, ItemId raw, double value, int days = 2)
            => Eff(eventId, EffectKind.MiningYield, EffectTarget.OfItem(raw), value, days);

        internal static RumourSpec Rum(string id, params string[] events) => new RumourSpec(id, id + " text", RumourKind.Basic, events);

        internal static SimulationParameters Weights(params double[] weights) => new SimulationParameters { EventCountWeights = weights };

        internal static EventDirector Director(EventSpec[] events, EffectSpec[] effects, RumourSpec[] rumours, params double[] weights)
            => new EventDirector(events, effects, rumours, Weights(weights));

        // 서로 소문이 겹치지 않는 사건 n개(각자 소문 1개, 철광석 채굴량 -10%, 기간 days일). ID는 E1..En / R1..Rn.
        static (EventSpec[] events, EffectSpec[] effects, RumourSpec[] rumours) Independent(int n, int days)
        {
            var events = new List<EventSpec>();
            var effects = new List<EffectSpec>();
            var rumours = new List<RumourSpec>();
            for (int i = 1; i <= n; i++)
            {
                events.Add(Ev("E" + i));
                effects.Add(Mine("E" + i, ItemId.IronOre, -0.10, days));
                rumours.Add(Rum("R" + i, "E" + i));
            }
            return (events.ToArray(), effects.ToArray(), rumours.ToArray());
        }

        // 아침 한 번: 기간 차감·대기 효과 개시(BeginMorning) → 사건 선정(Advance). EconomySimulation.StartNextMorning과 같은 순서다.
        internal static void Morn(EventDirector director, int day, double danger, Random rng, double falseRate = 0)
        {
            director.BeginMorning();
            director.Advance(day, danger, rng, falseRate);
        }

        // 기간 1일짜리 사건이 "다음 선정 때 만료"되도록 아침을 두 번 굴린다(대기 → 개시 → 만료). 선정 규칙만 보는 테스트가 매일 풀이 가득 차 있다고 가정할 때 쓴다.
        internal static void MornDaily(EventDirector director, int day, double danger, Random rng, double falseRate = 0)
        {
            director.BeginMorning();
            Morn(director, day, danger, rng, falseRate);
        }

        // Morn 직후 대기 효과를 켠다 — "효과가 적용 중일 때의 배율"만 보고 싶은 테스트용.
        internal static void MornActive(EventDirector director, int day, double danger, Random rng, double falseRate = 0)
        {
            Morn(director, day, danger, rng, falseRate);
            director.BeginMorning();
        }

        static bool Shares(RumourSpec[] rumours, string a, string b)
            => rumours.Any(r => r.LinkedEventIds.Contains(a) && r.LinkedEventIds.Contains(b));

        #endregion

        #region 발생 수 추첨 (§5.11-2)

        [Test]
        public void EventCount_FollowsTheWeights()
        {
            var (events, effects, rumours) = Independent(5, 1); // 기간 1: 다음 날 시작 때 만료되므로 매일 풀이 가득 찬다.
            var director = Director(events, effects, rumours, 0.3, 0.4, 0.2, 0.1);
            var rng = new Random(7);

            var histogram = new int[4];
            const int days = 20000;
            for (int d = 0; d < days; d++)
            {
                MornDaily(director, 2, 250, rng);
                histogram[director.TodayEventIds.Count]++;
            }

            var expected = new[] { 0.3, 0.4, 0.2, 0.1 };
            for (int n = 0; n < 4; n++)
                Assert.AreEqual(expected[n], histogram[n] / (double)days, 0.015, $"N_evt = {n}");
        }

        [Test]
        public void EventCount_DegenerateWeights_AlwaysThatCount()
        {
            var (events, effects, rumours) = Independent(5, 1);
            var director = Director(events, effects, rumours, 0, 0, 1, 0);
            var rng = new Random(1);
            for (int d = 0; d < 200; d++)
            {
                MornDaily(director, 2, 250, rng);
                Assert.AreEqual(2, director.TodayEventIds.Count);
            }
        }

        [Test]
        public void Advance_DrawsExactlyOneCountPlusTwoPerPick()
        {
            var (events, effects, rumours) = Independent(5, 1);
            var director = Director(events, effects, rumours, 0.3, 0.4, 0.2, 0.1);
            var rng = new DrawCountingRandom(11);

            for (int d = 0; d < 300; d++)
            {
                int before = rng.Draws;
                MornDaily(director, 2, 250, rng);
                Assert.AreEqual(1 + 2 * director.TodayEventIds.Count, rng.Draws - before, $"day {d}");
            }
        }

        [Test]
        public void Advance_EmptyPool_DrawsOnlyTheCount()
        {
            var director = Director(new EventSpec[0], new EffectSpec[0], new RumourSpec[0], 0, 0, 0, 1);
            var rng = new DrawCountingRandom(1);

            MornDaily(director, 2, 250, rng);

            Assert.AreEqual(1, rng.Draws);
            Assert.AreEqual(0, director.TodayEventIds.Count);
        }

        #endregion

        #region 후보 풀과 소문 겹침 (§5.11-3, 4)

        [Test]
        public void Selection_NeverActivatesTwoEventsSharingARumour_AndNeverRepeatsAnActiveEvent()
        {
            // R1: E1,E2,E3 / R2: E3,E4 / R3: E5 / R4: E5,E6  — 소문 겹침이 사슬로 이어진다.
            var events = new[] { Ev("E1"), Ev("E2"), Ev("E3"), Ev("E4"), Ev("E5"), Ev("E6") };
            var days = new Dictionary<string, int> { { "E1", 2 }, { "E2", 3 }, { "E3", 1 }, { "E4", 2 }, { "E5", 4 }, { "E6", 2 } };
            var effects = events.Select(e => Mine(e.Id, ItemId.IronOre, -0.1, days[e.Id])).ToArray();
            var rumours = new[] { Rum("R1", "E1", "E2", "E3"), Rum("R2", "E3", "E4"), Rum("R3", "E5"), Rum("R4", "E5", "E6") };
            var director = Director(events, effects, rumours, 0.1, 0.3, 0.3, 0.3);
            var rng = new Random(3);

            int anyActive = 0;
            for (int d = 2; d < 5002; d++)
            {
                var before = director.ActiveEvents.Select(a => a.EventId).ToList();
                MornDaily(director, d, 250, rng);

                var active = director.ActiveEvents.Select(a => a.EventId).ToList();
                Assert.AreEqual(active.Count, active.Distinct().Count(), $"day {d}: 같은 사건이 둘 이상 적용 중");
                for (int i = 0; i < active.Count; i++)
                    for (int j = i + 1; j < active.Count; j++)
                        Assert.IsFalse(Shares(rumours, active[i], active[j]), $"day {d}: {active[i]} / {active[j]} 소문 겹침");

                // 오늘 새로 고른 사건은 어제까지 적용 중이던 사건(기간 차감 후에도 남은 것)과 겹치지 않는다.
                foreach (var picked in director.TodayEventIds)
                    foreach (var other in before.Where(b => active.Contains(b) && b != picked))
                        Assert.IsFalse(Shares(rumours, picked, other), $"day {d}: 새 {picked}가 적용 중 {other}와 소문 겹침");

                if (active.Count > 0) anyActive++;
            }
            Assert.Greater(anyActive, 1000, "테스트가 의미 있으려면 사건이 실제로 자주 적용 중이어야 한다");
        }

        [Test]
        public void Selection_PickedPairsNeverShareARumour()
        {
            var events = new[] { Ev("E1"), Ev("E2"), Ev("E3"), Ev("E4"), Ev("E5") };
            var effects = events.Select(e => Mine(e.Id, ItemId.IronOre, -0.1, 1)).ToArray();
            var rumours = new[] { Rum("R1", "E1", "E2"), Rum("R2", "E2", "E3"), Rum("R3", "E4") };
            var director = Director(events, effects, rumours, 0, 0, 0, 1);
            var rng = new Random(5);

            for (int d = 2; d < 2002; d++)
            {
                MornDaily(director, d, 250, rng);
                var ids = director.TodayEventIds;
                for (int i = 0; i < ids.Count; i++)
                    for (int j = i + 1; j < ids.Count; j++)
                        Assert.IsFalse(Shares(rumours, ids[i], ids[j]), $"day {d}: {ids[i]} / {ids[j]}");
            }
        }

        [Test]
        public void Selection_PoolRunsDry_StopsEarly()
        {
            // 셋이 한 소문을 공유 → 하나를 고르면 풀이 빈다. 발생 수 3이어도 1개.
            var events = new[] { Ev("E1"), Ev("E2"), Ev("E3") };
            var effects = events.Select(e => Mine(e.Id, ItemId.IronOre, -0.1)).ToArray();
            var director = Director(events, effects, new[] { Rum("R1", "E1", "E2", "E3") }, 0, 0, 0, 1);

            MornDaily(director, 2, 250, new Random(1));

            Assert.AreEqual(1, director.TodayEventIds.Count);
            Assert.AreEqual(1, director.TodayRumourIds.Count);
        }

        [Test]
        public void Selection_FewerEligibleEventsThanCount_PicksAllOfThem()
        {
            var (events, effects, rumours) = Independent(2, 2);
            var director = Director(events, effects, rumours, 0, 0, 0, 1);

            MornDaily(director, 2, 250, new Random(1));

            CollectionAssert.AreEquivalent(new[] { "E1", "E2" }, director.TodayEventIds);
        }

        [Test]
        public void Selection_AllEventsAreReachable_Uniformly()
        {
            var (events, effects, rumours) = Independent(4, 1);
            var director = Director(events, effects, rumours, 0, 1, 0, 0);
            var rng = new Random(9);

            var counts = new Dictionary<string, int>();
            const int days = 8000;
            for (int d = 0; d < days; d++)
            {
                MornDaily(director, 2, 250, rng);
                string id = director.TodayEventIds.Single();
                counts[id] = counts.TryGetValue(id, out int c) ? c + 1 : 1;
            }
            Assert.AreEqual(4, counts.Count);
            foreach (var kv in counts) Assert.AreEqual(0.25, kv.Value / (double)days, 0.03, kv.Key);
        }

        [Test]
        public void Selection_RespectsConditions()
        {
            var events = new[]
            {
                Ev("E1", DayIs(5)),
                Ev("E2", new EventCondition(ConditionVariable.Day, ConditionOp.AtLeast, 10, "일차 ≥ 10")),
                Ev("E3", new EventCondition(ConditionVariable.Danger, ConditionOp.AtLeast, 300, "D ≥ 300")),
                Ev("E4", DayIs(5), new EventCondition(ConditionVariable.Danger, ConditionOp.AtLeast, 300, "D ≥ 300")),
            };
            var effects = events.Select(e => Mine(e.Id, ItemId.IronOre, -0.1, 1)).ToArray();
            var rumours = events.Select(e => Rum("R" + e.Id, e.Id)).ToArray();
            var director = Director(events, effects, rumours, 0, 0, 0, 1);
            var rng = new Random(1);

            MornDaily(director, 4, 250, rng);
            Assert.AreEqual(0, director.TodayEventIds.Count, "day 4, D 250: 어느 조건도 아니다");

            MornDaily(director, 5, 250, rng);
            CollectionAssert.AreEquivalent(new[] { "E1" }, director.TodayEventIds);

            MornDaily(director, 5, 300, rng);
            CollectionAssert.AreEquivalent(new[] { "E1", "E3", "E4" }, director.TodayEventIds, "모든 조건을 만족해야 하는 E4는 두 조건 모두 필요하다");

            MornDaily(director, 10, 250, rng);
            CollectionAssert.AreEquivalent(new[] { "E2" }, director.TodayEventIds);
        }

        [Test]
        public void Selection_UnparsedCondition_NeverPicked()
        {
            var events = new[] { Ev("E1", EventCondition.Unparsed("뭔가 이상한 조건")) };
            var director = Director(events, new[] { Mine("E1", ItemId.IronOre, -0.1) }, new[] { Rum("R1", "E1") }, 0, 1, 0, 0);

            for (int d = 2; d < 50; d++) MornDaily(director, d, 250, new Random(d));

            Assert.AreEqual(0, director.TodayEventIds.Count);
            Assert.AreEqual(0, director.ActiveEvents.Count);
        }

        [Test]
        public void Selection_ExcludesEvt000_EvenWithNoConditionsAndAnEffect()
        {
            var events = new[] { Ev("EVT-000"), Ev("EVT-001"), Ev("EVT-002") };
            var effects = new[] { Mine("EVT-000", ItemId.IronOre, -0.1, 1), Mine("EVT-001", ItemId.IronOre, -0.1, 1), Mine("EVT-002", ItemId.IronOre, -0.1, 1) };
            var rumours = new[] { Rum("RUM-000", "EVT-000"), Rum("RUM-001", "EVT-001"), Rum("RUM-002", "EVT-002") };
            var director = Director(events, effects, rumours, 0, 0, 0, 1);
            var rng = new Random(2);

            for (int d = 2; d < 500; d++)
            {
                MornDaily(director, d, 250, rng);
                CollectionAssert.DoesNotContain(director.TodayEventIds, "EVT-000");
                CollectionAssert.AreEquivalent(new[] { "EVT-001", "EVT-002" }, director.TodayEventIds);
            }
        }

        [Test]
        public void Selection_EventsWithoutAPeriodicEffectOrWithoutARumour_AreNotInThePool()
        {
            var events = new[] { Ev("NOEFFECT"), Ev("NORUMOUR"), Ev("OK") };
            var effects = new[]
            {
                Eff("NOEFFECT", EffectKind.None, EffectTarget.OfScope(EffectScope.None), 0, 0),
                Mine("NORUMOUR", ItemId.IronOre, -0.1),
                Mine("OK", ItemId.IronOre, -0.1, 1),
            };
            var rumours = new[] { Rum("R1", "NOEFFECT"), Rum("R3", "OK") };
            var director = Director(events, effects, rumours, 0, 0, 0, 1);

            for (int d = 2; d < 100; d++)
            {
                MornDaily(director, d, 250, new Random(d));
                CollectionAssert.AreEqual(new[] { "OK" }, director.TodayEventIds);
            }
        }

        #endregion

        #region 소문 선택 (§5.11-5)

        [Test]
        public void RumourChoice_IsUniformAmongLinkedRumours_AndRecordedWithItsSpec()
        {
            var events = new[] { Ev("E1") };
            var effects = new[] { Mine("E1", ItemId.IronOre, -0.1, 1) };
            var rumours = new[] { Rum("A", "E1"), Rum("B", "E1"), Rum("C", "E1") };
            var director = Director(events, effects, rumours, 0, 1, 0, 0);
            var rng = new Random(4);

            var counts = new Dictionary<string, int>();
            const int days = 6000;
            for (int d = 0; d < days; d++)
            {
                MornDaily(director, 2, 250, rng);
                string id = director.TodayRumourIds.Single();
                counts[id] = counts.TryGetValue(id, out int c) ? c + 1 : 1;
                Assert.AreSame(director.RumourSpecOf(id), director.TodayRumourSpecs.Single());
            }
            Assert.AreEqual(3, counts.Count);
            foreach (var kv in counts) Assert.AreEqual(1.0 / 3, kv.Value / (double)days, 0.03, kv.Key);
        }

        [Test]
        public void RumourSpecOf_UnknownId_IsNull()
        {
            var director = Director(new[] { Ev("E1") }, new[] { Mine("E1", ItemId.IronOre, -0.1) }, new[] { Rum("A", "E1") }, 1, 0, 0, 0);

            Assert.IsNotNull(director.RumourSpecOf("A"));
            Assert.IsNull(director.RumourSpecOf("Z"));
            Assert.IsNull(director.RumourSpecOf(null));
        }

        [Test]
        public void StartDay1_ClearsWhateverWasChosenBefore()
        {
            var (events, effects, rumours) = Independent(3, 2);
            var director = Director(events, effects, rumours, 0, 0, 0, 1);
            MornDaily(director, 2, 250, new Random(1));
            Assert.AreEqual(3, director.TodayEventIds.Count);
            Assert.AreEqual(3, director.TodayRumourSpecs.Count);
            Assert.AreEqual(3, director.ActiveEvents.Count);

            director.StartDay1();

            Assert.AreEqual(0, director.TodayEventIds.Count);
            Assert.AreEqual(0, director.TodayRumourSpecs.Count);
            Assert.AreEqual(0, director.ActiveEvents.Count);
        }

        #endregion

        #region 1일 차 (§2.3)

        [Test]
        public void StartDay1_AnnouncesTheFixedEventAndRumour_WithNothingActive()
        {
            var events = new[] { Ev("EVT-000", DayIs(1)), Ev("EVT-001") };
            var effects = new[] { Eff("EVT-000", EffectKind.None, EffectTarget.OfScope(EffectScope.None), 0, 0), Mine("EVT-001", ItemId.IronOre, -0.1) };
            var rumours = new[] { Rum("RUM-000", "EVT-000"), Rum("RUM-001", "EVT-001") };
            var director = Director(events, effects, rumours, 0, 1, 0, 0);
            MornDaily(director, 2, 250, new Random(1)); // 이전 상태가 남아 있어도 StartDay1이 걷어 낸다.

            director.StartDay1();

            CollectionAssert.AreEqual(new[] { "EVT-000" }, director.TodayEventIds);
            CollectionAssert.AreEqual(new[] { "RUM-000" }, director.TodayRumourIds);
            Assert.AreEqual("RUM-000", director.TodayRumourSpecs.Single().Id);
            Assert.AreEqual(0, director.ActiveEvents.Count);
            Assert.AreEqual(1.0, director.Mining(ItemId.IronOre));
        }

        [Test]
        public void StartDay1_WithoutEvt000InTheData_AnnouncesNothing()
        {
            var director = Director(new[] { Ev("E1") }, new[] { Mine("E1", ItemId.IronOre, -0.1) }, new[] { Rum("R1", "E1") }, 1, 0, 0, 0);

            director.StartDay1();

            Assert.AreEqual(0, director.TodayEventIds.Count);
            Assert.AreEqual(0, director.TodayRumourIds.Count);
        }

        #endregion

        #region 적용 기간 (§5.12-3) — 경제 개편: 뽑은 날은 대기, 다음 날 아침부터 L일

        [Test]
        public void Duration_TwoDays_LagThenExactlyTwoDays()
        {
            // 조건 "일차 = 2": 처음 한 번만 발생한다. L = 2 → 효과는 3·4일 차에만 적용된다.
            var director = Director(new[] { Ev("E1", DayIs(2)) }, new[] { Mine("E1", ItemId.IronOre, -0.5, 2) }, new[] { Rum("R1", "E1") }, 0, 1, 0, 0);
            var rng = new Random(1);

            Morn(director, 2, 250, rng); // t = 2: 발생(대기)
            CollectionAssert.AreEqual(new[] { "E1" }, director.TodayEventIds);
            Assert.AreEqual(2, director.ActiveEvents.Single().RemainingDays, "등록일 남은 기간 = 2");
            Assert.AreEqual(1.0, director.Mining(ItemId.IronOre), "뽑은 날에는 효과가 없다");

            Morn(director, 3, 250, rng); // t+1 아침: 대기 효과 개시
            Assert.AreEqual(2, director.ActiveEvents.Single().RemainingDays);
            Assert.AreEqual(0.5, director.Mining(ItemId.IronOre), 1e-12);
            Assert.AreEqual(0, director.TodayEventIds.Count, "대기·적용 중 사건은 후보가 아니다");

            Morn(director, 4, 250, rng); // t+2 아침: 차감 후 1, 아직 적용 중
            Assert.AreEqual(1, director.ActiveEvents.Single().RemainingDays);
            Assert.AreEqual(0.5, director.Mining(ItemId.IronOre), 1e-12);

            Morn(director, 5, 250, rng); // t+3 아침: 차감 후 0 → 제거
            Assert.AreEqual(0, director.ActiveEvents.Count);
            Assert.AreEqual(1.0, director.Mining(ItemId.IronOre));
        }

        [Test]
        public void Duration_OneDay_AppliesOnlyOnTheDayAfterThePick()
        {
            var director = Director(new[] { Ev("E1", DayIs(2)) }, new[] { Mine("E1", ItemId.IronOre, -0.5, 1) }, new[] { Rum("R1", "E1") }, 0, 1, 0, 0);
            Morn(director, 2, 250, new Random(1));
            Assert.AreEqual(1.0, director.Mining(ItemId.IronOre), "뽑은 날은 대기");

            Morn(director, 3, 250, new Random(1));
            Assert.AreEqual(0.5, director.Mining(ItemId.IronOre), 1e-12, "다음 날 하루만 적용");

            Morn(director, 4, 250, new Random(1));
            Assert.AreEqual(0, director.ActiveEvents.Count);
            Assert.AreEqual(1.0, director.Mining(ItemId.IronOre));
        }

        [Test]
        public void Duration_ExpiredEvent_IsACandidateAgainOnTheSameMorning()
        {
            // 조건 없는 사건 하나, L = 2, 매일 1건 발생: 2일 차 발생(대기) → 3·4일 차 후보 아님 → 5일 차 만료 직후 다시 후보(§5.11-1).
            var director = Director(new[] { Ev("E1") }, new[] { Mine("E1", ItemId.IronOre, -0.5, 2) }, new[] { Rum("R1", "E1") }, 0, 1, 0, 0);
            var rng = new Random(1);

            Morn(director, 2, 250, rng);
            Assert.AreEqual(1, director.TodayEventIds.Count);
            Morn(director, 3, 250, rng);
            Assert.AreEqual(0, director.TodayEventIds.Count, "대기·적용 중이라 다시 뽑히지 않는다");
            Morn(director, 4, 250, rng);
            Assert.AreEqual(0, director.TodayEventIds.Count, "적용 중이라 다시 뽑히지 않는다");
            Morn(director, 5, 250, rng);
            CollectionAssert.AreEqual(new[] { "E1" }, director.TodayEventIds, "만료된 날부터 다시 후보");
            Assert.AreEqual(2, director.ActiveEvents.Single().RemainingDays, "새로 발생했으니 기간이 다시 2");
        }

        [Test]
        public void Duration_EventWithEffectsOfDifferentLengths_LastsAsLongAsTheLongestAndEndsEachEffectOnItsOwn()
        {
            var events = new[] { Ev("E1", DayIs(2)) };
            var effects = new[]
            {
                Mine("E1", ItemId.IronOre, -0.5, 1),
                Mine("E1", ItemId.Leather, -0.5, 3),
            };
            var director = Director(events, effects, new[] { Rum("R1", "E1") }, 0, 1, 0, 0);
            var rng = new Random(1);

            Morn(director, 2, 250, rng);
            Assert.AreEqual(3, director.ActiveEvents.Single().RemainingDays, "남은 기간 = 기간형 효과 적용 기간의 최댓값");
            Assert.AreEqual(1.0, director.Mining(ItemId.IronOre), "대기 중");

            Morn(director, 3, 250, rng); // 개시
            Assert.AreEqual(0.5, director.Mining(ItemId.IronOre), 1e-12);
            Assert.AreEqual(0.5, director.Mining(ItemId.Leather), 1e-12);

            Morn(director, 4, 250, rng);
            Assert.AreEqual(1.0, director.Mining(ItemId.IronOre), "짧은 효과는 먼저 끝난다");
            Assert.AreEqual(0.5, director.Mining(ItemId.Leather), 1e-12);
            Assert.AreEqual(2, director.ActiveEvents.Single().RemainingDays);

            Morn(director, 5, 250, rng);
            Assert.AreEqual(1, director.ActiveEvents.Single().RemainingDays);
            Morn(director, 6, 250, rng);
            Assert.AreEqual(0, director.ActiveEvents.Count);
            Assert.AreEqual(1.0, director.Mining(ItemId.Leather));
        }

        [Test]
        public void FalseRumour_RateOne_PublishesTheRumourButRegistersNoEffect()
        {
            var director = Director(new[] { Ev("E1", DayIs(2)) }, new[] { Mine("E1", ItemId.IronOre, -0.5, 2) }, new[] { Rum("R1", "E1") }, 0, 1, 0, 0);
            var rng = new Random(1);

            Morn(director, 2, 250, rng, 1.0);

            CollectionAssert.AreEqual(new[] { "E1" }, director.TodayEventIds, "사건은 뽑혔고");
            CollectionAssert.AreEqual(new[] { "R1" }, director.TodayRumourIds, "소문은 공시된다");
            CollectionAssert.AreEqual(new[] { "E1" }, director.TodayFalseEventIds);
            Assert.AreEqual(0, director.ActiveEvents.Count, "효과는 등록되지 않는다");
            Morn(director, 3, 250, rng, 1.0);
            Assert.AreEqual(1.0, director.Mining(ItemId.IronOre));
        }

        [Test]
        public void FalseRumour_RateZero_DrawsNoExtraRandomNumber()
        {
            var (events, effects, rumours) = Independent(3, 2);
            var plain = new DrawCountingRandom(5);
            var withZero = new DrawCountingRandom(5);
            var a = Director(events, effects, rumours, 0, 0, 1, 0);
            var b = Director(events, effects, rumours, 0, 0, 1, 0);

            a.Advance(2, 250, plain);
            b.Advance(2, 250, withZero, 0.0);

            Assert.AreEqual(plain.Draws, withZero.Draws);
            CollectionAssert.AreEqual(a.TodayEventIds, b.TodayEventIds);
        }

        [Test]
        public void FalseRumour_PositiveRate_DrawsOncePerPickedEvent()
        {
            var (events, effects, rumours) = Independent(3, 2);
            var zero = new DrawCountingRandom(5);
            var some = new DrawCountingRandom(5);
            var a = Director(events, effects, rumours, 0, 0, 1, 0);
            var b = Director(events, effects, rumours, 0, 0, 1, 0);

            a.Advance(2, 250, zero);
            b.Advance(2, 250, some, 0.1);

            Assert.AreEqual(2, a.TodayEventIds.Count);
            Assert.AreEqual(zero.Draws + 2, some.Draws, "뽑힌 사건 2건 × 판정 1회");
        }

        [Test]
        public void PendingEvent_StillBlocksItsConflictingEvents()
        {
            // E1·E2는 소문을 공유한다. E1이 대기 중인 동안 E2는 후보가 될 수 없다.
            var events = new[] { Ev("E1", DayIs(2)), Ev("E2", DayIs(3)) };
            var effects = new[] { Mine("E1", ItemId.IronOre, -0.5, 2), Mine("E2", ItemId.Leather, -0.5, 2) };
            var rumours = new[] { Rum("R12", "E1", "E2") };
            var director = Director(events, effects, rumours, 0, 1, 0, 0);
            var rng = new Random(1);

            Morn(director, 2, 250, rng);
            Morn(director, 3, 250, rng);

            Assert.AreEqual(0, director.TodayEventIds.Count, "E1이 적용 중이라 E2는 막힌다");
        }

        #endregion

        #region 곱 적용 (§5.12-1)

        [Test]
        public void NoActiveEvents_EveryMultiplierIsOne()
        {
            var director = Director(new[] { Ev("E1") }, new[] { Mine("E1", ItemId.IronOre, -0.5) }, new[] { Rum("R1", "E1") }, 1, 0, 0, 0);

            foreach (var raw in ItemIds.Materials)
            {
                Assert.AreEqual(1.0, director.Mining(raw));
                Assert.AreEqual(1.0, director.GuildOutput(raw));
            }
            foreach (var product in ItemIds.Products) Assert.AreEqual(1.0, director.Inflow(product));
            Assert.AreEqual(1.0, director.Break(ItemId.IronSword));
            Assert.AreEqual(1.0, director.Break(ItemId.LeatherArmor));
            Assert.AreEqual(1.0, director.Fatigue());
        }

        [Test]
        public void Stacking_SameKindAndTarget_Multiplies()
        {
            // 철광석 채굴량 -30%와 +20%가 겹치면 0.7 × 1.2 = 0.84 (§5.12-1 예시).
            var events = new[] { Ev("E1"), Ev("E2") };
            var effects = new[] { Mine("E1", ItemId.IronOre, -0.30), Mine("E2", ItemId.IronOre, 0.20) };
            var rumours = new[] { Rum("R1", "E1"), Rum("R2", "E2") };
            var director = Director(events, effects, rumours, 0, 0, 1, 0);

            MornActive(director, 2, 250, new Random(1));

            Assert.AreEqual(2, director.ActiveEvents.Count);
            Assert.AreEqual(0.84, director.Mining(ItemId.IronOre), 1e-9);
            Assert.AreEqual(1.0, director.Mining(ItemId.Leather), "다른 대상에는 영향이 없다");
            Assert.AreEqual(1.0, director.GuildOutput(ItemId.IronOre), "다른 종류에는 영향이 없다");
        }

        [Test]
        public void Clamp_ThreeHalvingsGiveOneEighth_AndMinusHundredPercentGivesZero()
        {
            var events = new[] { Ev("E1"), Ev("E2"), Ev("E3") };
            var effects = events.Select(e => Mine(e.Id, ItemId.IronOre, -0.5)).ToArray();
            var rumours = events.Select(e => Rum("R" + e.Id, e.Id)).ToArray();
            var three = Director(events, effects, rumours, 0, 0, 0, 1);
            MornActive(three, 2, 250, new Random(1));
            Assert.AreEqual(3, three.ActiveEvents.Count);
            Assert.AreEqual(0.125, three.Mining(ItemId.IronOre), 1e-12);

            var zero = Director(new[] { Ev("Z") }, new[] { Mine("Z", ItemId.Herb, -1.0) }, new[] { Rum("RZ", "Z") }, 0, 1, 0, 0);
            MornActive(zero, 2, 250, new Random(1));
            Assert.AreEqual(0.0, zero.Mining(ItemId.Herb));
        }

        [Test]
        public void Clamp_FactorsBelowMinusHundredPercent_NeverGoNegative()
        {
            var director = Director(new[] { Ev("Z") }, new[] { Mine("Z", ItemId.Herb, -1.5) }, new[] { Rum("RZ", "Z") }, 0, 1, 0, 0);
            MornActive(director, 2, 250, new Random(1));

            Assert.AreEqual(0.0, director.Mining(ItemId.Herb));
        }

        [Test]
        public void Accessors_RouteEachKindAndTargetToTheRightMultiplier()
        {
            var events = new[] { Ev("E1") };
            var effects = new[]
            {
                Mine("E1", ItemId.ManaStone, -0.10),
                Eff("E1", EffectKind.GuildOutput, EffectTarget.OfItem(ItemId.Foodstuff), 0.25, 2),
                Eff("E1", EffectKind.EquipmentBreakRate, EffectTarget.OfItem(ItemId.IronSword), 0.50, 2),
                Eff("E1", EffectKind.ExpeditionFatigue, EffectTarget.OfScope(EffectScope.Expedition), -0.20, 2),
                Eff("E1", EffectKind.ProductInflow, EffectTarget.OfItem(ItemId.Potion), 1.0, 2),
            };
            var director = Director(events, effects, new[] { Rum("R1", "E1") }, 0, 1, 0, 0);
            MornActive(director, 2, 250, new Random(1));

            Assert.AreEqual(0.9, director.Mining(ItemId.ManaStone), 1e-12, "마석도 품목 대상이다");
            Assert.AreEqual(1.0, director.Mining(ItemId.IronOre));
            Assert.AreEqual(1.25, director.GuildOutput(ItemId.Foodstuff), 1e-12);
            Assert.AreEqual(1.0, director.GuildOutput(ItemId.ManaStone));
            Assert.AreEqual(1.5, director.Break(ItemId.IronSword), 1e-12);
            Assert.AreEqual(1.0, director.Break(ItemId.LeatherArmor));
            Assert.AreEqual(0.8, director.Fatigue(), 1e-12);
            Assert.AreEqual(2.0, director.Inflow(ItemId.Potion), 1e-12);
            Assert.AreEqual(1.0, director.Inflow(ItemId.Rations));
        }

        [Test]
        public void Multiplier_UsesTheDecimalValue_SoMinusThirtyPercentIsExactlyPointSeven()
        {
            var director = Director(new[] { Ev("E1") }, new[] { Mine("E1", ItemId.IronOre, -0.3) }, new[] { Rum("R1", "E1") }, 0, 1, 0, 0);
            MornActive(director, 2, 250, new Random(1));

            Assert.AreEqual(0.7, director.Mining(ItemId.IronOre), 0.0, "float -0.3f가 -0.30000001...로 번지지 않는다");
        }

        #endregion

        #region 결정성

        [Test]
        public void SameSeed_SameSelections_DifferentSeed_Differs()
        {
            var (events, effects, rumours) = Independent(6, 2);
            string Run(int seed)
            {
                var director = Director(events, effects, rumours, 0.3, 0.4, 0.2, 0.1);
                var rng = new Random(seed);
                var log = new List<string>();
                for (int d = 2; d < 400; d++)
                {
                    MornActive(director, d, 250, rng);
                    log.Add(string.Join(",", director.TodayEventIds) + "/" + string.Join(",", director.TodayRumourIds));
                }
                return string.Join(";", log);
            }

            Assert.AreEqual(Run(42), Run(42));
            Assert.AreNotEqual(Run(42), Run(43));
        }

        #endregion

        #region 구성 검증

        [Test]
        public void Ctor_InstantEffect_IsRejectedWithNotSupported()
        {
            var events = new[] { Ev("E1") };
            var instant = new EffectSpec("E1", EffectKind.DungeonDanger, EffectTarget.OfScope(EffectScope.Dungeon), EffectDirection.Increase, 0, 0.1f, "");

            var ex = Assert.Throws<NotSupportedException>(() =>
                new EventDirector(events, new[] { instant }, new[] { Rum("R1", "E1") }, Weights(0.3, 0.4, 0.2, 0.1)));
            StringAssert.Contains("E1", ex.Message);
            StringAssert.Contains("DungeonDanger", ex.Message);
        }

        [TestCase(EffectKind.AdventurerPopulation)]
        [TestCase(EffectKind.AdventurerFunds)]
        [TestCase(EffectKind.GuildGold)]
        [TestCase(EffectKind.DangerRecovery)]
        [TestCase(EffectKind.MagicStoneExchangeRate)]
        [TestCase(EffectKind.PopulationGrowth)]
        [TestCase(EffectKind.PurchasePriority)]
        public void Ctor_EveryUnimplementedKind_IsRejected(EffectKind kind)
        {
            var effect = new EffectSpec("E1", kind, EffectTarget.OfScope(EffectScope.Guild), EffectDirection.Increase, 2, 0.1f, "");

            Assert.Throws<NotSupportedException>(() =>
                new EventDirector(new[] { Ev("E1") }, new[] { effect }, new[] { Rum("R1", "E1") }, Weights(0.3, 0.4, 0.2, 0.1)));
        }

        [Test]
        public void Ctor_RejectsBrokenData()
        {
            var w = Weights(0.3, 0.4, 0.2, 0.1);
            var ok = new[] { Ev("E1") };

            Assert.Throws<ArgumentException>(() => new EventDirector(new[] { Ev("E1"), Ev("E1") }, new EffectSpec[0], new RumourSpec[0], w), "중복 사건 ID");
            Assert.Throws<ArgumentException>(() => new EventDirector(ok, new[] { Mine("NOPE", ItemId.IronOre, -0.1) }, new RumourSpec[0], w), "없는 사건의 효과");
            Assert.Throws<ArgumentException>(() => new EventDirector(ok, new EffectSpec[0], new[] { Rum("R1", "NOPE") }, w), "없는 사건을 가리키는 소문");
            Assert.Throws<ArgumentException>(() => new EventDirector(ok, new[] { Mine("E1", ItemId.IronSword, -0.1) }, new RumourSpec[0], w), "완제품에 채굴량");
            Assert.Throws<ArgumentException>(() => new EventDirector(ok, new[] { Mine("E1", ItemId.IronOre, -0.1, 0) }, new RumourSpec[0], w), "기간 0인 기간형");
            Assert.Throws<ArgumentException>(() => new EventDirector(ok, new[] { Eff("E1", EffectKind.EquipmentBreakRate, EffectTarget.OfItem(ItemId.Potion), 0.1, 2) },
                new RumourSpec[0], w), "포션 파손율");
            Assert.Throws<ArgumentException>(() => new EventDirector(ok, new[] { Eff("E1", EffectKind.ExpeditionFatigue, EffectTarget.OfScope(EffectScope.Guild), 0.1, 2) },
                new RumourSpec[0], w), "길드 피로도");
            Assert.Throws<ArgumentException>(() => new EventDirector(ok, new EffectSpec[0], new RumourSpec[0], Weights(0.5, 0.5)), "발생 수 가중치 칸 수");
            Assert.Throws<ArgumentException>(() => new EventDirector(ok, new EffectSpec[0], new RumourSpec[0], Weights(0, 0, 0, 0)), "가중치 합 0");
            Assert.Throws<ArgumentNullException>(() => new EventDirector(null, new EffectSpec[0], new RumourSpec[0], w));
        }

        [Test]
        public void Ctor_EffectNone_IsAccepted()
        {
            var effects = new[] { Eff("EVT-000", EffectKind.None, EffectTarget.OfScope(EffectScope.None), 0, 0) };

            Assert.DoesNotThrow(() => Director(new[] { Ev("EVT-000", DayIs(1)) }, effects, new[] { Rum("RUM-000", "EVT-000") }, 0.3, 0.4, 0.2, 0.1));
        }

        #endregion
    }
}
