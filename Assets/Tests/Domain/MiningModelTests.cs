using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.1 채굴량 산출(경제 개편: α = 20, 배분율 .25/.20/.20/.15/.20, 쿼터 폐지). 기대값은 1일 차 Supply 5,000에서 손으로 계산했다.
    [TestFixture]
    public class MiningModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        [Test]
        public void Day1_SupplyValueIs5000()
        {
            Assert.AreEqual(5000.0, MiningModel.Day1SupplyValue(P), 1e-9, "20.0 × 250.0 (§2.3)");
            Assert.AreEqual(5000.0, MiningModel.SupplyValue(20.0, 250.0), 1e-9);
        }

        [Test]
        public void Day1_QuantitiesPerRaw_MatchTheSpecNumbers()
        {
            var r = MiningModel.Compute(MiningModel.Day1SupplyValue(P), P, null, null);

            Assert.AreEqual(15, r.Total[(int)ItemId.ManaStone], "⌊5000 · .60 / 200⌋ = 15");
            Assert.AreEqual(7, r.Total[(int)ItemId.Foodstuff], "고기 ⌊5000 · .15 / 100⌋ = ⌊7.5⌋");
            Assert.AreEqual(10, r.Total[(int)ItemId.Herb], "약초 ⌊5000 · .20 / 100⌋ = 10");
            Assert.AreEqual(6, r.Total[(int)ItemId.IronOre], "철광석 ⌊1000 / 150⌋ = ⌊6.67⌋");
            Assert.AreEqual(7, r.Total[(int)ItemId.Leather], "가죽 ⌊5000 · .15 / 100⌋ = 7");
        }

        [Test]
        public void Market_EqualsAvail_EqualsTotalPlusBacklog()
        {
            var backlog = Arr.Ints((ItemId.Herb, 5), (ItemId.ManaStone, 2));

            var r = MiningModel.Compute(5000, P, backlog, null);

            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                Assert.AreEqual(r.Total[i] + backlog[i], r.Avail[i]);
                Assert.AreEqual(r.Avail[i], r.Market[i], "쿼터 폐지: 전량이 시장에 나온다");
            }
        }

        [Test]
        public void NonMaterialSlots_StayZero()
        {
            var r = MiningModel.Compute(5000, P, null, null);

            foreach (var product in ItemIds.Products)
            {
                Assert.AreEqual(0, r.Total[(int)product]);
                Assert.AreEqual(0, r.Market[(int)product]);
            }
        }

        [Test]
        public void Backlog_IsAddedToTodaysMarket()
        {
            var backlog = Arr.Ints((ItemId.Herb, 5));

            var r = MiningModel.Compute(5000, P, backlog, null);

            Assert.AreEqual(10, r.Total[(int)ItemId.Herb], "채굴량 자체는 변하지 않는다");
            Assert.AreEqual(15, r.Avail[(int)ItemId.Herb], "10 + 이월 5");
            Assert.AreEqual(15, r.Market[(int)ItemId.Herb]);
        }

        [Test]
        public void SupplyValue_IsAlphaTimesDanger_RegardlessOfOutcome()
        {
            Assert.AreEqual(5000.0, MiningModel.SupplyValue(250, P), 1e-9, "20 · 250 — 원정 결과 배율 없음");
            Assert.AreEqual(2000.0, MiningModel.SupplyValue(100, P), 1e-9, "20 · 100");
        }

        [Test]
        public void SupplyValue_DangerIsClampedToAtLeastOne()
        {
            Assert.AreEqual(20.0, MiningModel.SupplyValue(0.2, P), 1e-9);
            Assert.AreEqual(20.0, MiningModel.SupplyValue(-50, P), 1e-9);
        }

        [Test]
        public void MiningEffect_MultipliesTheQuantityThenFloors()
        {
            var fx = new StubEffects();
            fx.MiningBy[(int)ItemId.IronOre] = 0.7;
            fx.MiningBy[(int)ItemId.Foodstuff] = 2.0;

            var r = MiningModel.Compute(5000, P, null, fx);

            Assert.AreEqual(4, r.Total[(int)ItemId.IronOre], "⌊6.67 · 0.7⌋ = ⌊4.67⌋");
            Assert.AreEqual(15, r.Total[(int)ItemId.Foodstuff], "⌊7.5 · 2.0⌋ = 15");
            Assert.AreEqual(10, r.Total[(int)ItemId.Herb], "효과가 없는 품목은 그대로");
        }

        [Test]
        public void MiningEffect_ZeroEmptiesTheRaw()
        {
            var fx = new StubEffects();
            fx.MiningBy[(int)ItemId.Herb] = 0.0;

            var r = MiningModel.Compute(5000, P, null, fx);

            Assert.AreEqual(0, r.Total[(int)ItemId.Herb]);
            Assert.AreEqual(0, r.Market[(int)ItemId.Herb]);
        }
    }
}
