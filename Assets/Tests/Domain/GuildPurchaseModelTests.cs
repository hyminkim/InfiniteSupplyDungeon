using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.3 길드 원재료 매입·마석 납품·이월(경제 개편: 플레이어가 사고 남은 물량 leftover 중 필요량만 영업 후 산다, 마석은 전량).
    // 예시 leftover: 마석 2 / 고기 9 / 약초 13 / 철광석 3 / 가죽 3.
    [TestFixture]
    public class GuildPurchaseModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;
        static readonly RecipeBook Recipes = RecipeBook.Default;

        static int[] Prices() => Arr.Ints((ItemId.IronOre, 150), (ItemId.Leather, 100), (ItemId.Herb, 100), (ItemId.Foodstuff, 100), (ItemId.ManaStone, 200));

        /// <summary>필요량이 넉넉해 leftover 전부가 '필요'한 경우.</summary>
        static int[] BigNeed() => Arr.Ints((ItemId.IronOre, 999), (ItemId.Leather, 999), (ItemId.Herb, 999), (ItemId.Foodstuff, 999));

        static int[] Leftover() => Arr.Ints((ItemId.ManaStone, 2), (ItemId.Foodstuff, 9), (ItemId.Herb, 13), (ItemId.IronOre, 3), (ItemId.Leather, 3));

        [Test]
        public void RichGuild_BuysTheWholeLeftoverWhenNeeded_AndDeliversMagicToTheKingdom()
        {
            var r = GuildPurchaseModel.Purchase(P, Recipes, Leftover(), Prices(), 10000, BigNeed(), Arr.Doubles(0.5));

            Assert.AreEqual(9, r.QtyGuild[(int)ItemId.Foodstuff]);
            Assert.AreEqual(2, r.QtyGuild[(int)ItemId.ManaStone]);
            // 400 + 900 + 1,300 + 450 + 300 = 3,350
            Assert.AreEqual(3350, r.Spend);
            Assert.AreEqual(400, r.MagicDelivery, "마석 2개 × 200");
            Assert.AreEqual(-2950, r.GuildGoldDelta);
            foreach (var raw in ItemIds.Materials) Assert.AreEqual(0, r.Backlog[(int)raw]);
        }

        [Test]
        public void BuysOnlyMinOfLeftoverAndNeed_TheRestGoesToBacklog()
        {
            // 필요: 철광석 1 / 가죽 3 / 약초 20 / 고기 0. 남은 물량: 철광석 3 / 가죽 3 / 약초 13 / 고기 9 / 마석 2.
            var need = Arr.Ints((ItemId.IronOre, 1), (ItemId.Leather, 3), (ItemId.Herb, 20), (ItemId.Foodstuff, 0));

            var r = GuildPurchaseModel.Purchase(P, Recipes, Leftover(), Prices(), 10000, need, Arr.Doubles(0.5));

            Assert.AreEqual(1, r.QtyGuild[(int)ItemId.IronOre], "필요 1 < 남은 3");
            Assert.AreEqual(3, r.QtyGuild[(int)ItemId.Leather]);
            Assert.AreEqual(13, r.QtyGuild[(int)ItemId.Herb], "필요 20 > 남은 13 → 남은 만큼");
            Assert.AreEqual(0, r.QtyGuild[(int)ItemId.Foodstuff], "필요 0이면 안 산다");
            Assert.AreEqual(2, r.Backlog[(int)ItemId.IronOre]);
            Assert.AreEqual(0, r.Backlog[(int)ItemId.Leather]);
            Assert.AreEqual(0, r.Backlog[(int)ItemId.Herb]);
            Assert.AreEqual(9, r.Backlog[(int)ItemId.Foodstuff], "안 산 물량은 모험가에게 돌아가 내일 시장에 다시 나온다");
            Assert.AreEqual(0, r.GuildRawIntake[(int)ItemId.Foodstuff]);
            Assert.AreEqual(150 + 300 + 1300 + 400, r.Spend, "철 1 + 가죽 3 + 약초 13 + 마석 2");
        }

        [Test]
        public void BuysNothing_WhenNothingIsLeft()
        {
            var r = GuildPurchaseModel.Purchase(P, Recipes, new int[ItemIds.Count], Prices(), 10000, BigNeed(), Arr.Doubles(0.5));

            Assert.AreEqual(0, r.Spend);
            Assert.AreEqual(0, r.MagicDelivery);
            foreach (var raw in ItemIds.Materials)
            {
                Assert.AreEqual(0, r.QtyGuild[(int)raw]);
                Assert.AreEqual(0, r.Backlog[(int)raw]);
            }
        }

        [Test]
        public void MagicIsNotKeptInTheGuildRawStock()
        {
            var r = GuildPurchaseModel.Purchase(P, Recipes, Leftover(), Prices(), 10000, BigNeed(), Arr.Doubles(0.5));

            Assert.AreEqual(0, r.GuildRawIntake[(int)ItemId.ManaStone], "매입 직후 전량 납품");
            Assert.AreEqual(9, r.GuildRawIntake[(int)ItemId.Foodstuff], "가공 대상 원재료는 길드 재고로");
        }

        [Test]
        public void PoorGuild_BuysFewerRecipeUnits_NotAtAnotherPrice_ButStillBuysAllMana()
        {
            // 예산 1,000, 레시피 원재료만 배분: w = max(0.1, 0.5) = 0.5, 전량 비용 2,950 → λ = 1000 / (0.5 · 2,950) ≈ 0.678, f ≈ 0.339
            // → 고기 ⌊3.05⌋ = 3, 약초 ⌊4.41⌋ = 4, 철광석 ⌊1.02⌋ = 1, 가죽 ⌊1.02⌋ = 1. 마석 2개는 예산과 무관하게 전량(400).
            var r = GuildPurchaseModel.Purchase(P, Recipes, Leftover(), Prices(), 1000, BigNeed(), Arr.Doubles(0.5));

            Assert.AreEqual(3, r.QtyGuild[(int)ItemId.Foodstuff]);
            Assert.AreEqual(4, r.QtyGuild[(int)ItemId.Herb]);
            Assert.AreEqual(1, r.QtyGuild[(int)ItemId.IronOre]);
            Assert.AreEqual(1, r.QtyGuild[(int)ItemId.Leather]);
            Assert.AreEqual(2, r.QtyGuild[(int)ItemId.ManaStone]);
            long recipeSpend = r.Spend - r.MagicDelivery;
            Assert.AreEqual(950, recipeSpend, "300 + 400 + 150 + 100");
            Assert.LessOrEqual(recipeSpend, 1000, "레시피 원재료 지출은 예산을 넘지 않는다");
            Assert.AreEqual(400, r.MagicDelivery);

            // 이월 = 남은 물량 − 매입 (§5.3-2)
            Assert.AreEqual(6, r.Backlog[(int)ItemId.Foodstuff]);
            Assert.AreEqual(9, r.Backlog[(int)ItemId.Herb]);
            Assert.AreEqual(2, r.Backlog[(int)ItemId.IronOre]);
            Assert.AreEqual(2, r.Backlog[(int)ItemId.Leather]);
            Assert.AreEqual(0, r.Backlog[(int)ItemId.ManaStone]);
        }

        [Test]
        public void ZeroGold_BuysNoRecipeRaw_ButStillAllMana_AndGoldIsNeutral()
        {
            var leftover = Leftover();

            var r = GuildPurchaseModel.Purchase(P, Recipes, leftover, Prices(), 0, BigNeed(), Arr.Doubles(0.5));

            foreach (var raw in ItemIds.Materials)
            {
                if (raw == ItemId.ManaStone) continue;
                Assert.AreEqual(0, r.QtyGuild[(int)raw]);
                Assert.AreEqual(leftover[(int)raw], r.Backlog[(int)raw]);
            }
            Assert.AreEqual(2, r.QtyGuild[(int)ItemId.ManaStone]);
            Assert.AreEqual(400, r.Spend);
            Assert.AreEqual(0, r.GuildGoldDelta, "마석은 사는 값 그대로 왕국에서 돌려받는다");
        }

        [Test]
        public void Weights_FollowYesterdaysProductConsumption_WithAFloor_AndMagicIsOne()
        {
            var cr = Arr.Doubles(0.0, (ItemId.Potion, 1.0), (ItemId.IronSword, 0.05), (ItemId.Rations, 0.6));

            var w = GuildPurchaseModel.Weights(P, Recipes, cr);

            Assert.AreEqual(1.0, w[(int)ItemId.Herb], "포션 소화율 1.0");
            Assert.AreEqual(0.1, w[(int)ItemId.IronOre], "철검 소화율 0.05 < 하한 0.1");
            Assert.AreEqual(0.6, w[(int)ItemId.Foodstuff]);
            Assert.AreEqual(0.1, w[(int)ItemId.Leather], "소화율 0 → 하한");
            Assert.AreEqual(1.0, w[(int)ItemId.ManaStone]);
        }

        [Test]
        public void HigherConsumptionProduct_GetsItsRawBoughtMore()
        {
            // 고기·약초 남은 물량 100개씩(가격 100 → 각 10,000), 예산 5,000. 약초 w = 1.0(포션 CR 1), 고기 w = 0.1(하한).
            // λ·10000·(1 + 0.1) = 5000 → λ ≈ 0.4545 → 약초 ⌊45.45⌋ = 45, 고기 ⌊4.545⌋ = 4
            var leftover = Arr.Ints((ItemId.Herb, 100), (ItemId.Foodstuff, 100));
            var cr = Arr.Doubles(0.0, (ItemId.Potion, 1.0), (ItemId.Rations, 0.0));

            var r = GuildPurchaseModel.Purchase(P, Recipes, leftover, Prices(), 5000, BigNeed(), cr);

            Assert.AreEqual(45, r.QtyGuild[(int)ItemId.Herb]);
            Assert.AreEqual(4, r.QtyGuild[(int)ItemId.Foodstuff]);
            Assert.AreEqual(4900, r.Spend);
        }

        [Test]
        public void ManaStone_IsBoughtAtTheManaPrice_AndIsBudgetNeutral()
        {
            var leftover = Arr.Ints((ItemId.ManaStone, 3));
            var price = Arr.Ints((ItemId.ManaStone, 130), (ItemId.IronOre, 1), (ItemId.Leather, 1), (ItemId.Herb, 1), (ItemId.Foodstuff, 1));

            var r = GuildPurchaseModel.Purchase(P, Recipes, leftover, price, 10000, new int[ItemIds.Count], Arr.Doubles(0.5));

            Assert.AreEqual(3, r.QtyGuild[(int)ItemId.ManaStone], "필요량과 무관하게 전량");
            Assert.AreEqual(390, r.MagicDelivery, "3 × 마석 시세 130");
            Assert.AreEqual(390, r.Spend);
            Assert.AreEqual(0, r.GuildGoldDelta);
        }
    }
}
