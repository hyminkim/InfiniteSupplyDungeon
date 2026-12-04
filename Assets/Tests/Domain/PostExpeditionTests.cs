using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.9 원정 후처리.
    [TestFixture]
    public class PostExpeditionTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        #region 장비 파손 (개별 베르누이)

        [Test]
        public void Break_EachItemRollsIndependently_StrictlyLessThanTheRate()
        {
            // 철검 3자루, 파손율 0.08: 0.05 → 파손, 0.08 → 아님(엄격한 <), 0.5 → 아님
            var rng = new ScriptedRandom(0.05, 0.08, 0.5);

            Assert.AreEqual(1, PostExpedition.BreakCount(3, 0.08, 1.0, rng));
        }

        [Test]
        public void Break_DrawsExactlyOnePerEquippedItem_EvenAtZeroRate()
        {
            var rng = new DrawCountingRandom(1);

            PostExpedition.BreakCount(20, 0.0, 1.0, rng);

            Assert.AreEqual(20, rng.Draws);
        }

        [Test]
        public void Break_EffectMultipliesTheRate_CappedAtOne()
        {
            Assert.AreEqual(1, PostExpedition.BreakCount(1, 0.08, 2.0, new ScriptedRandom(0.15)), "0.08 × 2 = 0.16 > 0.15");
            Assert.AreEqual(0, PostExpedition.BreakCount(1, 0.08, 0.5, new ScriptedRandom(0.05)), "0.08 × 0.5 = 0.04 < 0.05");
            Assert.AreEqual(5, PostExpedition.BreakCount(5, 0.08, 20.0, new ScriptedRandom(0.999)), "상한 1.0 — 항상 파손(NextDouble은 1 미만)");
            Assert.AreEqual(0, PostExpedition.BreakCount(5, 0.08, 0.0, new ScriptedRandom(0.0)), "배율 0이면 절대 안 깨진다(0 < 0 거짓)");
        }

        [Test]
        public void Break_NoEquipment_NoBreakage_NoDraws()
        {
            var rng = new DrawCountingRandom(1);

            Assert.AreEqual(0, PostExpedition.BreakCount(0, 1.0, 1.0, rng));
            Assert.AreEqual(0, rng.Draws);
        }

        [Test]
        public void Break_AverageMatchesTheRate_OverManyTrials()
        {
            var rng = new Random(99);
            int total = 0;
            for (int i = 0; i < 2000; i++) total += PostExpedition.BreakCount(20, 0.08, 1.0, rng);

            Assert.AreEqual(1.6, total / 2000.0, 0.1, "E[파손] = 20 × 0.08 = 1.6자루 (§5.9-1)");
        }

        #endregion

        #region 습격 판정

        [Test]
        public void Raid_OnlyAFailureCanBeRaided()
        {
            var rng = new DrawCountingRandom(1);

            Assert.IsFalse(PostExpedition.RollRaid(OutcomeGrade.Success, 1.0, rng));
            Assert.IsFalse(PostExpedition.RollRaid(OutcomeGrade.GreatSuccess, 1.0, rng));
            Assert.AreEqual(0, rng.Draws);
        }

        [Test]
        public void Raid_CertainAndImpossible_DoNotConsumeARandomNumber()
        {
            var rng = new DrawCountingRandom(1);

            Assert.IsTrue(PostExpedition.RollRaid(OutcomeGrade.Fail, 1.0, rng));
            Assert.IsFalse(PostExpedition.RollRaid(OutcomeGrade.Fail, 0.0, rng));
            Assert.AreEqual(0, rng.Draws);
        }

        [Test]
        public void Raid_Probabilistic_DrawsOnceAndComparesStrictly()
        {
            var counting = new DrawCountingRandom(1);
            PostExpedition.RollRaid(OutcomeGrade.Fail, 0.5, counting);
            Assert.AreEqual(1, counting.Draws);

            Assert.IsTrue(PostExpedition.RollRaid(OutcomeGrade.Fail, 0.3, new ScriptedRandom(0.2)));
            Assert.IsFalse(PostExpedition.RollRaid(OutcomeGrade.Fail, 0.3, new ScriptedRandom(0.3)));
        }

        #endregion

        #region 인구

        [Test]
        public void NextPopulation_GrowsOnlyOnVictory()
        {
            Assert.AreEqual(22.0, PostExpedition.NextPopulation(P, 20, OutcomeGrade.Success), 1e-12);
            Assert.AreEqual(22.0, PostExpedition.NextPopulation(P, 20, OutcomeGrade.GreatSuccess), 1e-12);
            Assert.AreEqual(20.0, PostExpedition.NextPopulation(P, 20, OutcomeGrade.Fail), 1e-12, "정체, 이탈 없음");
            Assert.AreEqual(24.0, PostExpedition.NextPopulation(P, 20, OutcomeGrade.Success, eGrowth: 2.0), 1e-12);
        }

        [Test]
        public void Population_AfterTwoWins_FloorsToTheSameHeadcountForOneMoreDay()
        {
            // 기본값 c = 2에서는 승리마다 정수 2명이 늘어 내림이 드러나지 않는다 → c = 0.5로 내림 동작을 따로 고정한다.
            var half = new SimulationParameters { PopGrowthPerSuccess = 0.5 };
            double n = PostExpedition.NextPopulation(half, 20, OutcomeGrade.Success);
            Assert.AreEqual(20, (int)Math.Floor(n), "20.5 → 20명");
            n = PostExpedition.NextPopulation(half, n, OutcomeGrade.Success);
            Assert.AreEqual(21, (int)Math.Floor(n), "이틀에 1명 유입 (c = 0.5)");

            Assert.AreEqual(24, (int)Math.Floor(PostExpedition.NextPopulation(P, PostExpedition.NextPopulation(P, 20, OutcomeGrade.Success), OutcomeGrade.Success)),
                "기본값 c = 2: 이틀 연승이면 +4명");
        }

        #endregion

        #region 전체 흐름

        [Test]
        public void Resolve_DrawsSwordsFirst_ThenArmors_ThenTheRaid()
        {
            var p = new SimulationParameters { RaidChanceOnFail = 0.5 };
            // 철검 1: 0.0 → 파손 / 갑옷 1: 0.99 → 무사 / 습격: 0.1 < 0.5 → 발동
            var rng = new ScriptedRandom(0.0, 0.99, 0.1);

            var r = PostExpedition.Resolve(p, OutcomeGrade.Fail, 1, 1, 20, rng);

            Assert.AreEqual(1, r.BrokenWeapons);
            Assert.AreEqual(0, r.BrokenArmors);
            Assert.IsTrue(r.Raid);
            Assert.AreEqual(20.0, r.NextPopulation, 1e-12);
        }

        [Test]
        public void Resolve_Success_NeverRaids_AndUsesBreakEffects()
        {
            var fx = new StubEffects();
            fx.BreakBy[(int)ItemId.IronSword] = 0.0;      // 철검은 절대 안 깨진다
            fx.BreakBy[(int)ItemId.LeatherArmor] = 100.0; // 갑옷은 전부 깨진다

            var r = PostExpedition.Resolve(P, OutcomeGrade.Success, 10, 4, 20, new Random(5), fx);

            Assert.AreEqual(0, r.BrokenWeapons);
            Assert.AreEqual(4, r.BrokenArmors);
            Assert.IsFalse(r.Raid);
            Assert.AreEqual(22.0, r.NextPopulation, 1e-12);
        }

        [Test]
        public void Resolve_DrawCount_DependsOnlyOnEquipmentAndTheRaidBranch()
        {
            var failCertain = new DrawCountingRandom(3);
            PostExpedition.Resolve(P, OutcomeGrade.Fail, 20, 20, 20, failCertain);
            Assert.AreEqual(40, failCertain.Draws, "P_raid = 1.0이면 습격에 난수를 쓰지 않는다");

            var pHalf = new SimulationParameters { RaidChanceOnFail = 0.5 };
            var failHalf = new DrawCountingRandom(3);
            PostExpedition.Resolve(pHalf, OutcomeGrade.Fail, 20, 20, 20, failHalf);
            Assert.AreEqual(41, failHalf.Draws);

            var winHalf = new DrawCountingRandom(3);
            PostExpedition.Resolve(pHalf, OutcomeGrade.Success, 20, 20, 20, winHalf);
            Assert.AreEqual(40, winHalf.Draws, "승리면 습격 판정 자체를 안 한다");
        }

        [Test]
        public void Resolve_SameSeed_SameOutcome()
        {
            var a = PostExpedition.Resolve(P, OutcomeGrade.Success, 20, 20, 20, new Random(42));
            var b = PostExpedition.Resolve(P, OutcomeGrade.Success, 20, 20, 20, new Random(42));

            Assert.AreEqual(a.BrokenWeapons, b.BrokenWeapons);
            Assert.AreEqual(a.BrokenArmors, b.BrokenArmors);
        }

        [Test]
        public void Break_FailMultiplier_TriplesTheRate_ButStillDrawsOncePerItem()
        {
            // 0.08 × 3 = 0.24: 0.2는 파손, 0.24는 아님(엄격한 <), 0.5는 아님.
            Assert.AreEqual(1, PostExpedition.BreakCount(3, 0.08, 1.0, new ScriptedRandom(0.2, 0.24, 0.5), 3.0));
            Assert.AreEqual(0, PostExpedition.BreakCount(1, 0.08, 1.0, new ScriptedRandom(0.2)), "배수 1이면 0.08이라 0.2는 안 깨진다");

            var counting = new DrawCountingRandom(1);
            PostExpedition.BreakCount(20, 0.08, 1.0, counting, 3.0);
            Assert.AreEqual(20, counting.Draws);
        }

        [Test]
        public void Break_FailMultiplier_IsCappedAtOne()
        {
            Assert.AreEqual(5, PostExpedition.BreakCount(5, 0.08, 1.0, new ScriptedRandom(0.999), 100.0));
        }

        [Test]
        public void Resolve_FailNight_UsesFailBreakMultiplier_ButSuccessDoesNot()
        {
            var p = new SimulationParameters { RaidChanceOnFail = 0.0 };
            // 철검 0.2 → 실패 밤(0.24)엔 파손 / 갑옷 0.2 → 실패 밤(0.15)엔 무사.
            var fail = PostExpedition.Resolve(p, OutcomeGrade.Fail, 1, 1, 20, new ScriptedRandom(0.2, 0.2));
            Assert.AreEqual(1, fail.BrokenWeapons, "0.08 × 3 = 0.24 > 0.2");
            Assert.AreEqual(0, fail.BrokenArmors, "0.05 × 3 = 0.15 < 0.2");

            var win = PostExpedition.Resolve(p, OutcomeGrade.Success, 1, 1, 20, new ScriptedRandom(0.2, 0.2));
            Assert.AreEqual(0, win.BrokenWeapons, "성공한 밤은 평소 0.08");

            var big = new SimulationParameters { RaidChanceOnFail = 0.0, FailBreakMultiplier = 100 };
            var capped = PostExpedition.Resolve(big, OutcomeGrade.Fail, 4, 4, 20, new ScriptedRandom(0.999, 0.999, 0.999, 0.999, 0.999, 0.999, 0.999, 0.999));
            Assert.AreEqual(4, capped.BrokenWeapons);
            Assert.AreEqual(4, capped.BrokenArmors);
        }

        #endregion
    }
}
