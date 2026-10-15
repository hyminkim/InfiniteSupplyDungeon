using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §5.6 모험가 구매와 판매 정산 (비례 시장 소화 모델).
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
            var d = MarketClearing.Demands(20, 15, 20, 12);

            Assert.AreEqual(20, d[(int)ItemId.Rations], "식량 = N");
            Assert.AreEqual(5, d[(int)ItemId.IronSword], "N − 보유 무기");
            Assert.AreEqual(0, d[(int)ItemId.LeatherArmor], "max(0, 20 − 20)");
            Assert.AreEqual(8, d[(int)ItemId.Potion], "N − 보유 포션");
        }

        [Test]
        public void Demands_UseFlooredPopulation_AndNeverGoNegative()
        {
            var d = MarketClearing.Demands(20.9, 25, 0, 0);

            Assert.AreEqual(20, d[(int)ItemId.Rations]);
            Assert.AreEqual(0, d[(int)ItemId.IronSword], "보유가 인구보다 많아도 음수가 되지 않는다");
        }

        [Test]
        public void Day1_GuildOnlyStock_AndABudgetThatCannotCoverEverything_SplitsByBuyWeight()
        {
            // 수요 20씩, 길드 재고 20씩, 가격 = BasePrice. 총비용 20,500 > MarketCash 10,000.
            // 59,500λ = 10,000 → λ ≈ 0.16807 → f = 식량 .6723 / 철검·갑옷 .5042 / 포션 .1681
            // D_eff = ⌊13.45⌋ = 13, ⌊10.08⌋ = 10, 10, ⌊3.36⌋ = 3
            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 10000, Prices(), AllProducts(0), AllProducts(20), Arr.Doubles(0.5));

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
        public void AmpleBudget_SupplyExceedsDemand_ProRataSplitsSalesAndKeepsTheRemainderAsStock()
        {
            // 철검: 수요 20, 플레이어 10 + 길드 20 = 30. Want = 20, 소화율 = 20/30.
            // 플레이어 ⌊10·20/30⌋ = 6, 길드 ⌊20·20/30⌋ = 13 (내림 손실로 19 판매)
            var player = Arr.Ints((ItemId.IronSword, 10));
            var guild = Arr.Ints((ItemId.IronSword, 20));

            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 1_000_000, Prices(), player, guild, Arr.Doubles(0.5));

            Assert.AreEqual(20, r.EffectiveDemand[(int)ItemId.IronSword]);
            Assert.AreEqual(20.0 / 30.0, r.Absorption[(int)ItemId.IronSword], 1e-12);
            Assert.AreEqual(6, r.SoldPlayer[(int)ItemId.IronSword]);
            Assert.AreEqual(13, r.SoldGuild[(int)ItemId.IronSword]);
            Assert.AreEqual(6 * 450, r.PlayerRevenue, "대금은 판매 수량에 비례");
            Assert.AreEqual(13 * 450, r.GuildRevenue);
            Assert.AreEqual(19.0 / 30.0, r.ProductCR[(int)ItemId.IronSword], 1e-12);
            Assert.AreEqual(1, r.Unmet(ItemId.IronSword));
        }

        [Test]
        public void ScarceSupply_SellsEverything_AndCRIsOne()
        {
            // 식량: 수요 20, 공급 5 + 5 → Want = 10, 예산 충분 → 전량 완판
            var player = Arr.Ints((ItemId.Rations, 5));
            var guild = Arr.Ints((ItemId.Rations, 5));

            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 1_000_000, Prices(), player, guild, Arr.Doubles(0.5));

            Assert.AreEqual(1.0, r.Absorption[(int)ItemId.Rations], 1e-12);
            Assert.AreEqual(5, r.SoldPlayer[(int)ItemId.Rations]);
            Assert.AreEqual(5, r.SoldGuild[(int)ItemId.Rations]);
            Assert.AreEqual(1.0, r.ProductCR[(int)ItemId.Rations], 1e-12);
            Assert.AreEqual(10, r.Unmet(ItemId.Rations), "출정 결손");
        }

        [Test]
        public void NoCash_NothingIsSold_AndCRDropsToZero()
        {
            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 0, Prices(), AllProducts(5), AllProducts(5), Arr.Doubles(0.5));

            Assert.AreEqual(0, r.TotalRevenue);
            Assert.AreEqual(0, r.Sold(ItemId.Rations));
            Assert.AreEqual(0.0, r.ProductCR[(int)ItemId.Rations], "공급이 있었는데 하나도 안 팔렸다 = 악성 재고");
        }

        [Test]
        public void EmptyMarket_KeepsYesterdaysCR()
        {
            var prev = Arr.Doubles(0.5, (ItemId.Potion, 0.8));

            var r = MarketClearing.Clear(P, 20, 0, 0, 0, 10000, Prices(), AllProducts(0), AllProducts(0), prev);

            Assert.AreEqual(0.8, r.ProductCR[(int)ItemId.Potion], "공급 0이면 측정 불가 → 전날 값(판단)");
        }

        [Test]
        public void SaturatedDemand_NothingToBuy_WhenEveryoneIsEquipped()
        {
            var r = MarketClearing.Clear(P, 20, 20, 20, 20, 10000, Prices(), AllProducts(5), AllProducts(5), Arr.Doubles(0.5));

            Assert.AreEqual(0, r.Sold(ItemId.IronSword));
            Assert.AreEqual(0, r.Sold(ItemId.LeatherArmor));
            Assert.AreEqual(0, r.Sold(ItemId.Potion));
            Assert.AreEqual(10, r.Sold(ItemId.Rations), "식량은 매일 100% 소모라 수요가 항상 있다");
        }

        [Test]
        public void WeightEffect_ShiftsTheBudgetTowardsTheBoostedItem()
        {
            var baseline = MarketClearing.Clear(P, 20, 0, 0, 0, 10000, Prices(), AllProducts(0), AllProducts(20), Arr.Doubles(0.5));
            var boosted = MarketClearing.Clear(P, 20, 0, 0, 0, 10000, Prices(), AllProducts(0), AllProducts(20), Arr.Doubles(0.5),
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

                var r = MarketClearing.Clear(P, n, weapon, armor, potion, cash, prices, sp, sg, Arr.Doubles(0.5));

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
