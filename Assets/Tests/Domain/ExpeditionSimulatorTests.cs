using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.8 야간 원정 진격. 1일 차 기준(경제 개편: 환경 피로도 4.75%): 남은 체력 3,250(= 옛 13 × 250) → D_target = 3,250, N = 20 → S_max = 2,000, C = 95,
    // 철검 20자루 → v_max = 200, 갑옷 20벌 → DEF = 300 → 3.75N/(3.75N+DEF) = 75/375 = 1/5.
    //
    // ★ 명세 대조: §5.8 설계 의도는 1일 차 기준선(장비 완비)을 "20턴을 버텼지만 목표에 살짝 못 미치는 성공"이라고 쓴다.
    //   명세 그대로(포션을 S ≤ S_max − Heal일 때 계속 복용, 이동 → 대성공 판정 → 기력 소모 → S ≤ 0이면 실패) 구현하면
    //   포션 20개 + 식량 완비 기준선이 '실패'가 될 수 있다. 경제 개편의 새 수치(k = 13, 4.75%)에서는 20턴을 버티는 '성공'(x = 2,844.6, p = 0.875)이다.
    //   수식은 조정하지 않았고 아래 BaselineNumbers 테스트가 그 값을 못 박아 둔다.
    [TestFixture]
    public class ExpeditionSimulatorTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        static ExpeditionResult Baseline(int potions) =>
            ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 200, defTotal: 300, foodRatio: 1.0, heldPotion: potions);

        [Test]
        public void Baseline_NoPotions_ExhaustsMidway_NotInstantly()
        {
            var r = Baseline(0);

            Assert.AreEqual(OutcomeGrade.Fail, r.Grade);
            Assert.AreEqual(18, r.Turns, "S_{t+1} = (29/30)S − 95 → 18턴째 탈진 (명세 §5.8 설계 의도의 '16~19턴 중도 탈진'과 같은 대역)");
            Assert.AreEqual(1739.2, r.Depth, 0.1);
            Assert.AreEqual(3250.0, r.TargetDepth, 1e-9);
            Assert.AreEqual(1739.2 / 3250.0, r.Progress, 1e-4);
            Assert.AreEqual(0, r.PotionsUsed);
            Assert.AreEqual(0.0, r.FinalStamina);
            Assert.AreEqual(2000.0, r.MaxStamina);
        }

        [Test]
        public void BaselineNumbers_WithTwentyPotions_AreRecorded()
        {
            var r = Baseline(20);

            Assert.AreEqual(20, r.Turns, "즉시 실패가 아니라 20턴째까지 간다");
            Assert.AreEqual(2844.6, r.Depth, 0.1, "목표 3,250에 87.5%");
            Assert.AreEqual(0.875, r.Progress, 0.001);
            Assert.AreEqual(20, r.PotionsUsed);
            Assert.AreEqual(OutcomeGrade.Success, r.Grade, "명세 §5.8: 1일 차 기준선은 목표 직전 성공(마지막 턴 소모는 탈진 판정 제외)");
        }

        [Test]
        public void LastTurnGrace_Off_FailsWhenStaminaHitsZeroOnLastTurn()
        {
            // 포션 7개: 유예가 있으면 20턴째 소모로 S가 0 이하가 돼도 성공, 없으면(2일 차부터) 명세 원문대로 마지막 턴에서 실패.
            var grace = Baseline(7);
            Assert.AreEqual(OutcomeGrade.Success, grace.Grade);
            Assert.AreEqual(0.0, grace.FinalStamina, "유예 기준: 마지막 턴 소모로 기력이 바닥난 성공");

            var strict = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 200, defTotal: 300, foodRatio: 1.0, heldPotion: 7, lastTurnGrace: false);
            Assert.AreEqual(OutcomeGrade.Fail, strict.Grade);
            Assert.AreEqual(P.MaxTurns, strict.Turns);
        }

        [Test]
        public void LastTurnGrace_DoesNotChangeOutcomeWhenStaminaStaysPositive()
        {
            var grace = Baseline(20);
            Assert.Greater(grace.FinalStamina, 0, "전제: 포션 20개 기준선은 마지막 턴 뒤에도 기력이 남는다");

            var strict = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 200, defTotal: 300, foodRatio: 1.0, heldPotion: 20, lastTurnGrace: false);
            Assert.AreEqual(grace.Grade, strict.Grade);
            Assert.AreEqual(grace.Turns, strict.Turns);
            Assert.AreEqual(grace.Depth, strict.Depth, 1e-9);
        }

        [Test]
        public void PotionsDelayExhaustion()
        {
            Assert.Greater(Baseline(20).Turns, Baseline(0).Turns);
            Assert.Greater(Baseline(20).Depth, Baseline(0).Depth);
        }

        [Test]
        public void StrongParty_BreaksThroughToTheBoss_GreatSuccess()
        {
            // ATK 400: 9턴째 x = 3,327.9 ≥ 3,250
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 400, defTotal: 300, foodRatio: 1.0, heldPotion: 20);

            Assert.AreEqual(OutcomeGrade.GreatSuccess, r.Grade);
            Assert.AreEqual(9, r.Turns);
            Assert.AreEqual(3327.9, r.Depth, 0.1);
            Assert.AreEqual(1.0, r.Progress, "p는 1로 클램프");
            Assert.Greater(r.FinalStamina, 0);
        }

        [Test]
        public void SurvivingWithoutWeapons_IsSuccessWithZeroDepth()
        {
            // 무기가 없으면 심도 0, 포션이 기력을 받쳐 20턴을 버티면 '성공' — 채굴 배율은 실패와 같은 0.4 (§5.1)
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 0, defTotal: 300, foodRatio: 1.0, heldPotion: 20);

            Assert.AreEqual(OutcomeGrade.Success, r.Grade);
            Assert.AreEqual(0.0, r.Depth);
            Assert.AreEqual(0.0, r.Progress);
            Assert.AreEqual(20, r.Turns);
            Assert.AreEqual(900.0, r.FinalStamina, 1e-6, "S_0 2,000 + 포션 800 − C 95 × 20턴");
        }

        [Test]
        public void NoWeaponsAndNoPotions_SurviveTwentyTurnsWithoutProgress()
        {
            // C = 95 × 20턴 = 1,900 < S_0 2,000 → 20턴째 소모 후에도 S = 100 > 0 → 심도 0의 성공
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 0, defTotal: 300, foodRatio: 1.0, heldPotion: 0);

            Assert.AreEqual(OutcomeGrade.Success, r.Grade);
            Assert.AreEqual(0.0, r.Depth);
            Assert.AreEqual(20, r.Turns);
        }

        [Test]
        public void NoWeaponsAndHalfFood_ExhaustBeforeTheLastTurn()
        {
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 0, defTotal: 300, foodRatio: 0.5, heldPotion: 0);

            Assert.AreEqual(OutcomeGrade.Fail, r.Grade);
            Assert.AreEqual(11, r.Turns, "S_0 1,000 / C 95 = 10.5 → 11턴째 탈진");
        }

        [Test]
        public void MissingFood_ShrinksTheStartingStamina()
        {
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 200, defTotal: 300, foodRatio: 0.5, heldPotion: 20);

            Assert.AreEqual(OutcomeGrade.Fail, r.Grade);
            Assert.AreEqual(16, r.Turns);
            Assert.AreEqual(1445.6, r.Depth, 0.1);
        }

        [Test]
        public void FatigueEffect_MakesTheEnvironmentHarsher()
        {
            var calm = ExpeditionSimulator.Simulate(P, 3250, 20, 200, 300, 1.0, 0, eFatigue: 1.0);
            var harsh = ExpeditionSimulator.Simulate(P, 3250, 20, 200, 300, 1.0, 0, eFatigue: 2.0);
            var gentle = ExpeditionSimulator.Simulate(P, 3250, 20, 200, 300, 1.0, 0, eFatigue: 0.5);

            // 경제 개편 수치(C = 95)에서 포션 없는 calm은 18턴째 탈진 실패, harsh는 10턴째 탈진, gentle은 20턴을 버텨 성공한다 — 피로가 클수록 나쁜 순서는 그대로다.
            Assert.AreEqual(OutcomeGrade.Fail, calm.Grade);
            Assert.AreEqual(OutcomeGrade.Fail, harsh.Grade);
            Assert.AreEqual(OutcomeGrade.Success, gentle.Grade);
            Assert.Less(harsh.Turns, calm.Turns);
            Assert.Less(harsh.Depth, calm.Depth);
            Assert.Greater(gentle.Depth, calm.Depth);
        }

        [Test]
        public void DefenseSlowsTheDrain()
        {
            var naked = ExpeditionSimulator.Simulate(P, 3250, 20, 200, 0, 1.0, 0);
            var armored = ExpeditionSimulator.Simulate(P, 3250, 20, 200, 300, 1.0, 0);

            Assert.Less(naked.Depth, armored.Depth);
        }

        [Test]
        public void PopulationIsFloored()
        {
            var a = ExpeditionSimulator.Simulate(P, 3250, 20.9, 200, 300, 1.0, 20);
            var b = ExpeditionSimulator.Simulate(P, 3250, 20, 200, 300, 1.0, 20);

            Assert.AreEqual(b.Depth, a.Depth);
            Assert.AreEqual(b.Turns, a.Turns);
            Assert.AreEqual(2000.0, a.MaxStamina);
        }

        [Test]
        public void EquipmentOverload_MapsCountsToAtkDefAndFoodRatio()
        {
            var viaTotals = Baseline(20);
            var viaCounts = ExpeditionSimulator.SimulateFromEquipment(P, 3250, 20, equippedWeapon: 20, equippedArmor: 20, foodBought: 20, heldPotion: 20);

            Assert.AreEqual(viaTotals.Depth, viaCounts.Depth, 1e-9);
            Assert.AreEqual(viaTotals.Turns, viaCounts.Turns);

            var halfFood = ExpeditionSimulator.SimulateFromEquipment(P, 3250, 20, 20, 20, 10, 20);
            Assert.AreEqual(16, halfFood.Turns, "식량 10/20 = 0.5");
        }

        [Test]
        public void Deterministic_SameInputSameResult()
        {
            var a = Baseline(7);
            var b = Baseline(7);

            Assert.AreEqual(a.Grade, b.Grade);
            Assert.AreEqual(a.Depth, b.Depth);
            Assert.AreEqual(a.Turns, b.Turns);
            Assert.AreEqual(a.PotionsUsed, b.PotionsUsed);
        }

        [Test]
        public void Invariants_HoldOverRandomInputs()
        {
            var rng = new Random(77);
            for (int trial = 0; trial < 500; trial++)
            {
                double d = rng.Next(1, 800) * 13.0; // 남은 체력(옛 13 × 위험도 대역)
                double n = rng.Next(1, 100);
                var r = ExpeditionSimulator.Simulate(P, d, n, rng.Next(0, 1500), rng.Next(0, 1500), rng.NextDouble(), rng.Next(0, 100));

                Assert.GreaterOrEqual(r.FinalStamina, 0.0);
                Assert.LessOrEqual(r.Progress, 1.0);
                Assert.GreaterOrEqual(r.Progress, 0.0);
                Assert.LessOrEqual(r.Turns, P.MaxTurns);
                Assert.GreaterOrEqual(r.Turns, 1);
                Assert.LessOrEqual(r.PotionsUsed, 99);
                if (r.Grade == OutcomeGrade.GreatSuccess) Assert.GreaterOrEqual(r.Depth, r.TargetDepth);
                else Assert.Less(r.Depth, r.TargetDepth);
                if (r.Grade == OutcomeGrade.Success) Assert.AreEqual(P.MaxTurns, r.Turns);
            }
        }

        [Test]
        public void Parameters_AreHonoured()
        {
            var p = new SimulationParameters { MaxTurns = 3, PotionHeal = 100 };

            var r = ExpeditionSimulator.Simulate(p, 3250, 20, 200, 300, 1.0, 0);

            Assert.AreEqual(OutcomeGrade.Success, r.Grade, "3턴만 버티면 된다");
            Assert.AreEqual(3, r.Turns);
        }

        // ── 턴 기록(연출용 부산물) ───────────────────────────────

        [Test]
        public void TurnLog_MatchesResult_OverRandomInputs()
        {
            var rng = new Random(91);
            for (int trial = 0; trial < 500; trial++)
            {
                double d = rng.Next(1, 800) * 13.0; // 남은 체력(옛 13 × 위험도 대역)
                double n = rng.Next(1, 100);
                var r = ExpeditionSimulator.Simulate(P, d, n, rng.Next(0, 1500), rng.Next(0, 1500), rng.NextDouble(), rng.Next(0, 100));

                Assert.AreEqual(r.Turns, r.TurnLog.Count);
                for (int i = 0; i < r.TurnLog.Count; i++)
                {
                    Assert.AreEqual(i + 1, r.TurnLog[i].Turn);
                    Assert.GreaterOrEqual(r.TurnLog[i].Stamina, 0.0);
                    Assert.LessOrEqual(r.TurnLog[i].Depth, r.TargetDepth + 1e-9);
                }
                var last = r.TurnLog[r.TurnLog.Count - 1];
                Assert.AreEqual(r.FinalStamina, last.Stamina, 1e-9);
                Assert.AreEqual(r.Progress, last.Depth / r.TargetDepth, 1e-9);
            }
        }

        [Test]
        public void StartStamina_IsMaxStaminaTimesFoodRatio()
        {
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, 200, 300, 0.5, 0);

            Assert.AreEqual(r.MaxStamina * 0.5, r.StartStamina, 1e-9);
        }

        [Test]
        public void TurnLog_PotionUsedFlags_FollowPotionsUsed()
        {
            var none = Baseline(0);
            foreach (var t in none.TurnLog) Assert.IsFalse(t.PotionUsed);

            var some = Baseline(20);
            Assert.Greater(some.PotionsUsed, 0);
            Assert.IsTrue(System.Linq.Enumerable.Any(some.TurnLog, t => t.PotionUsed));
        }

        [Test]
        public void TurnLog_NoFood_DrinksPotionOnFirstTurn()
        {
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, 200, 300, 0.0, 20);

            Assert.IsTrue(r.TurnLog[0].PotionUsed);
        }

        [Test]
        public void TurnLog_GreatSuccess_EndsAtTargetDepth()
        {
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 400, defTotal: 300, foodRatio: 1.0, heldPotion: 20);

            Assert.AreEqual(OutcomeGrade.GreatSuccess, r.Grade);
            Assert.AreEqual(r.TargetDepth, r.TurnLog[r.TurnLog.Count - 1].Depth, 1e-9);
        }

        [Test]
        public void Noise_MultipliesBothTheFatigueAndTheTargetDepth()
        {
            var plain = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 200, defTotal: 300, foodRatio: 1.0, heldPotion: 20);
            var noisy = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 200, defTotal: 300, foodRatio: 1.0, heldPotion: 20, noise: 0.2);

            Assert.AreEqual(0.0, plain.Noise);
            Assert.AreEqual(0.2, noisy.Noise);
            Assert.AreEqual(plain.TargetDepth * 1.2, noisy.TargetDepth, 1e-9, "D_target × (1 + ε)");

            // 피로도 C도 (1 + ε)배: 장비 없이(이동 0) 첫 턴 기력 소모로 확인한다.
            var noGearPlain = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 0, defTotal: 0, foodRatio: 1.0, heldPotion: 0);
            var noGearNoisy = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 0, defTotal: 0, foodRatio: 1.0, heldPotion: 0, noise: 0.2);
            Assert.AreEqual(2000.0 - 95.0, noGearPlain.TurnLog[0].Stamina, 1e-9, "C = 2000 × 0.0475");
            Assert.AreEqual(2000.0 - 95.0 * 1.2, noGearNoisy.TurnLog[0].Stamina, 1e-9, "C × 1.2");
        }

        [Test]
        public void Noise_FromEquipmentOverload_IsForwarded()
        {
            var plain = ExpeditionSimulator.SimulateFromEquipment(P, 3250, 20, 20, 20, 20, 20);
            var noisy = ExpeditionSimulator.SimulateFromEquipment(P, 3250, 20, 20, 20, 20, 20, noise: -0.25);

            Assert.AreEqual(-0.25, noisy.Noise);
            Assert.AreEqual(plain.TargetDepth * 0.75, noisy.TargetDepth, 1e-9);
        }

        // ── 던전 체력 피해 (던전 노르마) ─────────────────────────

        [Test]
        public void HpDamage_NoNoise_EqualsDepthReached_WhenNotBrokenThrough()
        {
            var r = Baseline(20);

            Assert.AreEqual(OutcomeGrade.Success, r.Grade);
            Assert.AreEqual(r.Depth, r.HpDamage, 1e-9);
            Assert.AreEqual(3250.0, r.TargetDepth, 1e-9, "목표 심도 = 남은 체력");
        }

        [Test]
        public void HpDamage_GreatSuccess_IsExactlyTheRemainingHp()
        {
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 400, defTotal: 300, foodRatio: 1.0, heldPotion: 20);

            Assert.AreEqual(OutcomeGrade.GreatSuccess, r.Grade);
            Assert.AreEqual(3250.0, r.HpDamage);
            Assert.Greater(r.Depth, r.HpDamage, "넘친 깊이는 체력 피해로 치지 않는다");
        }

        [Test]
        public void HpDamage_WithNoise_UndoesTheNoiseFactor()
        {
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 200, defTotal: 300, foodRatio: 1.0, heldPotion: 20, noise: 0.2);

            Assert.AreNotEqual(OutcomeGrade.GreatSuccess, r.Grade);
            Assert.AreEqual(r.Depth / 1.2, r.HpDamage, 1e-9, "x / (1 + ε)");
            Assert.AreEqual(3250.0 * 1.2, r.TargetDepth, 1e-9);

            var strong = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 600, defTotal: 300, foodRatio: 1.0, heldPotion: 20, noise: 0.2);
            Assert.AreEqual(OutcomeGrade.GreatSuccess, strong.Grade);
            Assert.AreEqual(3250.0, strong.HpDamage, "대성공은 노이즈와 무관하게 남은 체력 전부");
        }

        [Test]
        public void HpDamage_NeverExceedsRemainingHp_AndFailStillDealsDamage()
        {
            var fail = Baseline(0);
            Assert.AreEqual(OutcomeGrade.Fail, fail.Grade);
            Assert.Greater(fail.HpDamage, 0, "실패한 밤도 간 거리만큼 깎는다");
            Assert.LessOrEqual(fail.HpDamage, 3250.0);

            var rng = new Random(5);
            for (int i = 0; i < 300; i++)
            {
                double hp = rng.Next(1, 5000);
                double eps = rng.NextDouble() * 0.4 - 0.2;
                var r = ExpeditionSimulator.Simulate(P, hp, 20, rng.Next(0, 800), rng.Next(0, 800), rng.NextDouble(), rng.Next(0, 30), noise: eps);
                Assert.LessOrEqual(r.HpDamage, hp + 1e-9);
                Assert.GreaterOrEqual(r.HpDamage, 0.0);
            }
        }

        [Test]
        public void HpDamage_GuardsAgainstNonPositiveNoiseFactor()
        {
            var r = ExpeditionSimulator.Simulate(P, 3250, 20, atkTotal: 200, defTotal: 300, foodRatio: 1.0, heldPotion: 20, noise: -1.0);

            Assert.IsFalse(double.IsNaN(r.HpDamage) || double.IsInfinity(r.HpDamage));
        }
    }
}
