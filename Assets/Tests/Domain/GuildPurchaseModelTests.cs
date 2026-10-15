using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.3 길드 쿼터 매입·마석 납품·이월. 1일 차 쿼터: 마석 1 / 고기 7 / 약초 6 / 철광석 2 / 가죽 3 (MiningModelTests 참고).
    [TestFixture]
    public class GuildPurchaseModelTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;
        static readonly RecipeBook Recipes = RecipeBook.Default;

        static int[] Day1Quota() => MiningModel.Compute(5000, P, null, null).Quota;

        [Test]
        public void RichGuild_BuysTheWholeQuota_AndDeliversMagicToTheKingdom()
        {
            var r = GuildPurchaseModel.Purchase(P, Recipes, Day1Quota(), RawPriceModel.Day1Prices(P), 10000, Arr.Doubles(0.5));

            Assert.AreEqual(7, r.QtyGuild[(int)ItemId.Foodstuff]);
            Assert.AreEqual(1, r.QtyGuild[(int)ItemId.ManaStone]);
            // 200 + 700 + 600 + 300 + 300 = 2,100
            Assert.AreEqual(2100, r.Spend);
            Assert.AreEqual(200, r.MagicDelivery, "마석 1개 × 200");
            Assert.AreEqual(-1900, r.GuildGoldDelta);
            foreach (var raw in ItemIds.Materials) Assert.AreEqual(0, r.Backlog[(int)raw]);
        }

        [Test]
        public void MagicIsNotKeptInTheGuildRawStock()
        {
            var r = GuildPurchaseModel.Purchase(P, Recipes, Day1Quota(), RawPriceModel.Day1Prices(P), 10000, Arr.Doubles(0.5));

            Assert.AreEqual(0, r.GuildRawIntake[(int)ItemId.ManaStone], "매입 직후 전량 납품");
            Assert.AreEqual(7, r.GuildRawIntake[(int)ItemId.Foodstuff], "가공 대상 원재료는 길드 재고로");
        }

        [Test]
        public void PoorGuild_BuysFewerUnits_NotAtAnotherPrice_AndCarriesTheRestOver()
        {
            // 예산 1,000: 마석 w = 1, 나머지 w = max(0.1, 0.5) = 0.5 → 1150λ = 1000, λ ≈ 0.8696
            // f_other ≈ 0.4348 → 고기 ⌊3.04⌋ = 3, 약초 ⌊2.61⌋ = 2, 철광석 ⌊0.87⌋ = 0, 가죽 ⌊1.30⌋ = 1, 마석 ⌊0.87⌋ = 0
            var r = GuildPurchaseModel.Purchase(P, Recipes, Day1Quota(), RawPriceModel.Day1Prices(P), 1000, Arr.Doubles(0.5));

            Assert.AreEqual(3, r.QtyGuild[(int)ItemId.Foodstuff]);
            Assert.AreEqual(2, r.QtyGuild[(int)ItemId.Herb]);
            Assert.AreEqual(0, r.QtyGuild[(int)ItemId.IronOre]);
            Assert.AreEqual(1, r.QtyGuild[(int)ItemId.Leather]);
            Assert.AreEqual(0, r.QtyGuild[(int)ItemId.ManaStone]);
            Assert.AreEqual(600, r.Spend, "300 + 200 + 0 + 100");
            Assert.LessOrEqual(r.Spend, 1000);
            Assert.AreEqual(0, r.MagicDelivery);

            // 이월 = 쿼터 − 매입 (§5.3-2)
            Assert.AreEqual(4, r.Backlog[(int)ItemId.Foodstuff]);
            Assert.AreEqual(4, r.Backlog[(int)ItemId.Herb]);
            Assert.AreEqual(2, r.Backlog[(int)ItemId.IronOre]);
            Assert.AreEqual(2, r.Backlog[(int)ItemId.Leather]);
            Assert.AreEqual(1, r.Backlog[(int)ItemId.ManaStone]);
        }

        [Test]
        public void ZeroGold_BuysNothing_AndEverythingIsBacklog()
        {
            var quota = Day1Quota();

            var r = GuildPurchaseModel.Purchase(P, Recipes, quota, RawPriceModel.Day1Prices(P), 0, Arr.Doubles(0.5));

            Assert.AreEqual(0, r.Spend);
            foreach (var raw in ItemIds.Materials)
            {
                Assert.AreEqual(0, r.QtyGuild[(int)raw]);
                Assert.AreEqual(quota[(int)raw], r.Backlog[(int)raw]);
            }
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
            // 고기·약초 쿼터 100개씩(가격 100 → 각 10,000), 예산 5,000. 약초 w = 1.0(포션 CR 1), 고기 w = 0.1(하한).
            // λ·10000·(1 + 0.1) = 5000 → λ ≈ 0.4545 → 약초 ⌊45.45⌋ = 45, 고기 ⌊4.545⌋ = 4
            var quota = Arr.Ints((ItemId.Herb, 100), (ItemId.Foodstuff, 100));
            var price = Arr.Ints((ItemId.Herb, 100), (ItemId.Foodstuff, 100), (ItemId.IronOre, 150), (ItemId.Leather, 100), (ItemId.ManaStone, 200));
            var cr = Arr.Doubles(0.0, (ItemId.Potion, 1.0), (ItemId.Rations, 0.0));

            var r = GuildPurchaseModel.Purchase(P, Recipes, quota, price, 5000, cr);

            Assert.AreEqual(45, r.QtyGuild[(int)ItemId.Herb]);
            Assert.AreEqual(4, r.QtyGuild[(int)ItemId.Foodstuff]);
            Assert.AreEqual(4900, r.Spend);
        }

        [Test]
        public void MagicDelivery_UsesThePegEffect_AndFloors()
        {
            var quota = Arr.Ints((ItemId.ManaStone, 3));
            var price = Arr.Ints((ItemId.ManaStone, 130), (ItemId.IronOre, 1), (ItemId.Leather, 1), (ItemId.Herb, 1), (ItemId.Foodstuff, 1));

            var r = GuildPurchaseModel.Purchase(P, Recipes, quota, price, 10000, Arr.Doubles(0.5), ePeg: 1.25);

            Assert.AreEqual(3, r.QtyGuild[(int)ItemId.ManaStone]);
            Assert.AreEqual(750, r.MagicDelivery, "200 × 1.25 × 3");
            Assert.AreEqual(360, r.GuildGoldDelta, "750 − 3 × 130 (화폐 주조 차익)");
        }
    }
}
