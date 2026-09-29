using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class AdventurerMarketTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        #region 전투력 (§3.3)

        [Test]
        public void CpBasePerCapita_InitialMarket_IsWeightedAverage()
        {
            var market = new AdventurerMarket(P); // N100 W60 A40

            // (60·10 + 40·15 + 100·5) / 100 = 17
            Assert.AreEqual(17.0, market.CpBasePerCapita(new ResearchState(), P), 1e-9);
        }

        [Test]
        public void CpBasePerCapita_ResearchRaisesEquipmentContributionOnly()
        {
            var market = new AdventurerMarket(P);
            var research = new ResearchState();
            research.Advance(ItemId.IronSword); // 검 CP 10 → 12

            // (60·12 + 40·15 + 500) / 100 = 18.2
            Assert.AreEqual(18.2, market.CpBasePerCapita(research, P), 1e-9);
        }

        [Test]
        public void CpBasePerCapita_ZeroPopulation_IsZero()
        {
            var market = new AdventurerMarket(0, 0, 0, 0);

            Assert.AreEqual(0.0, market.CpBasePerCapita(new ResearchState(), P));
            Assert.AreEqual(0.0, market.CpTotal(new ResearchState(), P));
        }

        [Test]
        public void PotionMultiplier_OnlyKicksInAboveOnePerHead()
        {
            Assert.AreEqual(1.0, AdventurerMarket.PotionMultiplier(50, 100, P), 1e-9);
            Assert.AreEqual(1.0, AdventurerMarket.PotionMultiplier(100, 100, P), 1e-9);
            Assert.AreEqual(1.1, AdventurerMarket.PotionMultiplier(200, 100, P), 1e-9);
        }

        [Test]
        public void RationMultiplier_PenaltyIsProRata()
        {
            Assert.AreEqual(1.0, AdventurerMarket.RationMultiplier(100, 100, P), 1e-9);
            Assert.AreEqual(1.0, AdventurerMarket.RationMultiplier(500, 100, P), 1e-9, "남아도 1을 넘지 않는다");
            Assert.AreEqual(0.75, AdventurerMarket.RationMultiplier(50, 100, P), 1e-9);
            Assert.AreEqual(0.5, AdventurerMarket.RationMultiplier(0, 100, P), 1e-9);
        }

        [Test]
        public void CpTotal_CombinesEquipmentPotionsAndRations()
        {
            var market = new AdventurerMarket(P);
            var research = new ResearchState();

            Assert.AreEqual(850.0, market.CpTotal(research, P), 1e-9, "굶으면 17 · 0.5 · 100");

            market.AddRations(100);
            Assert.AreEqual(1700.0, market.CpTotal(research, P), 1e-9);

            market.AddPotions(200);
            Assert.AreEqual(1870.0, market.CpTotal(research, P), 1e-9, "포션 2인당 1개 → ×1.1");
        }

        [Test]
        public void Deficit_IsShortfallShareOfOptimum()
        {
            // CP_opt = 1600 · 1.2 = 1920
            Assert.AreEqual(0.5, AdventurerMarket.Deficit(960, 1600, P), 1e-9);
            Assert.AreEqual(0.0, AdventurerMarket.Deficit(1920, 1600, P), 1e-9);
            Assert.AreEqual(0.0, AdventurerMarket.Deficit(5000, 1600, P), 1e-9, "넘치면 0");
            Assert.AreEqual(0.0, AdventurerMarket.Deficit(10, 0, P), 1e-9, "위험도 0이면 0");
        }

        #endregion

        #region 밤 이후 (§3.5)

        [Test]
        public void ConsumeAndBreak_ClearsTodaysGoodsAndBreaksEquipment()
        {
            var market = DomainTestFactory.Market(population: 100, weapons: 99, armors: 100);
            market.AddRations(10);
            market.AddPotions(5);

            var (weapons, armors) = market.ConsumeAndBreak(P);

            Assert.AreEqual(4, weapons, "floor(99 · 0.05)");
            Assert.AreEqual(8, armors, "floor(100 · 0.08)");
            Assert.AreEqual(95, market.EquippedWeapons);
            Assert.AreEqual(92, market.EquippedArmors);
            Assert.AreEqual(4, market.LastWeaponsBroken);
            Assert.AreEqual(8, market.LastArmorsBroken);
            Assert.AreEqual(0, market.RationsToday);
            Assert.AreEqual(0, market.PotionsToday);
        }

        [Test]
        public void ManaGold_ScalesWithDangerAndGrade_AndFailPaysNothing()
        {
            Assert.AreEqual(2000, AdventurerMarket.ManaGold(OutcomeGrade.Success, P.InitialDanger, P));
            Assert.AreEqual(3000, AdventurerMarket.ManaGold(OutcomeGrade.GreatSuccess, P.InitialDanger, P));
            Assert.AreEqual(0, AdventurerMarket.ManaGold(OutcomeGrade.Fail, P.InitialDanger, P));

            long doubled = AdventurerMarket.ManaGold(OutcomeGrade.Success, P.InitialDanger * 2, P);
            Assert.AreEqual((long)Math.Floor(2000 * Math.Pow(2, 1.2)), doubled);
        }

        [Test]
        public void PayLivingCost_IsCappedByCash()
        {
            var rich = DomainTestFactory.Market(population: 100, cash: 1000);
            var poor = DomainTestFactory.Market(population: 100, cash: 250);

            Assert.AreEqual(300, rich.PayLivingCost(P));
            Assert.AreEqual(700, rich.Cash);
            Assert.AreEqual(250, poor.PayLivingCost(P));
            Assert.AreEqual(0, poor.Cash);
        }

        [Test]
        public void Grow_SuccessAndGreat_UseTheirRates()
        {
            // Danger 4000 → N_max 200, N/N_max = 0.5
            var success = DomainTestFactory.Market(population: 100);
            var great = DomainTestFactory.Market(population: 100);

            Assert.AreEqual(2, success.Grow(OutcomeGrade.Success, 4000, P)); // floor(0.04 · 100 · 0.5)
            Assert.AreEqual(4, great.Grow(OutcomeGrade.GreatSuccess, 4000, P)); // floor(0.08 · 100 · 0.5)
            Assert.AreEqual(102, success.Population);
            Assert.AreEqual(104, great.Population);
        }

        [Test]
        public void Grow_Fail_DoesNothing()
        {
            var market = DomainTestFactory.Market(population: 100);

            Assert.AreEqual(0, market.Grow(OutcomeGrade.Fail, 4000, P));
            Assert.AreEqual(100, market.Population);
        }

        [Test]
        public void Grow_AboveCarryingCapacity_ShrinksAndClampsEquipment()
        {
            // Danger 1000 → N_max 50 → 100명은 수용량 초과 → 음수 성장
            var market = DomainTestFactory.Market(population: 100, weapons: 100, armors: 100);

            int delta = market.Grow(OutcomeGrade.Success, 1000, P); // floor(0.04 · 100 · (1 − 2)) = −4

            Assert.AreEqual(-4, delta);
            Assert.AreEqual(96, market.Population);
            Assert.AreEqual(96, market.EquippedWeapons, "장비 수는 인구를 넘을 수 없다");
            Assert.AreEqual(96, market.EquippedArmors);
        }

        #endregion

        #region 돈 · 훅

        [Test]
        public void EarnGold_And_Spend_MoveCash()
        {
            var market = DomainTestFactory.Market(cash: 100);

            market.EarnGold(50);
            market.Spend(120);

            Assert.AreEqual(30, market.Cash);
        }

        [Test]
        public void Spend_MoreThanCash_ThrowsAndLeavesCash()
        {
            var market = DomainTestFactory.Market(cash: 100);

            Assert.Throws<InvalidOperationException>(() => market.Spend(101));
            Assert.AreEqual(100, market.Cash);
            Assert.Throws<ArgumentOutOfRangeException>(() => market.EarnGold(-1));
        }

        [Test]
        public void AddWeapons_BeyondEmptySlots_Throws()
        {
            var market = DomainTestFactory.Market(population: 10, weapons: 8, armors: 0);

            market.AddWeapons(2);
            Assert.AreEqual(10, market.EquippedWeapons);
            Assert.Throws<InvalidOperationException>(() => market.AddWeapons(1));
        }

        [Test]
        public void Constructor_EquipmentAbovePopulation_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AdventurerMarket(10, 0, 11, 0));
        }

        #endregion
    }
}
