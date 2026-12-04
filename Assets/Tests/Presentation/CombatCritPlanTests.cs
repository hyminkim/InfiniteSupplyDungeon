using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Presentation.MobileUI;
using InfiniteSupplyDungeon.Session;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 크리티컬 재배분은 연출 전용이다: 마지막 값(= 결과)과 전체 감소량은 그대로, 중간에 먼저 바닥나 보이지 않는다.
    public class CombatCritPlanTests
    {
        // ExpeditionSimulator와 같은 모양(포션 자동 복용, 기력 비례 이동)으로 무작위 원정을 만든다.
        static (float startBlue, List<CombatTurnView> turns) RandomNight(Random rnd)
        {
            int n = 10 + rnd.Next(20);
            double sMax = 100 * n, s = sMax * (0.5 + 0.5 * rnd.NextDouble()), s0 = s;
            int potions = rnd.Next(25), heal = 40 + rnd.Next(10);
            double target = 200 * n * (0.5 + rnd.NextDouble() * 1.5), vMax = n * 10 * (0.3 + rnd.NextDouble());
            double c = sMax * 0.0475 * (0.7 + rnd.NextDouble() * 0.6), drain = 0.5 + 0.5 * rnd.NextDouble(), x = 0;
            var turns = new List<CombatTurnView>();
            for (int t = 1; t <= 20; t++)
            {
                bool used = false;
                while (potions > 0 && s <= sMax - heal) { s += heal; potions--; used = true; }
                double v = vMax * s / sMax;
                x += v;
                if (x >= target) { turns.Add(new CombatTurnView(t, (float)(s / sMax), 1f, used)); break; }
                s -= v * drain + c;
                turns.Add(new CombatTurnView(t, (float)(Math.Max(0, s) / sMax), (float)(Math.Min(x, target) / target), used));
                if (s <= 0) break;
            }
            return ((float)(s0 / sMax), turns);
        }

        // 던전 체력이 지난밤에 깎여 빨강이 1보다 낮게 시작하는 밤: 빨강은 시작값에서 끝값까지 0..시작값 안에서만 움직이고 마지막 값은 그대로다.
        [Test]
        public void RedStartingBelowOne_StaysWithinStartAndKeepsTheFinalValue()
        {
            const float startRed = 0.6f;
            for (int seed = 0; seed < 200; seed++)
            {
                var turns = new List<CombatTurnView>();
                for (int t = 1; t <= 12; t++) turns.Add(new CombatTurnView(t, 1f - 0.05f * t, 0.05f * t, false, startRed - 0.03f * t));
                var plan = CombatCritPlan.Build(1f, turns, seed, CombatCritPlan.MinTurnGap, startRed);

                Assert.AreEqual(turns[11].Red, plan.Red[11], 0f, "마지막 빨강은 그대로");
                for (int i = 0; i < 12; i++) Assert.That(plan.Red[i], Is.InRange(0f, startRed + 1e-4f));
            }
        }

        [Test]
        public void KeepsFinalValues_GapsAndRange()
        {
            var rnd = new Random(1);
            int adventurer = 0, monster = 0;
            for (int k = 0; k < 2000; k++)
            {
                var (startBlue, turns) = RandomNight(rnd);
                var plan = CombatCritPlan.Build(startBlue, turns, k);
                int n = turns.Count;
                Assert.AreEqual(n, plan.Count);
                Assert.AreEqual(turns[n - 1].Blue, plan.Blue[n - 1], 0f, "마지막 파랑은 그대로");
                Assert.AreEqual(turns[n - 1].Red, plan.Red[n - 1], 0f, "마지막 빨강은 그대로");

                int last = -99;
                for (int i = 0; i < n; i++)
                {
                    Assert.That(plan.Blue[i], Is.InRange(0f, 1f));
                    Assert.That(plan.Red[i], Is.InRange(0f, 1f));
                    if (i < n - 1 && turns[i].Blue > 1e-4f) Assert.Greater(plan.Blue[i], 1e-4f, "원래보다 먼저 탈진해 보이면 안 된다");
                    if (i < n - 1 && turns[i].Red > 1e-4f) Assert.Greater(plan.Red[i], 1e-4f, "원래보다 먼저 돌파해 보이면 안 된다");
                    if (turns[i].PotionUsed) Assert.AreEqual(turns[i].Blue, plan.Blue[i], 0f, "포션 턴 값은 그대로");
                    if (plan.Crits[i] == CombatCrit.None) continue;
                    Assert.GreaterOrEqual(i - last, CombatCritPlan.MinTurnGap, "크리티컬끼리 붙지 않는다");
                    Assert.That(i, Is.InRange(1, n - 2), "첫 턴·마지막 턴은 크리티컬이 아니다");
                    last = i;
                    if (plan.Crits[i] == CombatCrit.Adventurer) adventurer++;
                    else monster++;
                }
            }
            Assert.Greater(adventurer, 0);
            Assert.Greater(monster, 0);
        }

        [Test]
        public void CritTurn_LosesMultiplierTimesItsScaledShare()
        {
            // 균등하게 0.05씩 줄어드는 10턴: 크리티컬 턴만 다른 턴의 2.5배가 줄어든다.
            var turns = new List<CombatTurnView>();
            for (int t = 1; t <= 10; t++) turns.Add(new CombatTurnView(t, 1f - 0.05f * t, 0.05f * t, false));
            var plan = CombatCritPlan.Build(1f, turns, 3);

            for (int i = 1; i < turns.Count; i++)
            {
                if (plan.Crits[i] == CombatCrit.None) continue;
                var series = plan.Crits[i] == CombatCrit.Adventurer ? plan.Red : plan.Blue;
                int other = i + 1 < turns.Count && plan.Crits[i + 1] == CombatCrit.None ? i + 1 : i - 1;
                float critLoss = series[i - 1] - series[i];
                float otherLoss = (other == 0 ? 1f : series[other - 1]) - series[other];
                Assert.AreEqual(CombatCritPlan.CritMultiplier, critLoss / otherLoss, 1e-3f);
            }
        }

        [Test]
        public void SameSeed_SamePlan()
        {
            var (startBlue, turns) = RandomNight(new Random(7));
            var a = CombatCritPlan.Build(startBlue, turns, 42);
            var b = CombatCritPlan.Build(startBlue, turns, 42);
            CollectionAssert.AreEqual(a.Crits, b.Crits);
            CollectionAssert.AreEqual(a.Blue, b.Blue);
            CollectionAssert.AreEqual(a.Red, b.Red);
        }

        [Test]
        public void ShortBattle_NoCrit()
        {
            var turns = new List<CombatTurnView> { new CombatTurnView(1, 0.8f, 0.6f, false), new CombatTurnView(2, 0.6f, 1f, false) };
            var plan = CombatCritPlan.Build(1f, turns, 1);
            CollectionAssert.AreEqual(new[] { CombatCrit.None, CombatCrit.None }, plan.Crits);
        }
    }
}
