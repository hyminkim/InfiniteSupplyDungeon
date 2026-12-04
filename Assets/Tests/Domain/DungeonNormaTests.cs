using System;
using System.Text;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 던전 노르마(체력·기한·공략 시 위험도 갱신·게임 오버). 공식은 DungeonModel, 순서는 EconomySimulation.EndDay.
    [TestFixture]
    public class DungeonNormaTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        // 장비·포션·식량 완비(1일 차 기준선). 노이즈·거짓 소문은 끈다.
        static SimulationParameters Geared(double firstHpPerDanger, int deadlineDays, bool repairEndsGame) => new SimulationParameters
        {
            InitialMarketCash = 100000, CombatNoise = 0, RumourFalseRate = 0,
            InitialGuildProductStock = Arr.Ints((ItemId.IronSword, 16), (ItemId.LeatherArmor, 16), (ItemId.Potion, 16), (ItemId.Rations, 16)),
            FirstDungeonHpPerDanger = firstHpPerDanger, DungeonDeadlineDays = deadlineDays, RepairDefeatEndsGame = repairEndsGame,
        };

        // 아무 장비도 못 사서 매일 실패하는 세계(수리비는 충분히 둬 수리 패배가 끼지 않게 한다).
        static SimulationParameters Hopeless(double firstHpPerDanger, int deadlineDays, bool repairEndsGame = false) => new SimulationParameters
        {
            InitialMarketCash = 0, InitialGuildGold = 0, CombatNoise = 0, RumourFalseRate = 0,
            FirstDungeonHpPerDanger = firstHpPerDanger, DungeonDeadlineDays = deadlineDays, RepairDefeatEndsGame = repairEndsGame,
        };

        #region DungeonModel 공식

        [Test]
        public void DungeonMaxHp_FirstUses32_NextUses36_TimesDanger()
        {
            Assert.AreEqual(8000.0, DungeonModel.DungeonMaxHp(P, 250, first: true), 1e-9);
            Assert.AreEqual(9000.0, DungeonModel.DungeonMaxHp(P, 250, first: false), 1e-9);
            Assert.AreEqual(36.0, DungeonModel.DungeonMaxHp(P, 0.2, first: false), 1e-9, "위험도는 최소 1로 올려 쓴다(§6)");
        }

        [Test]
        public void DangerOnClear_FollowsNormaSection5()
        {
            Assert.AreEqual(320.0, DungeonModel.DangerOnClear(P, 250, fails: 1, daysLeft: 3), 1e-9, "250 + 110 + 20 − 60");
            Assert.AreEqual(360.0, DungeonModel.DangerOnClear(P, 250, fails: 0, daysLeft: 0), 1e-9, "7일째에 깨면 남은 일수 0");
            Assert.AreEqual(240.0, DungeonModel.DangerOnClear(P, 250, fails: 0, daysLeft: 6), 1e-9, "첫날 깨면 가장 많이 내려간다");
            Assert.AreEqual(1.0, DungeonModel.DangerOnClear(P, 5, fails: 0, daysLeft: 6), 1e-9, "5 + 110 − 120 < 1 → 1로 올린다");
        }

        [Test]
        public void DangerOnClear_HonoursParameters()
        {
            var p = new SimulationParameters { DangerStepOnClear = 50, DangerPerFail = 30, DangerPerDayLeft = 10 };

            Assert.AreEqual(100 + 50 + 60 - 30, DungeonModel.DangerOnClear(p, 100, fails: 2, daysLeft: 3), 1e-9);
        }

        [Test]
        public void ClearBonusRate_ManaStoneIsAQuarterOfTheOthers()
        {
            Assert.AreEqual(0.5, DungeonModel.ClearBonusRate(P, ItemId.Herb), 1e-12);
            Assert.AreEqual(0.125, DungeonModel.ClearBonusRate(P, ItemId.ManaStone), 1e-12);
        }

        #endregion

        #region 체력은 밤을 넘어 이어진다

        [Test]
        public void Hp_CarriesOverBetweenNights_AndDangerStaysPut()
        {
            var sim = DomainTestFactory.Sim(1, Geared(32.0, 7, false));
            sim.OpenBusiness();

            var n1 = sim.EndDay();

            Assert.AreEqual(8000.0, n1.HpBefore, 1e-9);
            Assert.AreEqual(8000.0, n1.MaxHp, 1e-9);
            Assert.AreEqual(OutcomeGrade.Success, n1.Grade);
            Assert.Greater(n1.HpDamage, 0);
            Assert.AreEqual(8000.0 - n1.HpDamage, n1.HpAfter, 1e-9);
            Assert.AreEqual(n1.Depth, n1.HpDamage, 1e-9, "노이즈 0이면 간 거리 = 체력 피해");
            Assert.IsFalse(n1.Cleared);
            Assert.AreEqual(1, n1.DungeonNumber);
            Assert.AreEqual(1, n1.DayInDungeon);
            Assert.AreEqual(n1.HpAfter, sim.Dungeon.Hp, 1e-9);
            Assert.AreEqual(2, sim.Dungeon.DayInDungeon);
            Assert.AreEqual(250.0, sim.Dungeon.Danger);
            Assert.AreEqual(250.0, n1.DangerAfter);

            DomainTestFactory.ClearStartStock(sim);
            sim.OpenBusiness();
            var n2 = sim.EndDay();

            Assert.AreEqual(n1.HpAfter, n2.HpBefore, 1e-9, "남은 체력이 다음 날 목표가 된다");
            Assert.AreEqual(n1.HpAfter, n2.TargetDepth, 1e-9, "노이즈 0: 목표 심도 = 남은 체력");
            Assert.AreEqual(2, n2.DayInDungeon);
        }

        [Test]
        public void FailNight_StillWearsTheDungeonDown_AndCountsAFail()
        {
            // 장비 없이도 원정은 어딘가까지 가므로 체력 피해는 간 거리(0일 수 있다). 장비가 있는 실패 밤으로 확인한다: 포션·식량 없이 장비만.
            var p = new SimulationParameters
            {
                InitialMarketCash = 100000, CombatNoise = 0, RumourFalseRate = 0, RepairDefeatEndsGame = false,
                InitialGuildProductStock = Arr.Ints((ItemId.IronSword, 16), (ItemId.LeatherArmor, 16), (ItemId.Potion, 0), (ItemId.Rations, 16)),
            };
            var sim = DomainTestFactory.Sim(1, p);
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.AreEqual(OutcomeGrade.Fail, night.Grade);
            Assert.Greater(night.HpDamage, 0, "실패한 밤도 간 거리만큼 깎인다");
            Assert.AreEqual(night.HpBefore - night.HpDamage, night.HpAfter, 1e-9);
            Assert.AreEqual(1, sim.Dungeon.FailsThisDungeon);
            Assert.IsFalse(night.Cleared);
        }

        #endregion

        #region 공략 → 다음 던전

        [Test]
        public void Clearing_OpensDungeonTwo_WithTheFormulaDanger_AndResetsDayAndFails()
        {
            var sim = DomainTestFactory.Sim(1, Geared(0.001, 7, false));
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.AreEqual(OutcomeGrade.GreatSuccess, night.Grade);
            Assert.IsTrue(night.Cleared);
            Assert.AreEqual(0.0, night.HpAfter);
            Assert.AreEqual(1, night.DungeonNumber, "싸운 던전은 1번");
            Assert.AreEqual(250.0, night.DangerBefore);
            Assert.AreEqual(240.0, night.DangerAfter, 1e-9, "250 + 110 + 20 × 0 − 20 × 6 (첫날 공략)");

            Assert.AreEqual(2, sim.Dungeon.DungeonNumber);
            Assert.AreEqual(240.0, sim.Dungeon.Danger, 1e-9);
            Assert.AreEqual(36.0 * 240.0, sim.Dungeon.MaxHp, 1e-9, "다음 던전은 36 × 위험도");
            Assert.AreEqual(sim.Dungeon.MaxHp, sim.Dungeon.Hp, 1e-9);
            Assert.AreEqual(1, sim.Dungeon.DayInDungeon);
            Assert.AreEqual(0, sim.Dungeon.FailsThisDungeon);
            Assert.AreEqual(DefeatReason.None, sim.Defeat);
        }

        [Test]
        public void ClearingOnTheDeadlineDay_LeavesNoDaysLeft_AndDoesNotDestroyTheTown()
        {
            var sim = DomainTestFactory.Sim(1, Geared(0.001, 1, false));
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.IsTrue(night.Cleared);
            Assert.AreEqual(360.0, night.DangerAfter, 1e-9, "250 + 110 − 20 × 0");
            Assert.IsFalse(sim.IsGameOver, "기한 마지막 날이라도 공략했으면 멸망하지 않는다");
        }

        [Test]
        public void ClearMorning_Mining_IsOneAndAHalfTimesTheNormalFloor_ManaStoneOneAndAnEighth()
        {
            var p = Geared(0.001, 7, false);
            var sim = DomainTestFactory.Sim(1, p);
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.IsTrue(night.Cleared);
            // 공급 가치는 공략한 던전의 위험도(250)로 정한다 — 새 던전의 위험도(240)가 아니다.
            var normal = MiningModel.Compute(MiningModel.SupplyValue(250, p), p, null, null);
            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                double rate = raw == ItemId.ManaStone ? 0.125 : 0.5;
                Assert.AreEqual(normal.Total[i] + (int)Math.Floor(normal.Total[i] * rate), sim.TodayMining.Total[i], raw.ToString());
                Assert.GreaterOrEqual(sim.TodayMining.Market[i], sim.TodayMining.Total[i], raw + ": 추가분도 시장 물량에 든다");
            }
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }

        [Test]
        public void NonClearMorning_HasNoBonusMining()
        {
            var p = Geared(32.0, 7, false);
            var sim = DomainTestFactory.Sim(1, p);
            sim.OpenBusiness();

            sim.EndDay();

            var normal = MiningModel.Compute(MiningModel.SupplyValue(250, p), p, System.Linq.Enumerable.ToArray(sim.Guild.Backlog), null);
            foreach (var raw in ItemIds.Materials)
                Assert.AreEqual(normal.Total[(int)raw], sim.TodayMining.Total[(int)raw], raw.ToString());
        }

        #endregion

        #region 기한 → 마을 멸망 → 게임 오버

        [Test]
        public void SeventhNightWithoutClearing_DestroysTheTown_AndEveryCommandSaysGameOver()
        {
            var sim = DomainTestFactory.Sim(1, Hopeless(1e9, 7));
            for (int day = 1; day <= 6; day++)
            {
                SimBots.IdleDay(sim);
                Assert.IsFalse(sim.IsGameOver, $"{day}일째 밤까지는 기한 안");
                Assert.AreEqual(day + 1, sim.Dungeon.DayInDungeon);
            }

            var night = SimBots.IdleDay(sim);

            Assert.AreEqual(7, night.DayInDungeon);
            Assert.AreEqual(DefeatReason.TownDestroyed, night.Defeat);
            Assert.AreEqual(DefeatReason.TownDestroyed, sim.Defeat);
            Assert.IsTrue(sim.IsGameOver);
            Assert.AreEqual(1, sim.Dungeon.DungeonNumber);

            Assert.AreEqual(DomainError.GameOver, sim.CanBuy(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.GameOver, sim.CanSetCounter(ItemId.IronSword, 0));
            Assert.AreEqual(DomainError.GameOver, sim.CanLoadWorkshop(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.GameOver, sim.CanDiscard(ItemId.IronOre, 1));
            Assert.AreEqual(DomainError.GameOver, sim.CanRepair());
            Assert.AreEqual(DomainError.GameOver, sim.CanResearch(ResearchId.Warehouse));
            Assert.AreEqual(DomainError.GameOver, sim.CanOpenBusiness());
            Assert.AreEqual(DomainError.GameOver, sim.CanEndDay());
            Assert.AreEqual(DomainError.GameOver, sim.CanOpenFutures(FuturesType.Leverage, ItemId.IronOre, 11, 2, 1));
            Assert.AreEqual(DomainError.GameOver, sim.CanChooseFuturesShortfall(1, FuturesShortfallChoice.Extend));
            var ex = Assert.Throws<InvalidOperationException>(() => sim.EndDay());
            StringAssert.Contains("GameOver", ex.Message);
        }

        [Test]
        public void TownDestroyed_WinsOverRepairUnpaid_WhenBothHappenTheSameNight()
        {
            var p = new SimulationParameters
            {
                InitialMarketCash = 0, InitialGuildGold = 0, InitialPlayerGold = 499, CombatNoise = 0, RumourFalseRate = 0,
                DungeonDeadlineDays = 1, FirstDungeonHpPerDanger = 1e9,
            };
            var sim = DomainTestFactory.Sim(1, p);
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.IsTrue(night.Defeated, "수리비도 못 냈다");
            Assert.IsTrue(sim.IsDefeated);
            Assert.AreEqual(DefeatReason.TownDestroyed, sim.Defeat);
            Assert.AreEqual(DefeatReason.TownDestroyed, night.Defeat);
        }

        [Test]
        public void RepairDefeat_EndsTheGame_WhenTheSwitchIsOn()
        {
            var p = new SimulationParameters { InitialMarketCash = 0, InitialGuildGold = 0, InitialPlayerGold = 499, CombatNoise = 0, RumourFalseRate = 0, RepairDefeatEndsGame = true };
            var sim = DomainTestFactory.Sim(1, p);
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.IsTrue(night.Defeated);
            Assert.IsTrue(sim.IsDefeated);
            Assert.AreEqual(DefeatReason.RepairUnpaid, sim.Defeat);
            Assert.IsTrue(sim.IsGameOver);
            Assert.AreEqual(DomainError.GameOver, sim.CanOpenBusiness());
            Assert.AreEqual(DomainError.GameOver, sim.CanBuy(ItemId.IronOre, 1));
        }

        [Test]
        public void RepairDefeat_OnlySetsTheFlag_WhenTheSwitchIsOff_AndTheGameGoesOn()
        {
            var p = new SimulationParameters { InitialMarketCash = 0, InitialGuildGold = 0, InitialPlayerGold = 499, CombatNoise = 0, RumourFalseRate = 0, RepairDefeatEndsGame = false };
            var sim = DomainTestFactory.Sim(1, p);
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.IsTrue(night.Defeated);
            Assert.IsTrue(sim.IsDefeated);
            Assert.AreEqual(DefeatReason.None, sim.Defeat);
            Assert.IsFalse(sim.IsGameOver);
            Assert.AreEqual(DomainError.None, sim.CanOpenBusiness());
            Assert.DoesNotThrow(() => sim.OpenBusiness());
        }

        #endregion

        #region 결정성

        static string Run(int seed, SimulationParameters p)
        {
            var sim = DomainTestFactory.Sim(seed, p);
            var sb = new StringBuilder();
            for (int day = 0; day < 20; day++)
            {
                var n = day % 2 == 0 ? SimBots.BuyCraftDisplayDay(sim) : SimBots.IdleDay(sim);
                sb.Append(n.Day).Append(':').Append(n.Grade).Append(':').Append(n.HpBefore.ToString("R")).Append(':').Append(n.HpAfter.ToString("R"))
                  .Append(':').Append(n.DungeonNumber).Append(':').Append(n.DayInDungeon).Append(':').Append(n.DangerAfter.ToString("R"))
                  .Append(':').Append(n.Cleared).Append(':').Append(n.Raided).Append(':').Append(sim.TotalGold).Append('|');
            }
            return sb.ToString();
        }

        [Test]
        public void SameSeedAndCommands_GiveTheSameDungeonProgress_Over20Days()
        {
            // 첫 던전 체력을 낮춰 며칠 안에 공략이 나게 한다(노르마의 모든 분기를 지나는 결정성 확인).
            SimulationParameters Make() => new SimulationParameters
            {
                CombatNoise = 0.2, RumourFalseRate = 0, DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false,
                FirstDungeonHpPerDanger = 4, DungeonHpPerDanger = 4,
            };

            string a = Run(7, Make());
            string b = Run(7, Make());

            Assert.AreEqual(a, b);
            StringAssert.Contains("True", a, "20일 안에 한 번은 공략이 나야 이 테스트가 노르마 경로를 덮는다");
        }

        #endregion
    }
}
