using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 선물 거래 시스템 §4: 증거금·잔금·수수료·수량 상한의 순수 계산(FuturesModel)과 파라미터 검증.
    [TestFixture]
    public class FuturesModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        #region 증거금 · 잔금 · 수수료

        [Test]
        public void SpecExample_150GTimes10_At2Point3x_RemainderIs847_MarginIs653()
        {
            Assert.AreEqual(847, FuturesModel.Remainder(150, 10, 23));
            Assert.AreEqual(653, FuturesModel.Margin(150, 10, 23));
        }

        [Test]
        public void MarginPlusRemainder_AlwaysEqualsNotional()
        {
            foreach (int l10 in new[] { 15, 20, 23, 30, 47 })
            foreach (int f in new[] { 1, 7, 99, 150, 451 })
            foreach (int q in new[] { 1, 2, 3, 10, 37 })
                Assert.AreEqual((long)f * q, FuturesModel.Margin(f, q, l10) + FuturesModel.Remainder(f, q, l10), $"F={f} Q={q} L10={l10}");
        }

        [Test]
        public void Margin_EqualsCeilingOfNotionalOverLeverage()
        {
            // M = ⌈F × Q × 10 / L10⌉ (§4.1-4).
            Assert.AreEqual(653, (1500L * 10 + 22) / 23);
            Assert.AreEqual((1500L * 10 + 22) / 23, FuturesModel.Margin(150, 10, 23));
        }

        [Test]
        public void Margin_IsAtLeastOne_AndPriceIsClampedToOne()
        {
            Assert.AreEqual(1, FuturesModel.Margin(1, 1, 20));
            Assert.AreEqual(0, FuturesModel.Remainder(1, 1, 20));
            Assert.AreEqual(FuturesModel.Margin(1, 5, 20), FuturesModel.Margin(0, 5, 20), "F < 1은 1로 본다");
        }

        [Test]
        public void Fee_IsZeroAtRateZero()
        {
            Assert.AreEqual(0, FuturesModel.Fee(150, 10, 0.0));
            Assert.AreEqual(0, FuturesModel.Fee(1, 1, 0.0));
        }

        [Test]
        public void Fee_IsCeiled_HasMinimumOne_AndIgnoresFloatNoise()
        {
            Assert.AreEqual(15, FuturesModel.Fee(150, 10, 0.01));
            Assert.AreEqual(1, FuturesModel.Fee(1, 1, 0.01), "수수료율이 0보다 크면 최소 1G(§6-9)");
            Assert.AreEqual(113, FuturesModel.Fee(150, 15, 0.05), "112.5 → 113");
            Assert.AreEqual(150, FuturesModel.Fee(150, 10, 0.1), "1500 × 0.1 = 150.00000000000003이어도 150");
        }

        [Test]
        public void LeverageRange_ComesFromResearchAndParameters()
        {
            Assert.AreEqual(20, FuturesModel.MinLeverage10(P));
            Assert.AreEqual(0, FuturesModel.MaxLeverage10(P, new ResearchState()), "해금 전엔 0");
            Assert.AreEqual(20, FuturesModel.MaxLeverage10(P, new ResearchState(new[] { 0, 0, 0, 0, 0, 0, 1, 0 })));
            Assert.AreEqual(40, FuturesModel.MaxLeverage10(P, new ResearchState(new[] { 0, 0, 0, 0, 0, 0, 1, 2 })), "기본 2.0 + 2레벨 × 1.0");
        }

        #endregion

        #region 수량 상한

        [Test]
        public void LevCap_FollowsTheSpecFormula()
        {
            // n × α × D × M_exp × Ratio / BasePrice × QuotaRatio × capRatio, 철광석: 30 × 250 × 0.85 × 0.15 / 150 × 0.5 × 0.8 = 2.55 / 일.
            Assert.AreEqual(5, FuturesModel.LevCap(P, ItemId.IronOre, 2, 250));
            Assert.AreEqual(7, FuturesModel.LevCap(P, ItemId.IronOre, 3, 250));
            Assert.AreEqual(12, FuturesModel.LevCap(P, ItemId.IronOre, 5, 250));
            // 약초: 30 × 250 × 0.85 × 0.35 / 100 × 0.4 = 8.925 / 일.
            Assert.AreEqual(17, FuturesModel.LevCap(P, ItemId.Herb, 2, 250));
        }

        [Test]
        public void LevCap_ScalesWithDanger_ClampsDangerToOne_AndUsesParameters()
        {
            Assert.Greater(FuturesModel.LevCap(P, ItemId.IronOre, 3, 500), FuturesModel.LevCap(P, ItemId.IronOre, 3, 250));
            Assert.AreEqual(FuturesModel.LevCap(P, ItemId.Herb, 5, 1), FuturesModel.LevCap(P, ItemId.Herb, 5, 0.2), "D는 max(1, D)");
            Assert.AreEqual(0, FuturesModel.LevCap(P, ItemId.IronOre, 0, 250));

            var tight = new SimulationParameters { FuturesLevCapRatio = 0.4 };
            Assert.AreEqual(2, FuturesModel.LevCap(tight, ItemId.IronOre, 2, 250), "상한 비율이 절반이면 5.1 → 2.55 → 2");
        }

        [Test]
        public void RevCap_UsesGuildGoldMinusEscrow()
        {
            Assert.AreEqual(7, FuturesModel.RevCap(10000, 0, 400, 0.3));
            Assert.AreEqual(4, FuturesModel.RevCap(10000, 4000, 400, 0.3), "(10000 − 4000) × 0.3 / 400 = 4.5");
            Assert.AreEqual(0, FuturesModel.RevCap(1000, 3000, 400, 0.3), "금고 < 예치금이면 가용 0");
        }

        [Test]
        public void PlayerCap_IsTheLargestQuantityWhoseMarginFitsTheGold()
        {
            Assert.AreEqual(15, FuturesModel.PlayerCap(1000, 150, 23, 0.0));
            Assert.LessOrEqual(FuturesModel.Margin(150, 15, 23), 1000);
            Assert.Greater(FuturesModel.Margin(150, 16, 23), 1000);
            Assert.AreEqual(0, FuturesModel.PlayerCap(0, 150, 23, 0.0));
        }

        [Test]
        public void PlayerCap_ExactlyOneWhenMarginOfOneFits()
        {
            Assert.AreEqual(1, FuturesModel.PlayerCap(100, 150, 20, 0.0));
        }

        [Test]
        public void PlayerCap_IncludesTheFee()
        {
            // 수수료 5%: Q=15는 M 979 + fee 113 = 1092 > 1000 → 13까지 내려간다.
            Assert.AreEqual(15, FuturesModel.PlayerCap(1000, 150, 23, 0.0));
            Assert.AreEqual(13, FuturesModel.PlayerCap(1000, 150, 23, 0.05));
            int q = FuturesModel.PlayerCap(1000, 150, 23, 0.05);
            Assert.LessOrEqual(FuturesModel.Margin(150, q, 23) + FuturesModel.Fee(150, q, 0.05), 1000);
            Assert.Greater(FuturesModel.Margin(150, q + 1, 23) + FuturesModel.Fee(150, q + 1, 0.05), 1000);
        }

        [Test]
        public void QMax_IsTheSmallerCap_NeverNegative()
        {
            Assert.AreEqual(5, FuturesModel.QMax(26, 5));
            Assert.AreEqual(3, FuturesModel.QMax(3, 12));
            Assert.AreEqual(0, FuturesModel.QMax(-4, 5));
        }

        #endregion

        #region 부분 인도

        [Test]
        public void PartialPayment_CreditsMarginInProportionToTheDeliveredShare()
        {
            // F 150, Q 10, M 653, 모인 6개 → 900 − ⌊653 × 6 / 10⌋ = 900 − 391.
            Assert.AreEqual(509, FuturesModel.PartialPayment(150, 6, 653, 10));
            Assert.AreEqual(391, FuturesModel.PartialMarginCredit(653, 6, 10));
            Assert.AreEqual(150, FuturesModel.PartialPayment(150, 1, 0, 10));
        }

        [Test]
        public void PartialPayment_FullDelivery_EqualsTheRemainder()
        {
            long m = FuturesModel.Margin(150, 10, 23);
            Assert.AreEqual(FuturesModel.Remainder(150, 10, 23), FuturesModel.PartialPayment(150, 10, m, 10));
        }

        #endregion

        #region 파라미터 검증

        [Test]
        public void Defaults_MatchTheSpec()
        {
            Assert.AreEqual(2, P.FuturesMinTerm);
            Assert.AreEqual(5, P.FuturesMaxTerm);
            Assert.AreEqual(0.0, P.FuturesFeeRate);
            Assert.AreEqual(0.85, P.FuturesExpectedM);
            Assert.AreEqual(0.8, P.FuturesLevCapRatio);
            Assert.AreEqual(0.3, P.FuturesRevVaultRatio);
            Assert.DoesNotThrow(() => P.Validate());
        }

        [Test]
        public void Validate_RejectsOutOfRangeFuturesParameters()
        {
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesMinTerm = 0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesMinTerm = 4 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesMaxTerm = 1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesMaxTerm = 11 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesMinTerm = 3, FuturesMaxTerm = 2 }.Validate(), "최소 만기 ≤ 최대 만기");
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesFeeRate = -0.01 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesFeeRate = 0.11 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesExpectedM = 0.3 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesExpectedM = 1.6 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesLevCapRatio = 0.05 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesLevCapRatio = 1.1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesRevVaultRatio = 0.01 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesRevVaultRatio = 1.01 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FuturesFeeRate = double.NaN }.Validate());
        }

        [Test]
        public void Validate_AcceptsTheBoundaries()
        {
            Assert.DoesNotThrow(() => new SimulationParameters
            {
                FuturesMinTerm = 3, FuturesMaxTerm = 3, FuturesFeeRate = 0.1, FuturesExpectedM = 0.4, FuturesLevCapRatio = 0.1, FuturesRevVaultRatio = 0.05,
            }.Validate());
            Assert.DoesNotThrow(() => new SimulationParameters
            {
                FuturesMinTerm = 1, FuturesMaxTerm = 10, FuturesFeeRate = 0.0, FuturesExpectedM = 1.5, FuturesLevCapRatio = 1.0, FuturesRevVaultRatio = 1.0,
            }.Validate());
        }

        #endregion
    }
}
