using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 경쟁 상점(기획서 §4.2-3, 도메인_모델.md §3.8). 플레이어와 같은 시장에서 같은 시세로 사고팔지만
    /// **용량 제한이 없다**(§4.1-3) — 그래서 상태가 재고 세 벌(재료/작업장/진열대)과 현금뿐이다.
    /// 아침에 길드 할당량 안에서 재료를 사고(돈은 모험가에게 간다), 정산 때 전부 제작해 진열대에 올린다.
    /// 진열대 상품은 팔릴 때까지 남는다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class CompetitorShop
    {
        readonly int[] materials = new int[ItemIds.Count];
        readonly int[] inWorkshop = new int[ItemIds.Count];
        readonly int[] shelf = new int[ItemIds.Count];

        readonly ItemTally.Builder boughtBuilder = new ItemTally.Builder();
        readonly ItemTally.Builder craftedBuilder = new ItemTally.Builder();
        readonly ItemId[] buyOrder = new ItemId[ItemIds.Materials.Length]; // MorningBuy가 매번 다시 정렬하는 재사용 배열

        public long Cash { get; private set; }

        public CompetitorShop(SimulationParameters p)
            : this(p.CompetitorInitialCash)
        {
            // 밸런싱 손잡이(기본 식량 100, 기획서 전부 0): 시작 진열대 재고. 현금은 움직이지 않는다.
            if (p.CompetitorInitialShelf == null) return;
            foreach (var product in ItemIds.Products)
                shelf[(int)product] = p.CompetitorInitialShelf[(int)product];
        }

        /// <summary>테스트·세이브 복원용.</summary>
        public CompetitorShop(long cash)
        {
            if (cash < 0) throw new ArgumentOutOfRangeException(nameof(cash));
            Cash = cash;
        }

        /// <summary>제작하고 남은 재료(창고 개념).</summary>
        public int MaterialOf(ItemId material) => materials[(int)material];
        /// <summary>오늘 아침에 사서 제작을 기다리는 재료.</summary>
        public int WorkshopOf(ItemId material) => inWorkshop[(int)material];
        /// <summary>진열대 완제품 재고.</summary>
        public int ShelfOf(ItemId product) => shelf[(int)product];

        /// <summary>
        /// 아침 매입. 할당량(<paramref name="quota"/>) 안에서 현금이 허락하는 만큼 사서 작업장에 넣는다.
        /// ★ 방문 순서: BaseBuyPrice/Price 내림차순(기준가보다 싼 재료부터) → 동률이면 자기 재고(재료+작업장)가 적은 쪽 →
        /// 동률이면 ItemId가 낮은 쪽. 비교는 분수 교차곱(정수)이라 부동소수 오차가 끼지 않는다.
        /// 낸 돈은 호출자가 모험가에게 준다(<see cref="AdventurerMarket.EarnGold"/>).
        /// </summary>
        public (ItemTally bought, long spent) MorningBuy(ItemTally quota, DailyQuote quote, SimulationParameters p)
        {
            var materialsInOrder = ItemIds.Materials;
            for (int i = 0; i < materialsInOrder.Length; i++) buyOrder[i] = materialsInOrder[i];
            // 원소가 4개뿐이라 삽입 정렬로 충분하다(안정성도 그대로).
            for (int i = 1; i < buyOrder.Length; i++)
            {
                var item = buyOrder[i];
                int j = i - 1;
                while (j >= 0 && BuysBefore(item, buyOrder[j], quote, p))
                {
                    buyOrder[j + 1] = buyOrder[j];
                    j--;
                }
                buyOrder[j + 1] = item;
            }

            boughtBuilder.Clear();
            long spent = 0;
            for (int i = 0; i < buyOrder.Length; i++)
            {
                var material = buyOrder[i];
                int price = quote[material].Price;
                if (price < 1) continue;

                long affordable = Cash / price;
                int qty = (int)Math.Min(quota[material], affordable);
                if (qty <= 0) continue;

                long cost = (long)qty * price;
                Cash -= cost;
                spent += cost;
                inWorkshop[(int)material] += qty;
                boughtBuilder.Add(material, qty);
            }
            return (boughtBuilder.Build(), spent);
        }

        /// <summary>a가 b보다 먼저 사이는지(위 방문 순서).</summary>
        bool BuysBefore(ItemId a, ItemId b, DailyQuote quote, SimulationParameters p)
        {
            // Base_a/Price_a > Base_b/Price_b  ⇔  Base_a·Price_b > Base_b·Price_a (가격은 양수).
            long left = (long)p.BaseBuyPriceOf(a) * quote[b].Price;
            long right = (long)p.BaseBuyPriceOf(b) * quote[a].Price;
            if (left != right) return left > right;

            int stockA = materials[(int)a] + inWorkshop[(int)a];
            int stockB = materials[(int)b] + inWorkshop[(int)b];
            if (stockA != stockB) return stockA < stockB;

            return (int)a < (int)b;
        }

        /// <summary>
        /// 정산 제작: 작업장의 재료와 남은 재료를 합쳐 전부 만든다. ★ products = floor(units / InputCount),
        /// 나머지는 재료로 남는다. 완제품은 진열대에 올라간다. 만든 완제품 수량을 돌려준다.
        /// </summary>
        public ItemTally CraftAll(RecipeBook recipes)
        {
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));

            craftedBuilder.Clear();
            foreach (var material in ItemIds.Materials)
            {
                if (!recipes.HasRecipeFor(material)) continue;

                var recipe = recipes.OfMaterial(material);
                int units = materials[(int)material] + inWorkshop[(int)material];
                int products = units / recipe.InputCount;

                inWorkshop[(int)material] = 0;
                materials[(int)material] = units - products * recipe.InputCount;
                if (products <= 0) continue;

                shelf[(int)recipe.Product] += products;
                craftedBuilder.Add(recipe.Product, products);
            }
            return craftedBuilder.Build();
        }

        /// <summary>
        /// 정산 감모: 진열대 품목마다 ★ floor(재고 · rate)개를 없앤다(폐기·떨이 — 골드는 오가지 않는다).
        /// 밸런싱 손잡이(<see cref="SimulationParameters.CompetitorShelfDecayRate"/>, 기본 0.1, 기획서 0)라 rate가 0이면 아무것도 하지 않는다.
        /// 없어진 총 개수를 돌려준다.
        /// </summary>
        public int DecayShelf(double rate)
        {
            if (rate < 0 || double.IsNaN(rate)) throw new ArgumentOutOfRangeException(nameof(rate));
            if (rate == 0) return 0;

            int removedTotal = 0;
            foreach (var product in ItemIds.Products)
            {
                int removed = (int)Math.Min(shelf[(int)product], Math.Floor(shelf[(int)product] * rate));
                shelf[(int)product] -= removed;
                removedTotal += removed;
            }
            return removedTotal;
        }

        /// <summary>진열대에서 팔린다. 받은 돈을 현금에 더하고 그 금액을 돌려준다. 모험가 구매가 부른다.</summary>
        public long SellFromShelf(ItemId product, int quantity, int price)
        {
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            if (price < 1) throw new ArgumentOutOfRangeException(nameof(price));
            if (!ItemIds.IsProduct(product)) throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
            if (quantity > shelf[(int)product]) throw new InvalidOperationException($"진열대 {product} 재고 {shelf[(int)product]}개보다 많이 팔 수 없다.");

            long revenue = (long)quantity * price;
            shelf[(int)product] -= quantity;
            Cash += revenue;
            return revenue;
        }

        // ── 복원 훅 ──────────────────────────────────────────────

        /// <summary>진열대에 완제품을 직접 올린다(세이브 복원·테스트 준비용). 현금은 움직이지 않는다.</summary>
        public void AddToShelf(ItemId product, int quantity)
        {
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            if (!ItemIds.IsProduct(product)) throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
            shelf[(int)product] += quantity;
        }

        /// <summary>재료 재고를 직접 넣는다(세이브 복원·테스트 준비용).</summary>
        public void AddMaterial(ItemId material, int quantity)
        {
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            if (!ItemIds.IsMaterial(material)) throw new ArgumentException($"{material}은(는) 재료가 아니다.", nameof(material));
            materials[(int)material] += quantity;
        }
    }
}
