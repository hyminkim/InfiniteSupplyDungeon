using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.6 모험가 구매와 판매 정산 (경제 개편: 플레이어 우선 소화, 식량은 N × 비축일수 − 보유).
    [TestFixture]
    public class MarketClearingTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;

        static int[] Prices(int sword = 450, int armor = 450, int potion = 75, int rations = 50) => Arr.Ints(
            (ItemId.IronSword, sword), (ItemId.LeatherArmor, armor), (ItemId.Potion, potion), (ItemId.Rations, rations));

        static int[] AllProducts(int each) => Arr.Ints(
            (ItemId.IronSword, each), (ItemId.LeatherArmor, each), (ItemId.Potion, each), (ItemId.Rations, each));

        [Test]
        public void Demands_FollowSpecSection56()
        {
            var d = MarketClearing.Demands(20, 15, 20, 12, 0, 2);

            Assert.AreEqual(40, d[(int)ItemId.Rations], "식량 = N × 비축일수 − 보유 식량");
            Assert.AreEqual(5, d[(int)ItemId.IronSword], "N − 보유 무기");
            Assert.AreEqual(0, d[(int)ItemId.LeatherArmor], "max(0, 20 − 20)");
            Assert.AreEqual(8, d[(int)ItemId.Potion], "N − 보유 포션");
        }

        [Test]
        public void Demands_Rations_AreTwoDaysOfStock_MinusWhatIsHeld()
        {
            Assert.AreEqual(40, MarketClearing.Demands(20, 0, 0, 0, 0, 2)[(int)ItemId.Rations], "20 × 2");
            Assert.AreEqual(25, MarketClearing.Demands(20, 0, 0, 0, 15, 2)[(int)ItemId.Rations], "20 × 2 − 15");
            Assert.AreEqual(0, MarketClearing.Demands(20, 0, 0, 0, 55, 2)[(int)ItemId.Rations], "보유가 많으면 0(음수 없음)");
            Assert.AreEqual(60, MarketClearing.Demands(20, 0, 0, 0, 0, 3)[(int)ItemId.Rations], "비축 일수 파라미터");
        }

        [Test]
        public void Demands_UseFlooredPopulation_AndNeverGoNegative()
        {
            var d = MarketClearing.Demands(20.9, 25, 0, 0, 0, 2);

            Assert.AreEqual(40, d[(int)ItemId.Rations]);
            Assert.AreEqual(0, d[(int)ItemId.IronSword], "보유가 인구보다 많아도 음수가 되지 않는다");
        }

        [Test]
        public void Day1_GuildOnlyStock_AndABudgetThatCannotCoverEverything_SplitsByBuyWeight()
        {
            // 수요 20씩(식량은 보유 20 × 2일 − 20), 길드 재고 20씩, 가격 = BasePrice. 총비용 20,500 > MarketCash 10,000.
            // 59,500λ = 10,000 → λ ≈ 0.16807 → f = 식량 .6723 / 철검·갑옷 .5042 / 포션 .1681
            // D_eff = ⌊13.45⌋ = 13, ⌊10.08⌋ = 10, 10, ⌊3.36⌋ = 3
            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 20, 10000, Prices(), AllProducts(0), AllProducts(20), Arr.Doubles(0.5));

            Assert.AreEqual(13, r.EffectiveDemand[(int)ItemId.Rations]);
            Assert.AreEqual(10, r.EffectiveDemand[(int)ItemId.IronSword]);
            Assert.AreEqual(10, r.EffectiveDemand[(int)ItemId.LeatherArmor]);
            Assert.AreEqual(3, r.EffectiveDemand[(int)ItemId.Potion]);

            Assert.AreEqual(13, r.Sold(ItemId.Rations));
            Assert.AreEqual(0, r.SoldPlayer[(int)ItemId.Rations]);
            Assert.AreEqual(9875, r.GuildRevenue, "13·50 + 10·450 + 10·450 + 3·75");
            Assert.AreEqual(0, r.PlayerRevenue);
            Assert.LessOrEqual(r.TotalRevenue, 10000);

            Assert.AreEqual(0.65, r.Absorption[(int)ItemId.Rations], 1e-12, "13 / 20");
            Assert.AreEqual(0.65, r.ProductCR[(int)ItemId.Rations], 1e-12);
            Assert.AreEqual(0.15, r.ProductCR[(int)ItemId.Potion], 1e-12, "3 / 20");
            Assert.AreEqual(7, r.Unmet(ItemId.Rations), "굶주린 채 출정하는 모험가");
            Assert.AreEqual(17, r.Unmet(ItemId.Potion));
        }

        [Test]
        public void AmpleBudget_PlayerSellsFirst_GuildOnlyTheRemainder()
        {
            // 철검: 수요 20, 플레이어 10 + 길드 20 = 30. Want = 20 → 플레이어가 10 전부, 길드는 남은 10.
            var player = Arr.Ints((ItemId.IronSword, 10));
            var guild = Arr.Ints((ItemId.IronSword, 20));

            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 0, 1_000_000, Prices(), player, guild, Arr.Doubles(0.5));

            Assert.AreEqual(20, r.EffectiveDemand[(int)ItemId.IronSword]);
            Assert.AreEqual(20.0 / 30.0, r.Absorption[(int)ItemId.IronSword], 1e-12);
            Assert.AreEqual(10, r.SoldPlayer[(int)ItemId.IronSword], "플레이어 재고가 먼저 팔린다");
            Assert.AreEqual(10, r.SoldGuild[(int)ItemId.IronSword], "길드는 나머지 수요만");
            Assert.AreEqual(10 * 450, r.PlayerRevenue);
            Assert.AreEqual(10 * 450, r.GuildRevenue);
            Assert.AreEqual(20.0 / 30.0, r.ProductCR[(int)ItemId.IronSword], 1e-12);
            Assert.AreEqual(0, r.Unmet(ItemId.IronSword));
        }

        [Test]
        public void PlayerStockLargerThanDemand_GuildSellsNothing()
        {
            var player = Arr.Ints((ItemId.IronSword, 30));
            var guild = Arr.Ints((ItemId.IronSword, 20));

            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 0, 1_000_000, Prices(), player, guild, Arr.Doubles(0.5));

            Assert.AreEqual(20, r.SoldPlayer[(int)ItemId.IronSword]);
            Assert.AreEqual(0, r.SoldGuild[(int)ItemId.IronSword]);
        }

        [Test]
        public void Rations_DemandIsTwoDaysOfStockMinusHeld_AndPlayerSellsFirst()
        {
            // N = 20, 보유 식량 15 → 수요 25. 플레이어 10 + 길드 30 → 플레이어 10, 길드 15.
            var player = Arr.Ints((ItemId.Rations, 10));
            var guild = Arr.Ints((ItemId.Rations, 30));

            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 15, 1_000_000, Prices(), player, guild, Arr.Doubles(0.5));

            Assert.AreEqual(25, r.Demand[(int)ItemId.Rations]);
            Assert.AreEqual(10, r.SoldPlayer[(int)ItemId.Rations]);
            Assert.AreEqual(15, r.SoldGuild[(int)ItemId.Rations]);
        }

        [Test]
        public void ScarceSupply_SellsEverything_AndCRIsOne()
        {
            // 식량: 수요 20, 공급 5 + 5 → Want = 10, 예산 충분 → 전량 완판
            var player = Arr.Ints((ItemId.Rations, 5));
            var guild = Arr.Ints((ItemId.Rations, 5));

            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 20, 1_000_000, Prices(), player, guild, Arr.Doubles(0.5));

            Assert.AreEqual(1.0, r.Absorption[(int)ItemId.Rations], 1e-12);
            Assert.AreEqual(5, r.SoldPlayer[(int)ItemId.Rations]);
            Assert.AreEqual(5, r.SoldGuild[(int)ItemId.Rations]);
            Assert.AreEqual(1.0, r.ProductCR[(int)ItemId.Rations], 1e-12);
            Assert.AreEqual(10, r.Unmet(ItemId.Rations), "출정 결손(수요 20 − 판매 10)");
        }

        [Test]
        public void NoCash_NothingIsSold_AndCRDropsToZero()
        {
            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 0, 0, Prices(), AllProducts(5), AllProducts(5), Arr.Doubles(0.5));

            Assert.AreEqual(0, r.TotalRevenue);
            Assert.AreEqual(0, r.Sold(ItemId.Rations));
            Assert.AreEqual(0.0, r.ProductCR[(int)ItemId.Rations], "공급이 있었는데 하나도 안 팔렸다 = 악성 재고");
        }

        [Test]
        public void EmptyMarket_KeepsYesterdaysCR()
        {
            var prev = Arr.Doubles(0.5, (ItemId.Potion, 0.8));

            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 0, 10000, Prices(), AllProducts(0), AllProducts(0), prev);

            Assert.AreEqual(0.8, r.ProductCR[(int)ItemId.Potion], "공급 0이면 측정 불가 → 전날 값(판단)");
        }

        [Test]
        public void SaturatedDemand_NothingToBuy_WhenEveryoneIsEquipped()
        {
            var r = MarketClearing.Clear(P, 20, 20, 20, 20, 0, 10000, Prices(), AllProducts(5), AllProducts(5), Arr.Doubles(0.5));

            Assert.AreEqual(0, r.Sold(ItemId.IronSword));
            Assert.AreEqual(0, r.Sold(ItemId.LeatherArmor));
            Assert.AreEqual(0, r.Sold(ItemId.Potion));
            Assert.AreEqual(10, r.Sold(ItemId.Rations), "식량은 매일 소모라 수요가 항상 있다");
        }

        [Test]
        public void WeightEffect_ShiftsTheBudgetTowardsTheBoostedItem()
        {
            var baseline = MarketClearing.Clear(P, 20, 0, 0, 0, 20, 10000, Prices(), AllProducts(0), AllProducts(20), Arr.Doubles(0.5));
            var boosted = MarketClearing.Clear(P, 20, 0, 0, 0, 20, 10000, Prices(), AllProducts(0), AllProducts(20), Arr.Doubles(0.5),
                Arr.Doubles(1.0, (ItemId.Potion, 4.0)));

            Assert.Greater(boosted.Sold(ItemId.Potion), baseline.Sold(ItemId.Potion));
        }

        [Test]
        public void TotalRevenue_NeverExceedsMarketCash_Fuzz()
        {
            var rng = new Random(2024);
            for (int trial = 0; trial < 300; trial++)
            {
                double n = rng.Next(1, 120) + rng.Next(0, 2) * 0.5;
                int weapon = rng.Next(0, 60), armor = rng.Next(0, 60), potion = rng.Next(0, 60);
                long cash = rng.Next(0, 40000);
                var prices = Prices(rng.Next(1, 800), rng.Next(1, 800), rng.Next(1, 200), rng.Next(1, 120));
                var sp = Arr.Ints((ItemId.IronSword, rng.Next(0, 40)), (ItemId.LeatherArmor, rng.Next(0, 40)),
                    (ItemId.Potion, rng.Next(0, 40)), (ItemId.Rations, rng.Next(0, 40)));
                var sg = Arr.Ints((ItemId.IronSword, rng.Next(0, 40)), (ItemId.LeatherArmor, rng.Next(0, 40)),
                    (ItemId.Potion, rng.Next(0, 40)), (ItemId.Rations, rng.Next(0, 40)));

                var r = MarketClearing.Clear(P, n, weapon, armor, potion, 0, cash, prices, sp, sg, Arr.Doubles(0.5));

                Assert.LessOrEqual(r.TotalRevenue, cash, $"trial {trial}");
                foreach (var product in ItemIds.Products)
                {
                    int j = (int)product;
                    Assert.LessOrEqual(r.SoldPlayer[j], sp[j]);
                    Assert.LessOrEqual(r.SoldGuild[j], sg[j]);
                    Assert.LessOrEqual(r.Sold(product), r.EffectiveDemand[j]);
                    Assert.GreaterOrEqual(r.ProductCR[j], 0.0);
                    Assert.LessOrEqual(r.ProductCR[j], 1.0);
                }
            }
        }
    }
}
