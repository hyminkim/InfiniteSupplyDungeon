using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // R&D 기획서 v1.0: 비용·효과 공식(§3.3), 즉시 적용 규칙(§3.1), 거절 사유와 엣지 케이스(§5).
    [TestFixture]
    public class ResearchTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        static EconomySimulation SimWithStones(int stones, int seed = 1)
        {
            var sim = DomainTestFactory.Sim(seed);
            sim.Shop.AddToWarehouse(ItemId.ManaStone, stones);
            return sim;
        }

        #region 공식

        [Test]
        public void Cost_IsLinearInTheCompletedLevel()
        {
            Assert.AreEqual(2, ResearchModel.Cost(ResearchId.Warehouse, 0, P));
            Assert.AreEqual(4, ResearchModel.Cost(ResearchId.Warehouse, 1, P));
            Assert.AreEqual(3, ResearchModel.Cost(ResearchId.Weapon, 0, P));
            Assert.AreEqual(6, ResearchModel.Cost(ResearchId.Weapon, 1, P));
            Assert.AreEqual(5, ResearchModel.Cost(ResearchId.FuturesUnlock, 0, P));
            Assert.AreEqual(4, ResearchModel.Cost(ResearchId.FuturesLeverage, 0, P));
            Assert.AreEqual(7, ResearchModel.Cost(ResearchId.FuturesLeverage, 1, P));
        }

        [Test]
        public void TabsRepeatabilityAndPrerequisites_FollowTheMasterTable()
        {
            Assert.AreEqual(ResearchTab.Expansion, ResearchModel.TabOf(ResearchId.Workshop));
            Assert.AreEqual(ResearchTab.Quality, ResearchModel.TabOf(ResearchId.Weapon));
            Assert.AreEqual(ResearchTab.Quality, ResearchModel.TabOf(ResearchId.Potion));
            Assert.AreEqual(ResearchTab.Contract, ResearchModel.TabOf(ResearchId.FuturesUnlock));
            Assert.AreEqual(ResearchTab.Contract, ResearchModel.TabOf(ResearchId.FuturesLeverage));

            foreach (var id in ResearchIds.All) Assert.AreEqual(id != ResearchId.FuturesUnlock, ResearchModel.IsRepeatable(id), id.ToString());

            Assert.AreEqual(ResearchId.FuturesUnlock, ResearchModel.Prerequisite(ResearchId.FuturesLeverage));
            foreach (var id in ResearchIds.All)
                if (id != ResearchId.FuturesLeverage) Assert.IsNull(ResearchModel.Prerequisite(id), id.ToString());
        }

        [Test]
        public void Codes_AreRnd001ToRnd008InEnumOrder()
        {
            Assert.AreEqual(8, ResearchIds.All.Length);
            for (int i = 0; i < ResearchIds.All.Length; i++)
            {
                Assert.AreEqual(i, (int)ResearchIds.All[i]);
                Assert.AreEqual("RND-00" + (i + 1), ResearchIds.Code(ResearchIds.All[i]));
            }
        }

        [Test]
        public void Effects_FollowTheLinearFormulas()
        {
            Assert.AreEqual(70, ResearchModel.WarehouseCapacity(1, P));
            Assert.AreEqual(30, ResearchModel.CounterCapacity(1, P));
            Assert.AreEqual(30, ResearchModel.CraftCapacity(1, P));
            Assert.AreEqual(20, ResearchModel.AtkPerSword(1, P), 1e-9);
            Assert.AreEqual(30, ResearchModel.DefPerArmor(1, P), 1e-9);
            Assert.AreEqual(55, ResearchModel.PotionHeal(1, P));
            Assert.AreEqual(562, ResearchModel.BaseValue(ItemId.IronSword, 1, P), "floor(450 × 1.25)");
            Assert.AreEqual(93, ResearchModel.BaseValue(ItemId.Potion, 1, P), "floor(75 × 1.25) = 93");
            Assert.AreEqual(50, ResearchModel.BaseValue(ItemId.Rations, 0, P));
        }

        [Test]
        public void QualityLevel_IsZeroForRations()
        {
            var state = new ResearchState(new[] { 0, 0, 0, 3, 3, 3 });
            Assert.AreEqual(3, ResearchModel.QualityLevelOf(ItemId.IronSword, state));
            Assert.AreEqual(3, ResearchModel.QualityLevelOf(ItemId.LeatherArmor, state));
            Assert.AreEqual(3, ResearchModel.QualityLevelOf(ItemId.Potion, state));
            Assert.AreEqual(0, ResearchModel.QualityLevelOf(ItemId.Rations, state));
        }

        [Test]
        public void Value_ShowsCurrentAndNextForEveryResearch()
        {
            Assert.AreEqual(50, ResearchModel.Value(ResearchId.Warehouse, 0, P));
            Assert.AreEqual(70, ResearchModel.Value(ResearchId.Warehouse, 1, P));
            Assert.AreEqual(0, ResearchModel.Value(ResearchId.FuturesUnlock, 0, P));
            Assert.AreEqual(2.0, ResearchModel.Value(ResearchId.FuturesUnlock, 1, P), 1e-9);
            Assert.AreEqual(2.0, ResearchModel.Value(ResearchId.FuturesLeverage, 0, P), 1e-9);
            Assert.AreEqual(3.0, ResearchModel.Value(ResearchId.FuturesLeverage, 1, P), 1e-9);
        }

        [Test]
        public void Parameters_RejectOutOfRangeResearchValues()
        {
            Assert.Throws<ArgumentException>(() => new SimulationParameters { RndWarehouseBaseCost = 0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { RndWarehouseCapStep = 4 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { RndQualityPriceScale = 1.5 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { RndFuturesBaseMultiplier = 1.0 }.Validate());
            Assert.DoesNotThrow(() => new SimulationParameters().Validate());
        }

        #endregion

        #region 확장 (즉시 적용)

        [Test]
        public void Expansion_RaisesEachCapacityAndSpendsTheManaStone()
        {
            var sim = SimWithStones(6);
            Assert.AreEqual(50, sim.Shop.WarehouseBaseCapacity);
            Assert.AreEqual(20, sim.Shop.CounterCapacity);
            Assert.AreEqual(20, sim.Shop.CraftCapacity);

            Assert.AreEqual(2, sim.PerformResearch(ResearchId.Warehouse));
            Assert.AreEqual(70, sim.Shop.WarehouseBaseCapacity);
            Assert.AreEqual(4, sim.Shop.WarehouseOf(ItemId.ManaStone));

            sim.PerformResearch(ResearchId.Counter);
            Assert.AreEqual(30, sim.Shop.CounterCapacity);

            sim.PerformResearch(ResearchId.Workshop);
            Assert.AreEqual(30, sim.Shop.CraftCapacity);

            Assert.AreEqual(0, sim.Shop.WarehouseOf(ItemId.ManaStone));
            Assert.AreEqual(6, sim.ManaStoneResearchTotal);
            Assert.AreEqual(1, sim.Research.LevelOf(ResearchId.Warehouse));
        }

        [Test]
        public void SecondLevel_CostsMoreAndStacks()
        {
            var sim = SimWithStones(6);
            sim.PerformResearch(ResearchId.Warehouse);
            Assert.AreEqual(4, sim.PerformResearch(ResearchId.Warehouse));
            Assert.AreEqual(90, sim.Shop.WarehouseBaseCapacity);
            Assert.AreEqual(0, sim.Shop.WarehouseOf(ItemId.ManaStone));
        }

        [Test]
        public void DamagedWarehouse_ExpansionRecomputesTheEffectiveCapacityAndRepairLevel()
        {
            var sim = SimWithStones(2);
            sim.Shop.Raid(); // 창고 손상
            Assert.IsTrue(sim.Shop.WarehouseDamaged);
            Assert.AreEqual(30, sim.Shop.EffectiveWarehouseCapacity, "floor(50 × 0.6)");
            Assert.AreEqual(500, sim.Shop.RepairCost, "10 × 창고 기본 용량 50");

            // 습격은 마석도 30% 털지만 2개는 floor(0.6)=0이라 그대로다.
            sim.PerformResearch(ResearchId.Warehouse);

            Assert.IsTrue(sim.Shop.WarehouseDamaged, "연구가 손상을 고치지는 않는다");
            Assert.AreEqual(70, sim.Shop.WarehouseBaseCapacity);
            Assert.AreEqual(42, sim.Shop.EffectiveWarehouseCapacity, "floor(70 × 0.6)");
            Assert.AreEqual(2, sim.Shop.WarehouseLevel);
            Assert.AreEqual(700, sim.Shop.RepairCost, "10 × 창고 기본 용량 70");
        }

        [Test]
        public void Workshop_ExpansionAddsFreeSpaceTheSameDay()
        {
            var sim = SimWithStones(2);
            sim.Shop.AddToWarehouse(ItemId.IronOre, 10);
            sim.LoadWorkshop(ItemId.IronOre, 5); // 철광석 2개 = 1회 가공 → 5회
            Assert.AreEqual(5, sim.Shop.WorkshopUsed);
            int before = sim.Shop.FreeWorkshopSpace;

            sim.PerformResearch(ResearchId.Workshop);

            Assert.AreEqual(5, sim.Shop.WorkshopUsed, "이미 올린 재료는 그대로");
            Assert.AreEqual(before + 10, sim.Shop.FreeWorkshopSpace);
        }

        #endregion

        #region 거절

        [Test]
        public void NotEnoughManaStone_IsRejectedWithoutChange()
        {
            var sim = SimWithStones(1);
            Assert.AreEqual(DomainError.NotEnoughManaStone, sim.CanResearch(ResearchId.Warehouse));
            Assert.Throws<InvalidOperationException>(() => sim.PerformResearch(ResearchId.Warehouse));
            Assert.AreEqual(1, sim.Shop.WarehouseOf(ItemId.ManaStone));
            Assert.AreEqual(0, sim.Research.LevelOf(ResearchId.Warehouse));
            Assert.AreEqual(50, sim.Shop.WarehouseBaseCapacity);
        }

        [Test]
        public void FuturesLeverage_IsLockedUntilFuturesUnlock()
        {
            var sim = SimWithStones(100);
            Assert.AreEqual(DomainError.ResearchLocked, sim.CanResearch(ResearchId.FuturesLeverage), "마석이 넘쳐도 선행이 먼저");

            sim.PerformResearch(ResearchId.FuturesUnlock);
            Assert.AreEqual(DomainError.None, sim.CanResearch(ResearchId.FuturesLeverage));
        }

        [Test]
        public void FuturesUnlock_CannotBeDoneTwice()
        {
            var sim = SimWithStones(100);
            sim.PerformResearch(ResearchId.FuturesUnlock);
            Assert.AreEqual(DomainError.ResearchCompleted, sim.CanResearch(ResearchId.FuturesUnlock));
            Assert.Throws<InvalidOperationException>(() => sim.PerformResearch(ResearchId.FuturesUnlock));
            Assert.AreEqual(1, sim.Research.LevelOf(ResearchId.FuturesUnlock));
        }

        [Test]
        public void MaxLevel_StopsRepeatableResearch()
        {
            var sim = SimWithStones(1000000);
            for (int i = 0; i < ResearchState.MaxLevel; i++) sim.PerformResearch(ResearchId.Workshop);

            Assert.AreEqual(ResearchState.MaxLevel, sim.Research.LevelOf(ResearchId.Workshop));
            Assert.AreEqual(DomainError.ResearchMaxLevel, sim.CanResearch(ResearchId.Workshop));
            Assert.AreEqual(20 + 10 * ResearchState.MaxLevel, sim.Shop.CraftCapacity);
        }

        [Test]
        public void Research_IsTradingOnly()
        {
            var sim = SimWithStones(10);
            sim.OpenBusiness();
            Assert.AreEqual(DomainError.WrongStage, sim.CanResearch(ResearchId.Warehouse));
            Assert.Throws<InvalidOperationException>(() => sim.PerformResearch(ResearchId.Warehouse));
        }

        [Test]
        public void ResearchState_RestoreConstructorValidates()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResearchState(new[] { -1 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResearchState(new[] { ResearchState.MaxLevel + 1 }));
            Assert.Throws<ArgumentException>(() => new ResearchState(new int[9]));
            Assert.AreEqual(3, new ResearchState(new[] { 3 }).LevelOf(ResearchId.Warehouse));
        }

        [Test]
        public void SpendManaStone_GuardsItsArguments()
        {
            var shop = DomainTestFactory.Shop();
            shop.AddToWarehouse(ItemId.ManaStone, 3);
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.SpendManaStone(0));
            Assert.Throws<InvalidOperationException>(() => shop.SpendManaStone(4));
            shop.SpendManaStone(3);
            Assert.AreEqual(0, shop.WarehouseOf(ItemId.ManaStone));
        }

        #endregion

        #region 선물 거래

        [Test]
        public void Futures_UnlockGivesTwoTimesAndEachExtensionAddsOne()
        {
            var sim = SimWithStones(9);
            Assert.IsFalse(sim.Research.IsFuturesUnlocked);
            Assert.AreEqual(0.0, ResearchModel.FuturesMaxLeverage(sim.Research, P), 1e-9);

            sim.PerformResearch(ResearchId.FuturesUnlock);
            Assert.IsTrue(sim.Research.IsFuturesUnlocked);
            Assert.AreEqual(2.0, ResearchModel.FuturesMaxLeverage(sim.Research, P), 1e-9);

            sim.PerformResearch(ResearchId.FuturesLeverage);
            Assert.AreEqual(3.0, ResearchModel.FuturesMaxLeverage(sim.Research, P), 1e-9);
            Assert.AreEqual(0, sim.Shop.WarehouseOf(ItemId.ManaStone), "5 + 4 = 9");
        }

        #endregion

        #region 품질 · 기준가 (야간 / 익일 아침)

        [Test]
        public void WeaponResearch_ChangesThatNightsExpedition()
        {
            var control = SimWithStones(0, seed: 7);
            var researched = SimWithStones(3, seed: 7);
            researched.PerformResearch(ResearchId.Weapon);

            control.OpenBusiness();
            researched.OpenBusiness();
            var plain = control.EndDay();
            var better = researched.EndDay();

            Assert.Greater(better.Depth, plain.Depth, "철검 ATK 10 → 20이라 같은 장비로 더 깊이 들어간다");
        }

        [Test]
        public void ExpeditionSimulator_HealOverrideMatchesAParameterSetWithThatHeal()
        {
            var viaArgument = ExpeditionSimulator.Simulate(P, 250, 20, 200, 300, 1.0, 20, potionHeal: 100);
            var viaParameter = ExpeditionSimulator.Simulate(new SimulationParameters { PotionHeal = 100 }, 250, 20, 200, 300, 1.0, 20);

            Assert.AreEqual(viaParameter.Grade, viaArgument.Grade);
            Assert.AreEqual(viaParameter.Depth, viaArgument.Depth, 1e-9);
            Assert.AreEqual(viaParameter.PotionsUsed, viaArgument.PotionsUsed);
        }

        [Test]
        public void QualityResearch_RaisesTheBasePriceFromTheNextMorningOnly()
        {
            var sim = SimWithStones(3);
            int priceToday = sim.CurrentQuote[ItemId.IronSword].Price;
            Assert.AreEqual(450, sim.BaseValueToday(ItemId.IronSword));

            sim.PerformResearch(ResearchId.Weapon);

            Assert.AreEqual(450, sim.BaseValueToday(ItemId.IronSword), "낮에 연구해도 오늘 기준가는 그대로");
            Assert.AreEqual(priceToday, sim.CurrentQuote[ItemId.IronSword].Price, "오늘 시세도 그대로");

            sim.OpenBusiness();
            sim.EndDay();

            Assert.AreEqual(562, sim.BaseValueToday(ItemId.IronSword), "익일 아침 floor(450 × 1.25)");
            Assert.AreEqual(450, sim.BaseValueToday(ItemId.LeatherArmor), "다른 품목은 영향 없음");
            Assert.AreEqual(50, sim.BaseValueToday(ItemId.Rations));
        }

        [Test]
        public void ProductPrice_UsesTheGivenBaseValues()
        {
            var need = Arr.Ints((ItemId.IronSword, 20), (ItemId.LeatherArmor, 20), (ItemId.Potion, 20), (ItemId.Rations, 20));
            var plain = ProductPriceModel.Compute(P, P.BaseValue, need, need, 1.0);
            var raised = ProductPriceModel.Compute(P, Arr.Ints((ItemId.IronSword, 562)), need, need, 1.0);

            Assert.AreEqual(450, plain[(int)ItemId.IronSword]);
            Assert.AreEqual(562, raised[(int)ItemId.IronSword], "S = N, 지수 1 → 기초가 그대로");
            Assert.AreEqual(1, raised[(int)ItemId.Potion], "넘긴 배열에 없는 칸은 기초가 0 → 최소 1");
        }

        #endregion

        #region 결정성 · 장부

        [Test]
        public void Research_DrawsNoRandomNumbers()
        {
            var rng = new DrawCountingRandom(3);
            var sim = new EconomySimulation(DomainTestFactory.Params(), rng);
            sim.Initialize();
            sim.Shop.AddToWarehouse(ItemId.ManaStone, 20);
            int before = rng.Draws;

            sim.PerformResearch(ResearchId.Warehouse);
            sim.PerformResearch(ResearchId.Weapon);
            sim.PerformResearch(ResearchId.FuturesUnlock);

            Assert.AreEqual(before, rng.Draws);
        }

        [Test]
        public void Research_LeavesTheGoldLedgerBalanced()
        {
            var sim = SimWithStones(10);
            long gold = sim.TotalGold;
            sim.PerformResearch(ResearchId.Warehouse);
            sim.PerformResearch(ResearchId.Armor);

            Assert.AreEqual(gold, sim.TotalGold, "마석은 통화가 아니다");
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
            Assert.AreEqual(5, sim.ManaStoneResearchTotal);
        }

        #endregion
    }
}
