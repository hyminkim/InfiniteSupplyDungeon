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
        public void Dungeon_StartsAtInitialDanger_WithNoLastResult()
        {
            var d = new DungeonState(P);

            Assert.AreEqual(250.0, d.Danger);
            Assert.IsNull(d.LastResult);
            Assert.IsNull(d.LastProgress);
        }

        [Test]
        public void Dungeon_ApplyNight_StoresResultProgressAndNextDanger()
        {
            var d = new DungeonState(P);

            d.ApplyNight(OutcomeGrade.Success, 0.75, 260.0);

            Assert.AreEqual(OutcomeGrade.Success, d.LastResult);
            Assert.AreEqual(0.75, d.LastProgress.Value, 1e-12);
            Assert.AreEqual(260.0, d.Danger);
        }

        [Test]
        public void Dungeon_ApplyNight_ClampsDangerAtOne()
        {
            var d = new DungeonState(P);

            d.ApplyNight(OutcomeGrade.GreatSuccess, 1.0, -50.0);

            Assert.AreEqual(1.0, d.Danger, "§6: D ≥ 1.0");
        }

        [Test]
        public void Dungeon_ApplyNight_RejectsProgressOutsideZeroToOne()
        {
            var d = new DungeonState(P);

            Assert.Throws<ArgumentOutOfRangeException>(() => d.ApplyNight(OutcomeGrade.Success, 1.5, 250));
            Assert.Throws<ArgumentOutOfRangeException>(() => d.ApplyNight(OutcomeGrade.Success, -0.1, 250));
            Assert.Throws<ArgumentOutOfRangeException>(() => d.ApplyNight(OutcomeGrade.Success, 0.5, double.NaN));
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
            Assert.AreEqual(0.5, g.QuotaRatio);
            foreach (var product in ItemIds.Products) Assert.AreEqual(16, g.ProductStockOf(product), product.ToString());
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

            g.SellProduct(ItemId.IronSword, 12);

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

            Assert.AreEqual(18, g.ProductStockOf(ItemId.IronSword));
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
