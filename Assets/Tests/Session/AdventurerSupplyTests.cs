using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // UI 개편 1단계의 세션 데이터: 모험가 보급률, 밤 보고의 보급률·공략 여부, 원정 기록, 던전 기한, 끝 화면 통계.
    [TestFixture]
    public class AdventurerSupplyTests
    {
        static SimulationParameters Params(int rationStockDays = 2, int deadline = 100000) => new SimulationParameters
        {
            CombatNoise = 0, RumourFalseRate = 0, DungeonDeadlineDays = deadline, RepairDefeatEndsGame = false, RationStockDays = rationStockDays,
        };

        [Test]
        public void RatioOf_ClampsAndTreatsZeroMaxAsFull()
        {
            Assert.AreEqual(0.5f, AdventurerSupplyView.RatioOf(5, 10), 1e-6f);
            Assert.AreEqual(1f, AdventurerSupplyView.RatioOf(30, 10), 1e-6f);
            Assert.AreEqual(0f, AdventurerSupplyView.RatioOf(-3, 10), 1e-6f);
            Assert.AreEqual(1f, AdventurerSupplyView.RatioOf(0, 0), 1e-6f);
            Assert.AreEqual(1f, AdventurerSupplyView.RatioOf(7, 0), 1e-6f);
        }

        [Test]
        public void Supply_EquipmentPotionsAreHeldOverPopulation_ClampedToOne()
        {
            var rig = SessionTestFactory.NewRig(1, Params());
            var a = rig.Sim.Adventurers;
            int n = a.Count;
            a.AddEquipment(n / 2, n * 3);
            a.AddPotions(n);

            var supply = rig.Session.AdventurerSupply;
            Assert.AreEqual(ItemId.IronSword, supply.Weapon.Item);
            Assert.AreEqual(ItemId.LeatherArmor, supply.Armor.Item);
            Assert.AreEqual(ItemId.Potion, supply.Potion.Item);
            Assert.AreEqual(ItemId.Rations, supply.Rations.Item);
            Assert.AreEqual((float)(a.EquippedWeapons) / n, supply.Weapon.Ratio, 1e-5f);
            Assert.AreEqual(1f, supply.Armor.Ratio, 1e-6f, "최대를 넘으면 100%에서 멈춘다");
            Assert.AreEqual(1f, supply.Potion.Ratio, 1e-6f);
            Assert.AreEqual(4, supply.Rows.Count);
        }

        [Test]
        public void Supply_RationsUseTheStockDaysAndHaveNoUpgradeLevel()
        {
            var rig = SessionTestFactory.NewRig(1, Params(rationStockDays: 4));
            var a = rig.Sim.Adventurers;
            int held = a.HeldRations;
            a.AddRations(a.Count);
            var supply = rig.Session.AdventurerSupply;
            Assert.AreEqual((held + a.Count) / (float)(a.Count * 4), supply.Rations.Ratio, 1e-5f);
            Assert.AreEqual(-1, supply.Rations.UpgradeLevel);
        }

        [Test]
        public void Supply_UpgradeLevelsComeFromResearch()
        {
            var rig = SessionTestFactory.NewRig(1, Params());
            rig.Sim.Research.DevSetLevel(ResearchId.Weapon, 2);
            rig.Sim.Research.DevSetLevel(ResearchId.Armor, 1);
            var supply = rig.Session.AdventurerSupply;
            Assert.AreEqual(2, supply.Weapon.UpgradeLevel);
            Assert.AreEqual(1, supply.Armor.UpgradeLevel);
            Assert.AreEqual(0, supply.Potion.UpgradeLevel);
        }

        [Test]
        public void NightReport_CarriesTheSupplyFrozenBeforeEndDay()
        {
            var rig = SessionTestFactory.NewRig(1, Params());
            var s = rig.Session;
            rig.Sim.Adventurers.AddPotions(rig.Sim.Adventurers.Count);
            var morning = s.AdventurerSupply;
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            SessionTestFactory.ClearOverflow(s);
            var beforeNight = s.AdventurerSupply; // 영업이 끝난 뒤(구매 반영) 밤 직전
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);

            Assert.IsNotNull(s.Night.Supply);
            Assert.AreEqual(beforeNight.Weapon.Ratio, s.Night.Supply.Weapon.Ratio, 1e-6f);
            Assert.AreEqual(beforeNight.Potion.Ratio, s.Night.Supply.Potion.Ratio, 1e-6f);
            Assert.AreEqual(beforeNight.Weapon.Ratio, s.AdventurerSupply.Weapon.Ratio, 1e-6f, "밤 동안은 EndDay 전 값");
            Assert.IsFalse(s.Night.Cleared);
        }

        [Test]
        public void ExpeditionLog_AppendsEachNight_AndHidesTonightDuringTheNight()
        {
            var rig = SessionTestFactory.NewRig(1, Params());
            var s = rig.Session;
            Assert.AreEqual(0, s.ExpeditionLog.Count);

            ToNight(s);
            Assert.AreEqual(0, s.ExpeditionLog.Count, "밤 동안은 오늘 밤을 뺀 값");
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(1, s.ExpeditionLog.Count);
            Assert.AreEqual(1, s.ExpeditionLog[0].Day);
            Assert.That(s.ExpeditionLog[0].HpDamageRatio, Is.InRange(0f, 1f));
            Assert.IsNotNull(s.ExpeditionLog[0].Supply);

            SessionTestFactory.FinishDay(s);
            Assert.AreEqual(2, s.ExpeditionLog.Count);
            Assert.AreEqual(2, s.ExpeditionLog[1].Day);
        }

        [Test]
        public void ExpeditionLog_ClearsAfterTheClearingNightIsShown()
        {
            // 장비·포션·식량이 넉넉하고 던전 체력이 낮아 첫 밤에 공략한다.
            var p = new SimulationParameters
            {
                InitialMarketCash = 100000, CombatNoise = 0, RumourFalseRate = 0, FirstDungeonHpPerDanger = 0.001, DungeonDeadlineDays = 7, RepairDefeatEndsGame = false,
                InitialGuildProductStock = Stock(),
            };
            var rig = SessionTestFactory.NewRig(1, p);
            var s = rig.Session;
            // 먼저 실패하는 밤 하나를 쌓을 수 없으므로(첫 밤에 공략) 기록이 있다고 가정하지 않고, 공략 뒤 비어 있는지만 본다.
            ToNight(s);
            Assert.IsTrue(s.Night.Cleared, "첫 밤에 던전을 공략해야 이 테스트가 의미가 있다");
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(0, s.ExpeditionLog.Count, "공략하면 기록이 초기화된다");
        }

        static int[] Stock()
        {
            var stock = new int[ItemIds.Count];
            stock[(int)ItemId.IronSword] = 16;
            stock[(int)ItemId.LeatherArmor] = 16;
            stock[(int)ItemId.Potion] = 16;
            stock[(int)ItemId.Rations] = 16;
            return stock;
        }

        [Test]
        public void DungeonView_ExposesDeadlineAndDayInDungeon()
        {
            var rig = SessionTestFactory.NewRig(1, Params(deadline: 7));
            var d = rig.Session.Dungeon;
            Assert.AreEqual(7, d.DeadlineDays);
            Assert.AreEqual(1, d.DayInDungeon);
            Assert.AreEqual(6, d.DaysLeft);
        }

        [Test]
        public void MaxGold_TracksTheHighestGoldAfterCommands()
        {
            var rig = SessionTestFactory.NewRig(1, Params());
            var s = rig.Session;
            long start = s.Shop.Gold;
            Assert.AreEqual(start, s.MaxGold);

            // 매입하면 소지금이 줄지만 최고치는 그대로다.
            var material = ShopCatalog.TradeMaterials[0];
            Assert.IsTrue(s.SetBuy(material, 1).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.Less(s.Shop.Gold, start);
            Assert.AreEqual(start, s.MaxGold);
        }

        [Test]
        public void MaxGold_IsRebuiltByReplayingSavedCommands()
        {
            var p = Params();
            var rigA = SessionTestFactory.NewRig(1, p);
            var recorded = new System.Collections.Generic.List<PlayAction>();
            rigA.Session.ActionApplied += recorded.Add;
            SessionTestFactory.FinishDay(rigA.Session);
            SessionTestFactory.FinishDay(rigA.Session);

            var rigB = SessionTestFactory.NewRig(1, p);
            var save = new SaveGame(SaveGame.CurrentVersion, 1, "", 3, recorded);
            Assert.IsTrue(SaveReplayer.Replay(rigB.Session, save).Ok);
            Assert.AreEqual(rigA.Session.MaxGold, rigB.Session.MaxGold);
            Assert.AreEqual(rigA.Session.ExpeditionLog.Count, rigB.Session.ExpeditionLog.Count);
        }

        static void ToNight(GameSession s)
        {
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);
        }
    }
}
