using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §7.1 기본값과 §4.2 품목·레시피 표가 코드에 그대로 들어 있는지 고정한다.
    [TestFixture]
    public class SimulationParametersTests
    {
        [Test]
        public void Defaults_MatchSpecSection71_AndValidate()
        {
            var p = SimulationParameters.Default;
            p.Validate();

            Assert.AreEqual(20, p.InitialPopulation);
            Assert.AreEqual(2.0, p.PopGrowthPerSuccess);
            Assert.AreEqual(250.0, p.InitialDanger);
            Assert.AreEqual(20.0, p.SupplyValueAlpha);
            Assert.AreEqual(0.08, p.BreakRateWeapon);
            Assert.AreEqual(0.05, p.BreakRateArmor);
            Assert.AreEqual(1.0, p.RaidChanceOnFail);
            Assert.AreEqual(7, p.DungeonDeadlineDays);
            Assert.AreEqual(36.0, p.DungeonHpPerDanger);
            Assert.AreEqual(32.0, p.FirstDungeonHpPerDanger);
            Assert.AreEqual(3.0, p.FailBreakMultiplier);
            Assert.AreEqual(0.5, p.ClearBonusSupplyRate);
            Assert.AreEqual(0.25, p.ClearBonusManaShare);
            Assert.AreEqual(110.0, p.DangerStepOnClear);
            Assert.AreEqual(20.0, p.DangerPerFail);
            Assert.AreEqual(20.0, p.DangerPerDayLeft);
            Assert.IsTrue(p.RepairDefeatEndsGame);
            Assert.AreEqual(3.75, p.DefenseCoefPerPop);
            Assert.AreEqual(0.0475, p.EnvFatigueRate);
            Assert.AreEqual(40, p.PotionHeal);
            Assert.AreEqual(20, p.MaxTurns);
            Assert.AreEqual(0.1, p.GuildWeightFloor);
            Assert.AreEqual(1.0, p.GuildStockRatio);
            Assert.AreEqual(2, p.RationStockDays);
            Assert.AreEqual(200, p.MagicPegValue);
            Assert.AreEqual(25, p.MLife);
            Assert.AreEqual(2000, p.InitialPlayerGold);
            Assert.AreEqual(30000, p.InitialMarketCash);
            Assert.AreEqual(10000, p.InitialGuildGold);
            Assert.AreEqual(50, p.InitialCapWarehouse);
            Assert.AreEqual(20, p.InitialCapCraft);
            Assert.AreEqual(20, p.InitialCapCounter);
            Assert.AreEqual(10, p.RepairFeeBase);
            Assert.AreEqual(0.7, p.PriceCurveK);
            Assert.AreEqual(0.75, p.AdventurerMoneyShare);
            Assert.AreEqual(0.5, p.ManaStonePerCapita);
            Assert.AreEqual(0, p.MaintBase);
            Assert.AreEqual(0, p.MaintPerSlot);
            Assert.AreEqual(0.30, p.RaidLossRate);
            Assert.AreEqual(0.60, p.DamagedWarehouseRate);
            CollectionAssert.AreEqual(new[] { 0.3, 0.4, 0.2, 0.1 }, p.EventCountWeights);
        }

        [Test]
        public void ItemTables_MatchSpecSection42()
        {
            var p = SimulationParameters.Default;

            Assert.AreEqual(150, p.BaseBuyPriceOf(ItemId.IronOre));
            Assert.AreEqual(100, p.BaseBuyPriceOf(ItemId.Leather));
            Assert.AreEqual(100, p.BaseBuyPriceOf(ItemId.Herb));
            Assert.AreEqual(100, p.BaseBuyPriceOf(ItemId.Foodstuff));
            Assert.AreEqual(200, p.BaseBuyPriceOf(ItemId.ManaStone));
            Assert.AreEqual(450, p.BaseValueOf(ItemId.IronSword));
            Assert.AreEqual(450, p.BaseValueOf(ItemId.LeatherArmor));
            Assert.AreEqual(75, p.BaseValueOf(ItemId.Potion));
            Assert.AreEqual(50, p.BaseValueOf(ItemId.Rations));

            Assert.AreEqual(0.60, p.RatioOf(ItemId.ManaStone));
            Assert.AreEqual(0.15, p.RatioOf(ItemId.Foodstuff));
            Assert.AreEqual(0.20, p.RatioOf(ItemId.Herb));
            Assert.AreEqual(0.20, p.RatioOf(ItemId.IronOre));
            Assert.AreEqual(0.15, p.RatioOf(ItemId.Leather));

            Assert.AreEqual(4, p.BuyWeight[(int)ItemId.Rations]);
            Assert.AreEqual(3, p.BuyWeight[(int)ItemId.IronSword]);
            Assert.AreEqual(3, p.BuyWeight[(int)ItemId.LeatherArmor]);
            Assert.AreEqual(1, p.BuyWeight[(int)ItemId.Potion]);
            foreach (var product in ItemIds.Products)
            {
                Assert.AreEqual(product == ItemId.Rations ? 8 : 12, p.InitialGuildProductStock[(int)product], product.ToString());
                Assert.AreEqual(product == ItemId.Rations ? 8 : 4, p.InitialPlayerStock[(int)product], product.ToString());
            }
        }

        [Test]
        public void Default_ReturnsAFreshInstance_SoArraysDoNotLeak()
        {
            var a = SimulationParameters.Default;
            a.BaseBuyPrice[(int)ItemId.IronOre] = 1;

            Assert.AreEqual(150, SimulationParameters.Default.BaseBuyPriceOf(ItemId.IronOre));
        }

        [Test]
        public void SupplyValue_IsAlphaTimesDanger_WithoutOutcomeMultiplier()
        {
            var p = SimulationParameters.Default;

            Assert.AreEqual(5000.0, MiningModel.SupplyValue(250.0, p), 1e-9, "20 · 250 — 대성공/성공/실패 구분 없음(§5.1)");
            Assert.AreEqual(5000.0, MiningModel.Day1SupplyValue(p), 1e-9);
            Assert.AreEqual(20.0, MiningModel.SupplyValue(0.2, p), 1e-9, "D는 최소 1로 올려 쓴다(§6)");
        }

        [Test]
        public void Validate_RejectsBadDungeonNormaValues()
        {
            Assert.Throws<ArgumentException>(() => new SimulationParameters { DungeonDeadlineDays = 0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { DungeonHpPerDanger = 0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FirstDungeonHpPerDanger = -1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { FailBreakMultiplier = -0.1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { ClearBonusSupplyRate = -1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { ClearBonusManaShare = 1.5 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { DangerStepOnClear = double.NaN }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { DangerPerFail = double.PositiveInfinity }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { DangerPerDayLeft = double.NaN }.Validate());
        }

        [Test]
        public void Validate_AllowsRatiosThatDoNotSumToOne_ButRejectsNegativeOnes()
        {
            Assert.DoesNotThrow(() => SimulationParameters.Default.Validate(), "기본값의 합은 1.3이다");

            var ratio = SimulationParameters.Default.MaterialRatio;
            ratio[(int)ItemId.ManaStone] = -0.1;

            Assert.Throws<ArgumentException>(() => new SimulationParameters { MaterialRatio = ratio }.Validate());
        }

        [Test]
        public void Validate_RejectsBrokenValues()
        {
            Assert.Throws<ArgumentException>(() => new SimulationParameters { InitialDanger = 0.5 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { EventCountWeights = new[] { 0.5, 0.5, 0.5, 0.5 } }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { RaidChanceOnFail = 1.5 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { MaxTurns = 0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { GuildStockRatio = -0.1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { RationStockDays = 0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { PriceCurveK = -0.1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { PriceCurveK = double.NaN }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { AdventurerMoneyShare = 0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { AdventurerMoneyShare = 1.0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { ManaStonePerCapita = 0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { CombatNoise = 1.0 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { CombatNoise = -0.1 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { RumourFalseRate = 1.5 }.Validate());
            Assert.Throws<ArgumentException>(() => new SimulationParameters { InitialPlayerStock = new int[3] }.Validate(), "길이 오류");
            Assert.Throws<ArgumentException>(() => new SimulationParameters { BaseBuyPrice = new int[ItemIds.Count] }.Validate());
        }

        [Test]
        public void BreakRateOf_OnlyEquipmentBreaks()
        {
            var p = SimulationParameters.Default;

            Assert.AreEqual(0.08, p.BreakRateOf(ItemId.IronSword));
            Assert.AreEqual(0.05, p.BreakRateOf(ItemId.LeatherArmor));
            Assert.AreEqual(0.0, p.BreakRateOf(ItemId.Potion));
        }

        // ── 품목·레시피 (§4.1, §4.2) ──────────────────────────────

        [Test]
        public void ManaStone_IsAppendedLast_AndRegisteredLastAsMaterial()
        {
            Assert.AreEqual(8, (int)ItemId.ManaStone, "append-only enum: 기존 값은 안 움직인다");
            Assert.AreEqual(7, (int)ItemId.Rations);
            Assert.AreEqual(9, ItemIds.Count);
            CollectionAssert.AreEqual(
                new[] { ItemId.IronOre, ItemId.Leather, ItemId.Herb, ItemId.Foodstuff, ItemId.ManaStone }, ItemIds.Materials);
            Assert.IsTrue(ItemIds.IsMaterial(ItemId.ManaStone));
            Assert.IsFalse(ItemIds.IsProduct(ItemId.ManaStone));
        }

        [Test]
        public void DefaultRecipes_FollowSpecSection42()
        {
            var book = RecipeBook.Default;

            AssertRecipe(book, ItemId.IronOre, 2, ItemId.IronSword, 1);
            AssertRecipe(book, ItemId.Leather, 3, ItemId.LeatherArmor, 1);
            AssertRecipe(book, ItemId.Herb, 1, ItemId.Potion, 2);
            AssertRecipe(book, ItemId.Foodstuff, 1, ItemId.Rations, 3);
            Assert.IsFalse(book.HasRecipeFor(ItemId.ManaStone), "마석은 비가공 특수재");
            Assert.AreEqual(4, book.Recipes.Count);
        }

        [Test]
        public void ThreeArgRecipe_DefaultsToOneOutput_AndZeroOutputIsRejected()
        {
            Assert.AreEqual(1, new CraftingRecipe(ItemId.IronOre, 2, ItemId.IronSword).OutputCount);
            Assert.Throws<ArgumentOutOfRangeException>(() => new CraftingRecipe(ItemId.Herb, 1, ItemId.Potion, 0));
        }

        static void AssertRecipe(RecipeBook book, ItemId material, int input, ItemId product, int output)
        {
            var r = book.OfMaterial(material);
            Assert.AreEqual(input, r.InputCount, material.ToString());
            Assert.AreEqual(product, r.Product, material.ToString());
            Assert.AreEqual(output, r.OutputCount, material.ToString());
            Assert.AreEqual(material, book.MaterialOf(product));
        }

        // ── 시세표 (DailyQuote) ───────────────────────────────────

        [Test]
        public void ItemQuote_DeltaIsCurrentMinusPrevious_AndZeroOnDayOne()
        {
            Assert.AreEqual(15, ItemQuote.WithPrevious(115, 100, 0).Delta);
            Assert.AreEqual(-5, ItemQuote.WithPrevious(95, 100, 0).Delta);
            Assert.AreEqual(0, ItemQuote.WithPrevious(100, null, 0).Delta, "1일 차에는 어제가 없다");
            Assert.AreEqual(7, ItemQuote.WithPrevious(100, null, 7).MarketStock);
        }
    }
}
