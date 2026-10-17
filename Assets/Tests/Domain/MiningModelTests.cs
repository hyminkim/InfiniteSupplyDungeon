using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.1 채굴량 산출. 기대값은 명세 자신의 수치(1일 차 Supply 5,000)에서 손으로 계산했다.
    [TestFixture]
    public class MiningModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        [Test]
        public void Day1_SupplyValueIs7500()
        {
            Assert.AreEqual(7500.0, MiningModel.Day1SupplyValue(P), 1e-9, "30.0 × 250.0 (§2.3)");
            Assert.AreEqual(7500.0, MiningModel.SupplyValue(30.0, 250.0), 1e-9);
        }

        [Test]
        public void Day1_QuantitiesPerRaw_MatchTheSpecNumbers()
        {
            var r = MiningModel.Compute(MiningModel.Day1SupplyValue(P), P, null, null);

            Assert.AreEqual(5, r.Total[(int)ItemId.ManaStone], "⌊7500 · .15 / 200⌋ = ⌊5.625⌋");
            Assert.AreEqual(18, r.Total[(int)ItemId.Foodstuff], "고기 ⌊7500 · .25 / 100⌋ = ⌊18.75⌋");
            Assert.AreEqual(26, r.Total[(int)ItemId.Herb], "약초 ⌊7500 · .35 / 100⌋ = ⌊26.25⌋");
            Assert.AreEqual(7, r.Total[(int)ItemId.IronOre], "철광석 ⌊1125 / 150⌋ = ⌊7.5⌋");
            Assert.AreEqual(7, r.Total[(int)ItemId.Leather], "가죽 ⌊7500 · .10 / 100⌋ = ⌊7.5⌋");
        }

        [Test]
        public void Day1_QuotaSplit_IsFiftyPercentFloored()
        {
            var r = MiningModel.Compute(7500, P, null, null);

            // 쿼터 = ⌊avail · 0.5⌋, 시장 = avail − 쿼터
            Assert.AreEqual(2, r.Quota[(int)ItemId.ManaStone]);
            Assert.AreEqual(3, r.Market[(int)ItemId.ManaStone]);
            Assert.AreEqual(9, r.Quota[(int)ItemId.Foodstuff]);
            Assert.AreEqual(9, r.Market[(int)ItemId.Foodstuff]);
            Assert.AreEqual(13, r.Quota[(int)ItemId.Herb]);
            Assert.AreEqual(13, r.Market[(int)ItemId.Herb]);
            Assert.AreEqual(3, r.Quota[(int)ItemId.IronOre]);
            Assert.AreEqual(4, r.Market[(int)ItemId.IronOre]);
            Assert.AreEqual(3, r.Quota[(int)ItemId.Leather]);
            Assert.AreEqual(4, r.Market[(int)ItemId.Leather]);
            foreach (var raw in ItemIds.Materials)
                Assert.AreEqual(r.Avail[(int)raw], r.Quota[(int)raw] + r.Market[(int)raw]);
        }

        [Test]
        public void NonMaterialSlots_StayZero()
        {
            var r = MiningModel.Compute(7500, P, null, null);

            foreach (var product in ItemIds.Products)
            {
                Assert.AreEqual(0, r.Total[(int)product]);
                Assert.AreEqual(0, r.Market[(int)product]);
            }
        }

        [Test]
        public void Backlog_IsAddedBeforeTheQuotaSplit()
        {
            var backlog = Arr.Ints((ItemId.Herb, 5));

            var r = MiningModel.Compute(7500, P, backlog, null);

            Assert.AreEqual(26, r.Total[(int)ItemId.Herb], "채굴량 자체는 변하지 않는다");
            Assert.AreEqual(31, r.Avail[(int)ItemId.Herb], "26 + 이월 5");
            Assert.AreEqual(15, r.Quota[(int)ItemId.Herb], "⌊31 · 0.5⌋");
            Assert.AreEqual(16, r.Market[(int)ItemId.Herb]);
        }

        [Test]
        public void SupplyValue_IsAlphaTimesDanger_RegardlessOfOutcome()
        {
            Assert.AreEqual(7500.0, MiningModel.SupplyValue(250, P), 1e-9, "30 · 250 — 원정 결과 배율 없음");
            Assert.AreEqual(3000.0, MiningModel.SupplyValue(100, P), 1e-9, "30 · 100");
        }

        [Test]
        public void SupplyValue_DangerIsClampedToAtLeastOne()
        {
            Assert.AreEqual(30.0, MiningModel.SupplyValue(0.2, P), 1e-9);
            Assert.AreEqual(30.0, MiningModel.SupplyValue(-50, P), 1e-9);
        }

        [Test]
        public void MiningEffect_MultipliesTheQuantityThenFloors()
        {
            var fx = new StubEffects();
            fx.MiningBy[(int)ItemId.IronOre] = 0.7;
            fx.MiningBy[(int)ItemId.Foodstuff] = 2.0;

            var r = MiningModel.Compute(7500, P, null, fx);

            Assert.AreEqual(5, r.Total[(int)ItemId.IronOre], "⌊7.5 · 0.7⌋ = ⌊5.25⌋");
            Assert.AreEqual(37, r.Total[(int)ItemId.Foodstuff], "⌊18.75 · 2.0⌋ = ⌊37.5⌋");
            Assert.AreEqual(26, r.Total[(int)ItemId.Herb], "효과가 없는 품목은 그대로");
        }

        [Test]
        public void MiningEffect_ZeroEmptiesTheRaw()
        {
            var fx = new StubEffects();
            fx.MiningBy[(int)ItemId.Herb] = 0.0;

            var r = MiningModel.Compute(7500, P, null, fx);

            Assert.AreEqual(0, r.Total[(int)ItemId.Herb]);
            Assert.AreEqual(0, r.Market[(int)ItemId.Herb]);
        }

        [Test]
        public void QuotaEffect_ScalesTheQuota_ButNeverBeyondAvail()
        {
            var fx = new StubEffects();
            fx.QuotaBy[(int)ItemId.Foodstuff] = 0.5;
            fx.QuotaBy[(int)ItemId.Herb] = 3.0;

            var r = MiningModel.Compute(7500, P, null, fx);

            Assert.AreEqual(4, r.Quota[(int)ItemId.Foodstuff], "⌊18 · 0.5 · 0.5⌋ = ⌊4.5⌋");
            Assert.AreEqual(18, r.Quota[(int)ItemId.Foodstuff] + r.Market[(int)ItemId.Foodstuff]);
            Assert.AreEqual(26, r.Quota[(int)ItemId.Herb], "⌊26 · 1.5⌋ = 39 > 26 → min(avail)");
            Assert.AreEqual(0, r.Market[(int)ItemId.Herb]);
        }

        [Test]
        public void GuildQuotaRatioParameter_IsHonoured()
        {
            var p = new SimulationParameters { GuildQuotaRatio = 0.8 };

            var r = MiningModel.Compute(7500, p, null, null);

            Assert.AreEqual(14, r.Quota[(int)ItemId.Foodstuff], "⌊18 · 0.8⌋ = ⌊14.4⌋");
            Assert.AreEqual(4, r.Market[(int)ItemId.Foodstuff]);
        }
    }
}
