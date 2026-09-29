using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class CompetitorShopTests
    {
        static readonly SimulationParameters P = SimulationParameters.Default;
        static readonly RecipeBook Recipes = RecipeBook.Default;

        // 기준가(10, 12, 8, 5) 대비 가격을 품목별로 지정한 시세표.
        static DailyQuote Quote(int ore, int leather, int herb, int food)
            => QuoteBuilder.Default()
                .Price(ItemId.IronOre, ore).Price(ItemId.Leather, leather)
                .Price(ItemId.Herb, herb).Price(ItemId.Foodstuff, food).Build();

        #region 아침 매입 순서 (§3.8)

        [Test]
        public void MorningBuy_VisitsBestValueFirst_AndStopsWhenCashRunsOut()
        {
            // Base/Price: 철광석 10/5 = 2.0(최고), 가죽 12/12 = 1.0, 약초 8/16 = 0.5, 식재료 5/5 = 1.0
            var shop = DomainTestFactory.Competitor(cash: 300);
            var quota = DomainTestFactory.Tally((ItemId.IronOre, 100), (ItemId.Leather, 100), (ItemId.Herb, 100), (ItemId.Foodstuff, 100));

            var (bought, spent) = shop.MorningBuy(quota, Quote(5, 12, 16, 5), P);

            Assert.AreEqual(60, bought[ItemId.IronOre], "가장 싼 철광석에 현금을 다 쓴다");
            Assert.AreEqual(0, bought[ItemId.Leather]);
            Assert.AreEqual(0, bought[ItemId.Foodstuff]);
            Assert.AreEqual(300, spent);
            Assert.AreEqual(0, shop.Cash);
            Assert.AreEqual(60, shop.WorkshopOf(ItemId.IronOre));
        }

        [Test]
        public void MorningBuy_RespectsTheQuotaPerMaterial()
        {
            var shop = DomainTestFactory.Competitor(cash: 100000);
            var quota = DomainTestFactory.Tally((ItemId.IronOre, 7), (ItemId.Herb, 3));

            var (bought, spent) = shop.MorningBuy(quota, Quote(10, 12, 8, 5), P);

            Assert.AreEqual(7, bought[ItemId.IronOre]);
            Assert.AreEqual(3, bought[ItemId.Herb]);
            Assert.AreEqual(0, bought[ItemId.Leather]);
            Assert.AreEqual(7 * 10 + 3 * 8, spent);
            Assert.AreEqual(100000 - spent, shop.Cash);
        }

        [Test]
        public void MorningBuy_TieOnValue_LowerOwnStockGoesFirst()
        {
            // 가죽 12/12, 식재료 5/5 — 둘 다 1.0. 가죽 재고가 많으니 식재료가 먼저.
            var shop = DomainTestFactory.Competitor(cash: 60);
            shop.AddMaterial(ItemId.Leather, 50);
            var quota = DomainTestFactory.Tally((ItemId.Leather, 10), (ItemId.Foodstuff, 10));

            var (bought, _) = shop.MorningBuy(quota, Quote(10, 12, 8, 5), P);

            Assert.AreEqual(10, bought[ItemId.Foodstuff], "50골드");
            Assert.AreEqual(0, bought[ItemId.Leather], "남은 10골드로는 가죽(12) 한 개도 못 산다");
        }

        [Test]
        public void MorningBuy_FullTie_LowerItemIdFirst()
        {
            // 재고도 같으면 ItemId가 낮은 가죽(1)이 식재료(6)보다 먼저.
            var shop = DomainTestFactory.Competitor(cash: 130);
            var quota = DomainTestFactory.Tally((ItemId.Leather, 10), (ItemId.Foodstuff, 10));

            var (bought, spent) = shop.MorningBuy(quota, Quote(10, 12, 8, 5), P);

            Assert.AreEqual(10, bought[ItemId.Leather], "120골드");
            Assert.AreEqual(2, bought[ItemId.Foodstuff], "남은 10골드");
            Assert.AreEqual(130, spent);
        }

        [Test]
        public void MorningBuy_NoQuota_BuysNothing()
        {
            var shop = DomainTestFactory.Competitor(cash: 1000);

            var (bought, spent) = shop.MorningBuy(ItemTally.Empty, Quote(10, 12, 8, 5), P);

            Assert.IsTrue(bought.IsEmpty);
            Assert.AreEqual(0, spent);
            Assert.AreEqual(1000, shop.Cash);
        }

        #endregion

        #region 정산 제작

        [Test]
        public void CraftAll_CraftsRecipeMultiples_AndKeepsTheRemainder()
        {
            var shop = DomainTestFactory.Competitor();
            shop.MorningBuy(DomainTestFactory.Tally((ItemId.IronOre, 5), (ItemId.Leather, 7), (ItemId.Herb, 4)), Quote(10, 12, 8, 5), P);

            var crafted = shop.CraftAll(Recipes);

            Assert.AreEqual(2, crafted[ItemId.IronSword], "5 → 2개 + 1 남음");
            Assert.AreEqual(2, crafted[ItemId.LeatherArmor], "7 → 2개 + 1 남음");
            Assert.AreEqual(4, crafted[ItemId.Potion]);
            Assert.AreEqual(1, shop.MaterialOf(ItemId.IronOre));
            Assert.AreEqual(1, shop.MaterialOf(ItemId.Leather));
            Assert.AreEqual(0, shop.WorkshopOf(ItemId.IronOre));
            Assert.AreEqual(2, shop.ShelfOf(ItemId.IronSword));
        }

        [Test]
        public void CraftAll_RemainderJoinsTomorrowsPurchase()
        {
            var shop = DomainTestFactory.Competitor();
            var quote = Quote(10, 12, 8, 5);
            shop.MorningBuy(DomainTestFactory.Tally((ItemId.IronOre, 5)), quote, P);
            shop.CraftAll(Recipes); // 검 2, 남는 재료 1
            shop.MorningBuy(DomainTestFactory.Tally((ItemId.IronOre, 3)), quote, P);

            var crafted = shop.CraftAll(Recipes);

            Assert.AreEqual(2, crafted[ItemId.IronSword], "남은 1 + 산 3 = 4 → 2개");
            Assert.AreEqual(4, shop.ShelfOf(ItemId.IronSword), "진열대는 누적된다");
            Assert.AreEqual(0, shop.MaterialOf(ItemId.IronOre));
        }

        [Test]
        public void CraftAll_NothingInStock_CraftsNothing()
        {
            Assert.IsTrue(DomainTestFactory.Competitor().CraftAll(Recipes).IsEmpty);
        }

        #endregion

        #region 진열대 판매

        [Test]
        public void SellFromShelf_PaysCash_AndCannotOversell()
        {
            var shop = DomainTestFactory.Competitor(cash: 100);
            shop.AddToShelf(ItemId.Potion, 5);

            long revenue = shop.SellFromShelf(ItemId.Potion, 4, 15);

            Assert.AreEqual(60, revenue);
            Assert.AreEqual(160, shop.Cash);
            Assert.AreEqual(1, shop.ShelfOf(ItemId.Potion));
            Assert.Throws<InvalidOperationException>(() => shop.SellFromShelf(ItemId.Potion, 2, 15));
        }

        [Test]
        public void Constructor_FromParameters_UsesInitialCash()
        {
            Assert.AreEqual(P.CompetitorInitialCash, new CompetitorShop(P).Cash);
        }

        #endregion
    }
}
