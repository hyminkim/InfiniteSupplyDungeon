using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class DungeonStateTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        #region Regen

        [Test]
        public void Regen_IsBasePlusGammaTimesDay()
        {
            Assert.AreEqual(102, DungeonState.Regen(1, P));
            Assert.AreEqual(120, DungeonState.Regen(10, P));
            Assert.AreEqual(300, DungeonState.Regen(100, P));
        }

        [Test]
        public void Regenerate_AddsRegenOfTheGivenDay()
        {
            var dungeon = new DungeonState(1000);

            dungeon.Regenerate(10, P);

            Assert.AreEqual(1120, dungeon.Danger);
        }

        #endregion

        #region 승리 시 감소

        [Test]
        public void ApplyOutcome_ReducesDangerByGradeRate()
        {
            // DangerReductionOnFail의 기본값은 Step 4에서 0.05로 바뀌었다 — 기획서 값(0)을 명시적으로 고정한다.
            var spec = new SimulationParameters { DangerReductionOnFail = 0 };
            var great = new DungeonState(1000);
            var success = new DungeonState(1000);
            var fail = new DungeonState(1000);

            great.ApplyOutcome(OutcomeGrade.GreatSuccess, spec);
            success.ApplyOutcome(OutcomeGrade.Success, spec);
            fail.ApplyOutcome(OutcomeGrade.Fail, spec);

            Assert.AreEqual(800, great.Danger);
            Assert.AreEqual(900, success.Danger);
            Assert.AreEqual(1000, fail.Danger, "실패하면 위험도는 그대로다.");
        }

        [Test]
        public void ApplyOutcome_FloorsTheReduction()
        {
            var dungeon = new DungeonState(1005);

            dungeon.ApplyOutcome(OutcomeGrade.Success, P); // floor(100.5) = 100

            Assert.AreEqual(905, dungeon.Danger);
        }

        [Test]
        public void Constructor_UsesInitialDangerFromParameters()
        {
            Assert.AreEqual(P.InitialDanger, new DungeonState(P).Danger);
        }

        [Test]
        public void Constructor_NegativeDanger_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DungeonState(-1));
        }

        #endregion

        #region 공급

        [Test]
        public void ProduceSupply_ConsumesExactlyFourDraws_RegardlessOfDangerOrEvents()
        {
            foreach (long danger in new long[] { 0, 1600, 5000000 })
            {
                var rng = new DrawCountingRandom(1);

                new DungeonState(danger).ProduceSupply(1.0, rng, null, P);

                Assert.AreEqual(4, rng.Draws, $"danger {danger}");
            }
        }

        [Test]
        public void ProduceSupply_EqualWeights_SplitsValueByBasePrice()
        {
            // 네 번 모두 0.5 → w_i가 전부 같다 → 비율 0.25. value = 1600 → 재료당 400골드어치.
            var dungeon = new DungeonState(1600);

            var supply = dungeon.ProduceSupply(1.0, new ScriptedRandom(0.5), null, P);

            Assert.AreEqual(40, supply[ItemId.IronOre]);   // 400 / 10
            Assert.AreEqual(33, supply[ItemId.Leather]);   // 400 / 12 = 33.3 → 내림
            Assert.AreEqual(50, supply[ItemId.Herb]);      // 400 / 8
            Assert.AreEqual(80, supply[ItemId.Foodstuff]); // 400 / 5
        }

        [Test]
        public void ProduceSupply_GradeMultiplierScalesValue()
        {
            var dungeon = new DungeonState(1600);

            var great = dungeon.ProduceSupply(P.SupplyMultOf(OutcomeGrade.GreatSuccess), new ScriptedRandom(0.5), null, P);
            var fail = dungeon.ProduceSupply(P.SupplyMultOf(OutcomeGrade.Fail), new ScriptedRandom(0.5), null, P);

            Assert.AreEqual(60, great[ItemId.IronOre]); // 2400 · 0.25 / 10
            Assert.AreEqual(20, fail[ItemId.IronOre]);  // 800 · 0.25 / 10
        }

        [Test]
        public void ProduceSupply_SupplyShockScalesOnlyItsMaterial()
        {
            var events = new EventScheduler(DomainTestFactory.Params(eventDailyChancePerMyriad: 10000),
                new[] { new EventDefinitionData(0, ShockVariable.Supply, ItemId.IronOre, -50, 3, null) });
            events.Advance(FixedRandom.AlwaysRoll(0));
            var dungeon = new DungeonState(1600);

            var supply = dungeon.ProduceSupply(1.0, new ScriptedRandom(0.5), events, P);

            Assert.AreEqual(20, supply[ItemId.IronOre], "40 · 50%");
            Assert.AreEqual(33, supply[ItemId.Leather]);
        }

        [Test]
        public void ProduceSupply_ZeroDanger_YieldsNothing()
        {
            var supply = new DungeonState(0).ProduceSupply(1.0, new Random(3), null, P);

            Assert.IsTrue(supply.IsEmpty);
        }

        [Test]
        public void ProduceSupply_SameSeed_SameSupply_AndValueNeverExceedsBudget()
        {
            var dungeon = new DungeonState(1600);

            var a = dungeon.ProduceSupply(1.0, new Random(42), null, P);
            var b = dungeon.ProduceSupply(1.0, new Random(42), null, P);

            long value = 0;
            foreach (var m in ItemIds.Materials)
            {
                Assert.AreEqual(a[m], b[m]);
                value += (long)a[m] * P.BaseBuyPriceOf(m);
            }
            Assert.LessOrEqual(value, 1600, "내림이라 공급 총가치는 던전 위험도 · SupplyValueRate를 넘지 않는다.");
        }

        [Test]
        public void ProduceSupply_ReturnedTallyIsNotAffectedByLaterCalls()
        {
            var dungeon = new DungeonState(1600);
            var first = dungeon.ProduceSupply(1.0, new ScriptedRandom(0.5), null, P);
            int ore = first[ItemId.IronOre];

            dungeon.ProduceSupply(0.5, new ScriptedRandom(0.5), null, P); // 내부 누산기를 재사용한다

            Assert.AreEqual(ore, first[ItemId.IronOre]);
        }

        #endregion
    }
}
