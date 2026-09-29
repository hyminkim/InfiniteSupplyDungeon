using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class CombatResolverTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        // N100 W60 A40에 식량을 다 먹여 CP_total = 1700이 되는 모험가.
        static AdventurerMarket FedMarket()
        {
            var market = new AdventurerMarket(P);
            market.AddRations(100);
            return market;
        }

        #region ★ 확률표

        // R = 0.5, 1.0, 1.5, 2.0, 3.0 에서의 (fail, success, great).
        [TestCase(0.5, 0.95, 0.05, 0.00)]
        [TestCase(1.0, 0.05, 0.95, 0.00)]
        [TestCase(1.5, 0.05, 0.75, 0.20)]
        [TestCase(2.0, 0.05, 0.55, 0.40)]
        [TestCase(3.0, 0.05, 0.55, 0.40)]
        public void ChancesAt_MatchesTheSpecTable(double ratio, double fail, double success, double great)
        {
            var c = CombatResolver.ChancesAt(ratio, P);

            Assert.AreEqual(fail, c.Fail, 1e-9, "fail");
            Assert.AreEqual(success, c.Success, 1e-9, "success");
            Assert.AreEqual(great, c.Great, 1e-9, "great");
            Assert.AreEqual(1.0, c.Fail + c.Success + c.Great, 1e-9);
        }

        [Test]
        public void ChancesAt_ZeroRatio_HitsFailCeiling()
        {
            var c = CombatResolver.ChancesAt(0.0, P);

            Assert.AreEqual(0.95, c.Fail, 1e-9);
            Assert.AreEqual(0.05, c.Success, 1e-9);
        }

        [Test]
        public void RaidChanceOf_ScalesWithDangerOverPower_AndIsCapped()
        {
            Assert.AreEqual(0.35, CombatResolver.RaidChanceOf(1600, 800, P), 1e-9); // 0.15 + 0.1 · 2
            Assert.AreEqual(0.80, CombatResolver.RaidChanceOf(1000000, 1, P), 1e-9);
        }

        #endregion

        #region 등급 판정

        [Test]
        public void Resolve_GradeFollowsTheFirstRoll()
        {
            var dungeon = new DungeonState(1700); // R = 1.0 → fail 0.05, great 0
            Assert.AreEqual(OutcomeGrade.Fail, CombatResolver.Resolve(FedMarket(), dungeon, new ResearchState(), null, new ScriptedRandom(0.04, 0.99), P).Grade);
            Assert.AreEqual(OutcomeGrade.Success, CombatResolver.Resolve(FedMarket(), dungeon, new ResearchState(), null, new ScriptedRandom(0.06, 0.99), P).Grade);

            var weak = new DungeonState(1000); // R = 1.7 → fail 0.05, great 0.28
            Assert.AreEqual(OutcomeGrade.GreatSuccess, CombatResolver.Resolve(FedMarket(), weak, new ResearchState(), null, new ScriptedRandom(0.06, 0.99), P).Grade);
            Assert.AreEqual(OutcomeGrade.Success, CombatResolver.Resolve(FedMarket(), weak, new ResearchState(), null, new ScriptedRandom(0.5, 0.99), P).Grade);
        }

        [Test]
        public void Resolve_ReportsInputsAndProbabilities()
        {
            var outcome = CombatResolver.Resolve(FedMarket(), new DungeonState(1700), new ResearchState(), null, new ScriptedRandom(0.5, 0.5), P);

            Assert.AreEqual(1700.0, outcome.CpTotal, 1e-9);
            Assert.AreEqual(1700, outcome.EffectiveDanger);
            Assert.AreEqual(1.0, outcome.Ratio, 1e-9);
            Assert.AreEqual(0.05, outcome.FailChance, 1e-9);
            Assert.AreEqual(0.95, outcome.SuccessChance, 1e-9);
            Assert.AreEqual(0.0, outcome.GreatChance, 1e-9);
            Assert.AreEqual(0.25, outcome.RaidChance, 1e-9, "0.15 + 0.1 · 1700/1700");
        }

        [Test]
        public void Resolve_RaidOnlyHappensOnFailAndOnlyWhenTheRaidRollHits()
        {
            var dungeon = new DungeonState(1700);
            var research = new ResearchState();

            var failAndHit = CombatResolver.Resolve(FedMarket(), dungeon, research, null, new ScriptedRandom(0.0, 0.0), P);
            var failAndMiss = CombatResolver.Resolve(FedMarket(), dungeon, research, null, new ScriptedRandom(0.0, 0.99), P);
            var winButRollHits = CombatResolver.Resolve(FedMarket(), dungeon, research, null, new ScriptedRandom(0.5, 0.0), P);

            Assert.AreEqual(OutcomeGrade.Fail, failAndHit.Grade);
            Assert.IsTrue(failAndHit.RaidTriggered);
            Assert.IsFalse(failAndMiss.RaidTriggered);
            Assert.AreEqual(OutcomeGrade.Success, winButRollHits.Grade);
            Assert.IsFalse(winButRollHits.RaidTriggered, "승리하면 습격 굴림이 나와도 습격은 없다");
        }

        [Test]
        public void Resolve_EventRiskShockRaisesEffectiveDanger_ButNotDangerItself()
        {
            var events = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000),
                new[] { new EventDefinitionData(0, ShockVariable.Risk, ItemId.IronOre, 50, 3, null) });
            events.Advance(FixedRandom.AlwaysRoll(0));
            var dungeon = new DungeonState(1600);

            var outcome = CombatResolver.Resolve(FedMarket(), dungeon, new ResearchState(), events, new Random(1), P);

            Assert.AreEqual(2400, outcome.EffectiveDanger);
            Assert.AreEqual(1600, dungeon.Danger);
        }

        [Test]
        public void Resolve_ZeroDanger_DoesNotDivideByZero()
        {
            var outcome = CombatResolver.Resolve(FedMarket(), new DungeonState(0), new ResearchState(), null, new Random(1), P);

            Assert.GreaterOrEqual(outcome.EffectiveDanger, 1);
            Assert.IsFalse(double.IsNaN(outcome.Ratio));
        }

        #endregion

        #region ★ rng 소비

        [Test]
        public void Resolve_ConsumesExactlyThreeDraws_ForEveryGradeAndRaidBranch()
        {
            // 서로 다른 R(=서로 다른 등급 분포)과 시드를 훑는다. 분기와 무관하게 3회여야 한다.
            foreach (long danger in new long[] { 300, 1700, 5000, 100000 })
            {
                for (int seed = 0; seed < 20; seed++)
                {
                    var rng = new DrawCountingRandom(seed);

                    CombatResolver.Resolve(FedMarket(), new DungeonState(danger), new ResearchState(), null, rng, P);

                    Assert.AreEqual(3, rng.Draws, $"danger {danger}, seed {seed}");
                }
            }
        }

        [Test]
        public void Resolve_LeavesTheStreamExactlyThreeStepsAhead()
        {
            foreach (long danger in new long[] { 300, 1700, 100000 })
            {
                var used = new Random(7);
                var reference = new Random(7);

                CombatResolver.Resolve(FedMarket(), new DungeonState(danger), new ResearchState(), null, used, P);
                reference.NextDouble();
                reference.NextDouble();
                reference.Next();

                Assert.AreEqual(reference.Next(), used.Next(), $"danger {danger}");
            }
        }

        [Test]
        public void Resolve_SameSeed_SameOutcomeAndLog()
        {
            var a = CombatResolver.Resolve(FedMarket(), new DungeonState(1700), new ResearchState(), null, new Random(11), P);
            var b = CombatResolver.Resolve(FedMarket(), new DungeonState(1700), new ResearchState(), null, new Random(11), P);

            Assert.AreEqual(a.Grade, b.Grade);
            Assert.AreEqual(a.Log.Count, b.Log.Count);
            for (int i = 0; i < a.Log.Count; i++)
            {
                Assert.AreEqual(a.Log.Rounds[i].AdventurerHp, b.Log.Rounds[i].AdventurerHp);
                Assert.AreEqual(a.Log.Rounds[i].MonsterHp, b.Log.Rounds[i].MonsterHp);
            }
        }

        #endregion

        #region 로그

        [TestCase(OutcomeGrade.GreatSuccess)]
        [TestCase(OutcomeGrade.Success)]
        [TestCase(OutcomeGrade.Fail)]
        public void CombatLog_EndsConsistentWithGrade_ForManySeedsAndInputs(OutcomeGrade grade)
        {
            foreach (double cp in new[] { 10.0, 850.0, 1700.0, 6000.0 })
            {
                foreach (int potions in new[] { 0, 3, 200 })
                {
                    for (int seed = 0; seed < 60; seed++)
                    {
                        var log = CombatLog.Generate(grade, cp, 1700, potions, new Random(seed));
                        string ctx = $"{grade} cp {cp} potions {potions} seed {seed}";

                        Assert.GreaterOrEqual(log.Count, 3, ctx);
                        Assert.LessOrEqual(log.Count, CombatLog.MaxRounds, ctx);

                        var last = log.Rounds[log.Count - 1];
                        switch (grade)
                        {
                            case OutcomeGrade.GreatSuccess:
                                Assert.AreEqual(0, last.MonsterHp, ctx);
                                Assert.Greater(last.AdventurerHp, 0, ctx);
                                break;
                            case OutcomeGrade.Success:
                                Assert.Greater(last.MonsterHp, 0, ctx);
                                Assert.Greater(last.AdventurerHp, 0, ctx);
                                break;
                            default:
                                Assert.AreEqual(0, last.AdventurerHp, ctx);
                                Assert.Greater(last.MonsterHp, 0, ctx);
                                break;
                        }

                        for (int i = 0; i < log.Count; i++)
                        {
                            var r = log.Rounds[i];
                            Assert.AreEqual(i + 1, r.Round, ctx);
                            Assert.IsTrue(r.AdventurerHp >= 0 && r.AdventurerHp <= 100, ctx);
                            Assert.IsTrue(r.MonsterHp >= 0 && r.MonsterHp <= 100, ctx);
                            if (i < log.Count - 1)
                            {
                                Assert.Greater(r.AdventurerHp, 0, ctx + " — 마지막 전에 쓰러지면 안 된다");
                                Assert.Greater(r.MonsterHp, 0, ctx + " — 마지막 전에 쓰러지면 안 된다");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void CombatLog_PotionsAreUsedOnlyWhenAvailable()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var none = CombatLog.Generate(OutcomeGrade.Fail, 100, 1700, 0, new Random(seed));
                foreach (var round in none.Rounds)
                    Assert.IsFalse(round.PotionUsed, $"seed {seed}");
            }
        }

        [Test]
        public void Resolve_LogEndsConsistentWithTheResolvedGrade()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var outcome = CombatResolver.Resolve(FedMarket(), new DungeonState(1700), new ResearchState(), null, new Random(seed), P);
                var last = outcome.Log.Rounds[outcome.Log.Count - 1];

                if (outcome.Grade == OutcomeGrade.Fail) Assert.AreEqual(0, last.AdventurerHp, $"seed {seed}");
                else Assert.Greater(last.AdventurerHp, 0, $"seed {seed}");
                if (outcome.Grade == OutcomeGrade.GreatSuccess) Assert.AreEqual(0, last.MonsterHp, $"seed {seed}");
                else Assert.Greater(last.MonsterHp, 0, $"seed {seed}");
            }
        }

        #endregion
    }
}
