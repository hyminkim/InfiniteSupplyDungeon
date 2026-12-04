using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §4.3.2~§4.3.4 상태 클래스: 초기값과 보호 메서드(공식 없음).
    [TestFixture]
    public class StateClassesTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        #region DungeonState

        [Test]
        public void Dungeon_StartsAtInitialDanger_WithFirstDungeonHp_AndNoLastResult()
        {
            var d = new DungeonState(P);

            Assert.AreEqual(250.0, d.Danger);
            Assert.AreEqual(8000.0, d.MaxHp, 1e-9, "32 × 250");
            Assert.AreEqual(8000.0, d.Hp, 1e-9);
            Assert.AreEqual(1, d.DungeonNumber);
            Assert.AreEqual(1, d.DayInDungeon);
            Assert.AreEqual(0, d.FailsThisDungeon);
            Assert.AreEqual(6, d.DaysLeft, "7 − 1");
            Assert.IsFalse(d.IsCleared);
            Assert.IsNull(d.LastResult);
        }

        [Test]
        public void Dungeon_ApplyNight_ReducesHp_StoresResult_AndCountsFails()
        {
            var d = new DungeonState(P);

            d.ApplyNight(OutcomeGrade.Success, 3000);
            Assert.AreEqual(OutcomeGrade.Success, d.LastResult);
            Assert.AreEqual(5000.0, d.Hp, 1e-9);
            Assert.AreEqual(0, d.FailsThisDungeon);

            d.ApplyNight(OutcomeGrade.Fail, 100);
            Assert.AreEqual(4900.0, d.Hp, 1e-9, "실패한 밤도 간 거리만큼 깎인다");
            Assert.AreEqual(1, d.FailsThisDungeon);
            Assert.AreEqual(250.0, d.Danger, "위험도는 던전 안에서 바뀌지 않는다");
        }

        [Test]
        public void Dungeon_ApplyNight_ClampsAtZero_AndGreatSuccessZeroesExactly()
        {
            var d = new DungeonState(P);
            d.ApplyNight(OutcomeGrade.Success, 1e9);
            Assert.AreEqual(0.0, d.Hp);
            Assert.IsTrue(d.IsCleared);

            var g = new DungeonState(P);
            g.ApplyNight(OutcomeGrade.GreatSuccess, 1.0);
            Assert.AreEqual(0.0, g.Hp, "대성공이면 피해량과 무관하게 정확히 0");
            Assert.IsTrue(g.IsCleared);
        }

        [Test]
        public void Dungeon_ApplyNight_RejectsNegativeOrNonFiniteDamage()
        {
            var d = new DungeonState(P);

            Assert.Throws<ArgumentOutOfRangeException>(() => d.ApplyNight(OutcomeGrade.Success, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => d.ApplyNight(OutcomeGrade.Success, double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => d.ApplyNight(OutcomeGrade.Success, double.PositiveInfinity));
        }

        [Test]
        public void Dungeon_AdvanceDay_CountsDown_DaysLeft()
        {
            var d = new DungeonState(P);

            for (int i = 0; i < 6; i++) d.AdvanceDay();

            Assert.AreEqual(7, d.DayInDungeon);
            Assert.AreEqual(0, d.DaysLeft);
        }

        [Test]
        public void Dungeon_OpenNext_ResetsHpDayAndFails_AndClampsDangerAtOne()
        {
            var d = new DungeonState(P);
            d.ApplyNight(OutcomeGrade.Fail, 10);
            d.AdvanceDay();

            d.OpenNext(320.0, 11520.0);

            Assert.AreEqual(320.0, d.Danger);
            Assert.AreEqual(11520.0, d.MaxHp);
            Assert.AreEqual(11520.0, d.Hp);
            Assert.AreEqual(2, d.DungeonNumber);
            Assert.AreEqual(1, d.DayInDungeon);
            Assert.AreEqual(0, d.FailsThisDungeon);

            d.OpenNext(-50.0, 36.0);
            Assert.AreEqual(1.0, d.Danger, "§6: D ≥ 1.0");
            Assert.Throws<ArgumentOutOfRangeException>(() => d.OpenNext(100, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => d.OpenNext(double.NaN, 100));
        }

        #endregion

        #region AdventurerMarket

        [Test]
        public void Adventurers_StartWithSpecInitialValues()
        {
            var a = new AdventurerMarket(P);

            Assert.AreEqual(20.0, a.Population);
            Assert.AreEqual(20, a.Count);
            Assert.AreEqual(30000, a.Cash);
            Assert.AreEqual(0, a.EquippedWeapons);
            Assert.AreEqual(0, a.EquippedArmors);
            Assert.AreEqual(0, a.HeldPotion);
        }

        [Test]
        public void Adventurers_Count_FloorsPopulation()
        {
            var a = new AdventurerMarket(P);

            a.SetPopulation(20.5);

            Assert.AreEqual(20.5, a.Population);
            Assert.AreEqual(20, a.Count, "사용 형태는 ⌊N⌋ (§4.3.3)");
        }

        [Test]
        public void Adventurers_EarnAndSpend_MoveCash_AndGuardTheBounds()
        {
            var a = new AdventurerMarket(P);

            a.Earn(500);
            a.Spend(30500);

            Assert.AreEqual(0, a.Cash);
            Assert.Throws<InvalidOperationException>(() => a.Spend(1), "가진 자금보다 많이 쓸 수 없다");
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Earn(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Spend(-1));
        }

        [Test]
        public void Adventurers_Equipment_AddThenBreak_NeverGoesNegative()
        {
            var a = new AdventurerMarket(P);
            a.AddEquipment(5, 3);
            a.AddPotions(4);

            a.Break(2, 1);
            a.UsePotions(3);

            Assert.AreEqual(3, a.EquippedWeapons);
            Assert.AreEqual(2, a.EquippedArmors);
            Assert.AreEqual(1, a.HeldPotion);
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Break(4, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Break(0, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.UsePotions(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.AddEquipment(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.AddPotions(-1));
        }

        [Test]
        public void Adventurers_SetPopulation_OnlyGrows_AndStaysAtLeastOne()
        {
            var a = new AdventurerMarket(P);

            a.SetPopulation(20.5);

            Assert.Throws<ArgumentOutOfRangeException>(() => a.SetPopulation(20.0), "이탈은 없다(§5.9-4)");
            Assert.Throws<ArgumentOutOfRangeException>(() => a.SetPopulation(0.5));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.SetPopulation(double.NaN));
        }

        #endregion

        #region GuildState

        [Test]
        public void Guild_StartsWithSpecInitialValues()
        {
            var g = new GuildState(P);

            Assert.AreEqual(10000, g.Gold);
            foreach (var product in ItemIds.Products) Assert.AreEqual(product == ItemId.Rations ? 8 : 12, g.ProductStockOf(product), product.ToString());
            foreach (var raw in ItemIds.Materials)
            {
                Assert.AreEqual(0, g.RawStockOf(raw), raw.ToString());
                Assert.AreEqual(0, g.BacklogOf(raw), raw.ToString());
            }
        }

        [Test]
        public void Guild_EarnAndSpend_GuardTheBounds()
        {
            var g = new GuildState(P);

            g.Earn(100);
            g.Spend(10100);

            Assert.AreEqual(0, g.Gold);
            Assert.Throws<InvalidOperationException>(() => g.Spend(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => g.Earn(-1));
        }

        [Test]
        public void Guild_SellProduct_ReducesStock_AndRejectsOversell()
        {
            var g = new GuildState(P);

            g.SellProduct(ItemId.IronSword, 8);

            Assert.AreEqual(4, g.ProductStockOf(ItemId.IronSword));
            Assert.Throws<ArgumentOutOfRangeException>(() => g.SellProduct(ItemId.IronSword, 5));
            Assert.Throws<ArgumentException>(() => g.SellProduct(ItemId.Herb, 1), "원재료는 완제품 재고가 아니다");
        }

        [Test]
        public void Guild_ReceiveRaw_OnlyMaterials()
        {
            var g = new GuildState(P);

            g.ReceiveRaw(ItemId.Herb, 6);

            Assert.AreEqual(6, g.RawStockOf(ItemId.Herb));
            Assert.Throws<ArgumentException>(() => g.ReceiveRaw(ItemId.Potion, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => g.ReceiveRaw(ItemId.Herb, -1));
        }

        [Test]
        public void Guild_ApplyCrafting_AddsProducts_AndReplacesRawWithLeftover()
        {
            var g = new GuildState(P);
            g.ReceiveRaw(ItemId.IronOre, 5);

            g.ApplyCrafting(Arr.Ints((ItemId.IronSword, 2)), Arr.Ints((ItemId.IronOre, 1)));

            Assert.AreEqual(14, g.ProductStockOf(ItemId.IronSword), "12 + 2");
            Assert.AreEqual(1, g.RawStockOf(ItemId.IronOre));
        }

        [Test]
        public void Guild_SetBacklog_ReplacesTheCarriedAmounts()
        {
            var g = new GuildState(P);

            g.SetBacklog(Arr.Ints((ItemId.Herb, 3), (ItemId.IronOre, 1)));
            g.SetBacklog(Arr.Ints((ItemId.Herb, 2)));

            Assert.AreEqual(2, g.BacklogOf(ItemId.Herb));
            Assert.AreEqual(0, g.BacklogOf(ItemId.IronOre), "덮어쓴다 — 누적하지 않는다");
            Assert.Throws<ArgumentOutOfRangeException>(() => g.SetBacklog(Arr.Ints((ItemId.Herb, -1))));
        }

        #endregion
    }
}
