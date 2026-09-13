using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class MarketModelTests
    {
        static ItemTally Inflow(int ironOre = 0, int leather = 0, int herb = 0)
        {
            var builder = new ItemTally.Builder();
            builder.Add(ItemId.IronOre, ironOre);
            builder.Add(ItemId.Leather, leather);
            builder.Add(ItemId.Herb, herb);
            return builder.Build();
        }

        static CombatOutcome Outcome(bool succeeded, int casualties, ItemTally inflow)
            => new CombatOutcome(succeeded, casualties, inflow, raidTriggered: !succeeded, partyPower: 0, dungeonRisk: 1, successChancePercent: 50);

        #region Initial

        [Test]
        public void Initial_PricesMatchBasePrice()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);

            var quote = market.Initial(1);

            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.AreEqual(p.BasePriceOf(id), quote[id].Price, $"{id} 기준가가 다르다.");
            }
        }

        [Test]
        public void Initial_DeltaIsZero()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);

            var quote = market.Initial(1);

            foreach (var id in ItemIds.Materials) Assert.AreEqual(0, quote[id].Delta);
            foreach (var id in ItemIds.Products) Assert.AreEqual(0, quote[id].Delta);
        }

        [Test]
        public void Initial_MaterialMarketStock_EqualsBaseStock()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);

            var quote = market.Initial(1);

            foreach (var material in ItemIds.Materials)
                Assert.AreEqual(p.BaseStockOf(material), quote[material].MarketStock, $"{material} 초기 물량이 다르다.");
        }

        [Test]
        public void Initial_ProductMarketStock_IsZero()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);

            var quote = market.Initial(1);

            foreach (var product in ItemIds.Products)
                Assert.AreEqual(0, quote[product].MarketStock);
        }

        #endregion

        #region Next — 가격 반응

        [Test]
        public void Next_LessMaterialStock_RaisesPrice()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);
            var previous = market.Initial(1);

            var scarce = Outcome(true, 0, Inflow(ironOre: p.BaseStockOf(ItemId.IronOre) / 4));
            var plentiful = Outcome(true, 0, Inflow(ironOre: p.BaseStockOf(ItemId.IronOre) * 2));

            var quoteScarce = market.Next(2, previous, scarce, ItemTally.Empty);
            var quotePlentiful = market.Next(2, previous, plentiful, ItemTally.Empty);

            Assert.Greater(quoteScarce[ItemId.IronOre].Price, quotePlentiful[ItemId.IronOre].Price);
        }

        [Test]
        public void Next_MoreCasualties_RaisesProductPrice()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);
            var previous = market.Initial(1);

            // 판매량을 기준선(MarketProductDemandReference)과 똑같이 맞춰 수요 압력을 0으로 고정한다.
            // 그래야 casualties 차이만으로 가격이 갈리는지 순수하게 볼 수 있다.
            var soldAtReference = SoldAtReference(p.MarketProductDemandReference);
            var fewCasualties = Outcome(true, 0, ItemTally.Empty);
            var manyCasualties = Outcome(true, 5, ItemTally.Empty);

            var quoteFew = market.Next(2, previous, fewCasualties, soldAtReference);
            var quoteMany = market.Next(2, previous, manyCasualties, soldAtReference);

            Assert.Greater(quoteMany[ItemId.IronSword].Price, quoteFew[ItemId.IronSword].Price);
        }

        [Test]
        public void Next_Price_NeverLeavesSwingBand()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);
            var previous = market.Initial(1);

            var extreme = Outcome(false, 1000000, Inflow(ironOre: 1000000, leather: 1000000, herb: 1000000));
            var soldExtreme = ExtremeSales();

            var quote = market.Next(2, previous, extreme, soldExtreme);

            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                int b = p.BasePriceOf(id);
                int lo = System.Math.Max(1, b * (100 - p.PriceSwingPercent) / 100);
                int hi = System.Math.Max(lo, b * (100 + p.PriceSwingPercent) / 100);
                Assert.GreaterOrEqual(quote[id].Price, lo, $"{id} 가격이 하한을 벗어났다.");
                Assert.LessOrEqual(quote[id].Price, hi, $"{id} 가격이 상한을 벗어났다.");
            }
        }

        [Test]
        public void Next_Price_AlwaysAtLeastOne()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);
            var previous = market.Initial(1);

            var outcome = Outcome(true, 0, Inflow(ironOre: 1000000, leather: 1000000, herb: 1000000));
            var quote = market.Next(2, previous, outcome, ItemTally.Empty);

            for (int i = 0; i < ItemIds.Count; i++)
                Assert.GreaterOrEqual(quote[(ItemId)i].Price, 1);
        }

        [Test]
        public void Next_Delta_MatchesPriceMinusPrevious()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);
            var previous = market.Initial(1);

            var outcome = Outcome(true, 2, Inflow(ironOre: 10, leather: 5, herb: 3));
            var quote = market.Next(2, previous, outcome, ItemTally.Empty);

            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.AreEqual(quote[id].Price - previous[id].Price, quote[id].Delta, $"{id} delta 불일치.");
            }
        }

        [Test]
        public void Next_1000DaysInARow_StaysWithinBand()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);
            var quote = market.Initial(1);
            var outcome = Outcome(false, 3, Inflow(ironOre: 100, leather: 50, herb: 20));
            var sold = QuoteBuilderSales();

            for (int day = 2; day <= 1000; day++)
            {
                quote = market.Next(day, quote, outcome, sold);

                for (int i = 0; i < ItemIds.Count; i++)
                {
                    var id = (ItemId)i;
                    int b = p.BasePriceOf(id);
                    int lo = System.Math.Max(1, b * (100 - p.PriceSwingPercent) / 100);
                    int hi = System.Math.Max(lo, b * (100 + p.PriceSwingPercent) / 100);
                    Assert.GreaterOrEqual(quote[id].Price, lo, $"{day}일째 {id} 가격이 하한을 벗어났다(발산 의심).");
                    Assert.LessOrEqual(quote[id].Price, hi, $"{day}일째 {id} 가격이 상한을 벗어났다(발산 의심).");
                }
            }
        }

        [Test]
        public void Next_SameInputs_ProducesSameOutput()
        {
            var p = DomainTestFactory.Params();
            var market = new MarketModel(p);
            var previous = market.Initial(1);
            var outcome = Outcome(true, 1, Inflow(ironOre: 20, leather: 10, herb: 5));
            var sold = QuoteBuilderSales();

            var quoteA = market.Next(2, previous, outcome, sold);
            var quoteB = market.Next(2, previous, outcome, sold);

            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                Assert.AreEqual(quoteA[id].Price, quoteB[id].Price);
                Assert.AreEqual(quoteA[id].Delta, quoteB[id].Delta);
                Assert.AreEqual(quoteA[id].MarketStock, quoteB[id].MarketStock);
            }
        }

        #endregion

        static ItemTally ExtremeSales()
        {
            var builder = new ItemTally.Builder();
            builder.Add(ItemId.IronSword, 1000000);
            builder.Add(ItemId.LeatherArmor, 1000000);
            builder.Add(ItemId.Potion, 1000000);
            return builder.Build();
        }

        static ItemTally SoldAtReference(int reference)
        {
            var builder = new ItemTally.Builder();
            foreach (var product in ItemIds.Products)
                builder.Add(product, reference);
            return builder.Build();
        }

        static ItemTally QuoteBuilderSales()
        {
            var builder = new ItemTally.Builder();
            builder.Add(ItemId.IronSword, 4);
            builder.Add(ItemId.LeatherArmor, 6);
            builder.Add(ItemId.Potion, 5);
            return builder.Build();
        }
    }
}
