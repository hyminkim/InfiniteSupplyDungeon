using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 상점의 상태. 소지금과 3대 수용량(창고 · 매대 · 공방), 그리고 그 내용물.
    /// 게임 전체가 사실상 이 세 용량 수치로 압축된다(기획서 §3).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// 물건은 창고 · 매대 · 공방 세 곳 중 한 곳에만 있다. 옮길 때는 항상 한쪽에서 빼고 다른 쪽에 넣는다.
    /// </summary>
    public class ShopState
    {
        // ── 소지금 ──────────────────────────────────────────────
        public int Gold { get; private set; }

        // ── 3대 수용량 ──────────────────────────────────────────
        /// <summary>창고: 재료와 완제품을 합산해 보관할 수 있는 한도. 초과하면 턴을 넘길 수 없다.</summary>
        public int StorageCapacity { get; private set; }
        /// <summary>매대: 하루에 진열할 수 있는 최대 수량. 칸 배분이 곧 포트폴리오.</summary>
        public int StallCapacity { get; private set; }
        /// <summary>공방: 하룻밤에 가공할 수 있는 한도.</summary>
        public int WorkshopCapacity { get; private set; }

        // ── 내용물 (ItemId를 인덱스로 쓴다) ─────────────────────
        readonly int[] stock;      // 창고 재고. 재료와 완제품을 같이 넣는다
        readonly int[] displayed;  // 매대에 올린 수량 (완제품만)
        readonly int[] inWorkshop; // 공방에 넣은 수량 (재료만)

        /// <summary>
        /// 재료→완제품 가공 규칙. RecipeTable(Data)을 struct로 변환해 주입받는다.
        /// 인터페이스가 아니라 배열로 받는 이유: foreach가 배열 고속 경로를 타서 열거자 할당이 0이 된다.
        /// (IReadOnlyList로 받으면 CraftOvernight 호출마다 힙 할당 1건 — 배속 밸런싱 루프에서 그대로 쌓인다)
        /// </summary>
        readonly CraftingRecipe[] recipes;

        public ShopState(int gold, int storageCapacity, int stallCapacity, int workshopCapacity, CraftingRecipe[] recipes)
        {
            if (gold < 0) throw new ArgumentOutOfRangeException(nameof(gold));
            if (storageCapacity < 0) throw new ArgumentOutOfRangeException(nameof(storageCapacity));
            if (stallCapacity < 0) throw new ArgumentOutOfRangeException(nameof(stallCapacity));
            if (workshopCapacity < 0) throw new ArgumentOutOfRangeException(nameof(workshopCapacity));

            Gold = gold;
            StorageCapacity = storageCapacity;
            StallCapacity = stallCapacity;
            WorkshopCapacity = workshopCapacity;
            this.recipes = recipes ?? throw new ArgumentNullException(nameof(recipes));

            stock = new int[ItemIds.Count];
            displayed = new int[ItemIds.Count];
            inWorkshop = new int[ItemIds.Count];
        }

        // ── 조회 ────────────────────────────────────────────────

        public int StockOf(ItemId id) => stock[(int)id];
        public int DisplayedOf(ItemId id) => displayed[(int)id];
        public int InWorkshopOf(ItemId id) => inWorkshop[(int)id];

        /// <summary>창고에 들어 있는 총 개수 (재료 + 완제품).</summary>
        public int StorageUsed => Sum(stock);
        /// <summary>남은 창고 여유분. 초과 상태면 음수가 된다.</summary>
        public int StorageFree => StorageCapacity - StorageUsed;
        public bool IsStorageOver => StorageUsed > StorageCapacity;
        /// <summary>결산에서 폐기하거나 확장해야 하는 초과분. 초과가 아니면 0.</summary>
        public int StorageOverflow => Math.Max(0, StorageUsed - StorageCapacity);

        public int DisplayedTotal => Sum(displayed);
        public int StallFree => StallCapacity - DisplayedTotal;

        public int WorkshopUsed => Sum(inWorkshop);
        public int WorkshopFree => WorkshopCapacity - WorkshopUsed;

        // ── 01 BUY 산다 ─────────────────────────────────────────

        /// <summary>소지금과 창고 여유분 안에서 살 수 있는지. 오늘 시장 물량(남은 매물) 한도는 호출하는 쪽이 본다.</summary>
        public bool CanBuy(int quantity, int unitPrice)
            => quantity >= 0 && unitPrice >= 0 && CostOf(quantity, unitPrice) <= Gold && quantity <= StorageFree;

        /// <summary>매입한 물건은 바로 창고로 들어간다.</summary>
        public void Buy(ItemId id, int quantity, int unitPrice)
        {
            RequireNonNegative(quantity, nameof(quantity));
            RequireNonNegative(unitPrice, nameof(unitPrice));
            if (quantity == 0) return;

            // CanBuy와 같은 식(CostOf)을 쓴다. 따로 곱하면 한쪽만 오버플로를 먹는다.
            long cost = CostOf(quantity, unitPrice);
            if (cost > Gold)
                throw new InvalidOperationException($"소지금 부족: {cost} G가 필요한데 {Gold} G뿐이다.");
            if (quantity > StorageFree)
                throw new InvalidOperationException($"창고 부족: {quantity}개를 넣어야 하는데 여유는 {StorageFree}칸이다.");

            Gold -= (int)cost; // cost <= Gold(int)가 보장된 뒤이므로 안전하다
            stock[(int)id] += quantity;
        }

        // ── 02 CRAFT 만든다 ─────────────────────────────────────

        /// <summary>창고의 재료를 공방에 넣는다. 하룻밤 뒤에 완제품이 된다.</summary>
        public void PutInWorkshop(ItemId material, int quantity)
        {
            RequireNonNegative(quantity, nameof(quantity));
            if (!ItemIds.IsMaterial(material))
                throw new ArgumentException($"{material}은(는) 재료가 아니라 공방에 넣을 수 없다.", nameof(material));
            if (quantity == 0) return;

            if (quantity > stock[(int)material])
                throw new InvalidOperationException($"재고 부족: {material} {quantity}개가 필요한데 {stock[(int)material]}개뿐이다.");
            if (quantity > WorkshopFree)
                throw new InvalidOperationException($"공방 처리량 초과: 남은 처리량은 {WorkshopFree}개다.");

            stock[(int)material] -= quantity;
            inWorkshop[(int)material] += quantity;
        }

        /// <summary>
        /// 밤 사이 공방의 재료를 재료 1 : 상품 1로 완제품화해서 창고로 돌려보낸다.
        /// 완제품이 창고를 넘칠 수 있다. 초과 처리는 결산(④)의 몫이므로 여기서 막지 않는다.
        /// </summary>
        /// <returns>가공된 총 개수.</returns>
        public int CraftOvernight()
        {
            int crafted = 0;
            foreach (var recipe in recipes)
            {
                int n = inWorkshop[(int)recipe.Material];
                if (n == 0) continue;

                inWorkshop[(int)recipe.Material] = 0;
                stock[(int)recipe.Product] += n;
                crafted += n;
            }
            return crafted;
        }

        // ── 03 SELL 판다 ────────────────────────────────────────

        /// <summary>창고의 완제품을 매대에 올린다.</summary>
        public void Display(ItemId product, int quantity)
        {
            RequireNonNegative(quantity, nameof(quantity));
            if (!ItemIds.IsProduct(product))
                throw new ArgumentException($"{product}은(는) 완제품이 아니라 매대에 올릴 수 없다.", nameof(product));
            if (quantity == 0) return;

            if (quantity > stock[(int)product])
                throw new InvalidOperationException($"재고 부족: {product} {quantity}개가 필요한데 {stock[(int)product]}개뿐이다.");
            if (quantity > StallFree)
                throw new InvalidOperationException($"매대 칸 부족: 남은 칸은 {StallFree}개다.");

            stock[(int)product] -= quantity;
            displayed[(int)product] += quantity;
        }

        /// <summary>매대에서 팔린 만큼 빼고 대금을 받는다.</summary>
        /// <returns>실제 매출액.</returns>
        public int SellFromDisplay(ItemId product, int quantity, int unitPrice)
        {
            RequireNonNegative(quantity, nameof(quantity));
            RequireNonNegative(unitPrice, nameof(unitPrice));
            if (quantity == 0) return 0;

            if (quantity > displayed[(int)product])
                throw new InvalidOperationException($"진열 수량 초과: {product} 매대에는 {displayed[(int)product]}개뿐이다.");

            displayed[(int)product] -= quantity;
            int revenue = quantity * unitPrice;
            Gold += revenue;
            return revenue;
        }

        /// <summary>영업이 끝나고 안 팔린 진열품을 창고로 되돌린다. 창고가 넘칠 수 있다.</summary>
        /// <returns>되돌린 총 개수.</returns>
        public int ReturnDisplayToStorage()
        {
            int returned = 0;
            for (int i = 0; i < ItemIds.Count; i++)
            {
                int n = displayed[i];
                if (n == 0) continue;

                displayed[i] = 0;
                stock[i] += n;
                returned += n;
            }
            return returned;
        }

        // ── 04 결산 · ⑤ 밤 ─────────────────────────────────────

        /// <summary>창고에서 물건을 덜어낸다. 초과분 폐기와 몬스터 습격 손실에 같이 쓴다.</summary>
        /// <returns>실제로 빠진 개수. 재고보다 많이 요구하면 있는 만큼만 빠진다.</returns>
        public int RemoveFromStorage(ItemId id, int quantity)
        {
            RequireNonNegative(quantity, nameof(quantity));
            int removed = Math.Min(quantity, stock[(int)id]);
            stock[(int)id] -= removed;
            return removed;
        }

        // ── 소지금 · 확장 ───────────────────────────────────────

        public bool CanPay(int gold) => gold >= 0 && gold <= Gold;

        /// <summary>유지비 · 세금 · 확장 비용 등 지출 공용.</summary>
        public void Pay(int gold)
        {
            RequireNonNegative(gold, nameof(gold));
            if (gold > Gold)
                throw new InvalidOperationException($"소지금 부족: {gold} G가 필요한데 {Gold} G뿐이다.");
            Gold -= gold;
        }

        public void Earn(int gold)
        {
            RequireNonNegative(gold, nameof(gold));
            Gold += gold;
        }

        // 확장 비용과 유지비 곡선은 Data 계층(CostCurve)이 들고 있고, 여기는 결과만 받는다.
        // ⚠️ 검증이 지불보다 먼저다. Pay를 앞세우면 amount가 잘못됐을 때 돈만 나가고 예외가 터진다(롤백 없음).
        public void ExpandStorage(int amount, int cost)
        {
            RequirePositive(amount);
            Pay(cost);
            StorageCapacity += amount;
        }

        public void ExpandStall(int amount, int cost)
        {
            RequirePositive(amount);
            Pay(cost);
            StallCapacity += amount;
        }

        public void ExpandWorkshop(int amount, int cost)
        {
            RequirePositive(amount);
            Pay(cost);
            WorkshopCapacity += amount;
        }

        // ── ③영업 주문 처리 (PlayerOrder) ───────────────────────

        /// <summary>
        /// 오늘 이 재료를 최대 몇 개까지 살 수 있는지. 슬라이더의 `maxValue`에 그대로 쓴다.
        ///
        /// 소지금과 창고 칸은 **모든 품목이 나눠 쓰는 공유 자원**이므로(기획서 §4.2 "물량이 곧 전략"),
        /// 주문에 이미 담긴 다른 품목의 몫을 뺀 나머지로 계산한다. 철광석에 예산을 쓰면 가죽 슬라이더가 줄어든다.
        /// </summary>
        public int MaxBuyable(ItemId material, PlayerOrder order, DailyQuote quote)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            if (!ItemIds.IsMaterial(material)) return 0;

            int price = quote[material].Price;
            int mine = order.BuyOf(material);

            // 이 품목 자신의 몫은 빼고 본다. 그래야 슬라이더를 현재 값에서 다시 올릴 여지가 남는다.
            int otherCost = order.TotalBuyCost(quote) - mine * price;
            int otherQuantity = order.TotalBuyQuantity - mine;

            int byGold = price > 0 ? (Gold - otherCost) / price : int.MaxValue;
            // 진열은 창고를 비워주므로 그만큼 매입 여유가 늘어난다.
            int byStorage = StorageFree - otherQuantity + order.TotalDisplayQuantity;
            int byMarket = quote[material].MarketStock;

            return Math.Max(0, Math.Min(byGold, Math.Min(byStorage, byMarket)));
        }

        /// <summary>오늘 이 완제품을 최대 몇 개까지 매대에 올릴 수 있는지. 슬라이더의 `maxValue`에 그대로 쓴다.</summary>
        public int MaxDisplayable(ItemId product, PlayerOrder order)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            if (!ItemIds.IsProduct(product)) return 0;

            int otherQuantity = order.TotalDisplayQuantity - order.DisplayOf(product);

            int byStock = stock[(int)product];
            int byStall = StallFree - otherQuantity;

            return Math.Max(0, Math.Min(byStock, byStall));
        }

        /// <summary>
        /// 주문을 적용하면 어떻게 되는지 미리 계산한다. **상태를 바꾸지 않는다.**
        /// 슬라이더를 드래그하는 동안 UI는 이 값만 읽고, 확정은 Decide 때 <see cref="Apply"/>로 한 번만 한다.
        /// </summary>
        public OrderPreview Preview(PlayerOrder order, DailyQuote quote)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));

            int buyQuantity = order.TotalBuyQuantity;
            int buyCost = order.TotalBuyCost(quote);
            int displayQuantity = order.TotalDisplayQuantity;

            return new OrderPreview(
                buyQuantity, buyCost, displayQuantity,
                goldAfter: Gold - buyCost,
                storageUsedAfter: StorageUsed + buyQuantity - displayQuantity,
                storageCapacity: StorageCapacity,
                stallUsedAfter: DisplayedTotal + displayQuantity,
                stallCapacity: StallCapacity);
        }

        /// <summary>
        /// 확정된 주문을 실제로 적용한다. UI는 Decide를 누를 때 이 메서드만 호출한다.
        /// </summary>
        public void Apply(PlayerOrder order, DailyQuote quote)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));

            var preview = Preview(order, quote);
            if (!preview.IsValid)
                throw new InvalidOperationException($"적용할 수 없는 주문이다 — {preview}");

            // 진열을 먼저 처리한다. 매대로 옮긴 만큼 창고가 비어야 매입분이 들어갈 자리가 생긴다.
            // (Preview는 둘을 상계해서 계산하므로, 순서를 바꾸면 Preview가 통과시킨 주문이 Buy에서 터진다.)
            foreach (var product in ItemIds.Products)
            {
                int quantity = order.DisplayOf(product);
                if (quantity > 0) Display(product, quantity);
            }

            foreach (var material in ItemIds.Materials)
            {
                int quantity = order.BuyOf(material);
                if (quantity > 0) Buy(material, quantity, quote[material].Price);
            }
        }

        // ── 내부 ────────────────────────────────────────────────

        /// <summary>int로 곱하면 수량 × 단가가 넘칠 수 있다. 판정은 항상 long으로 한다.</summary>
        static long CostOf(int quantity, int unitPrice) => (long)quantity * unitPrice;

        static int Sum(int[] counts)
        {
            int total = 0;
            for (int i = 0; i < counts.Length; i++) total += counts[i];
            return total;
        }

        static void RequireNonNegative(int value, string name)
        {
            if (value < 0) throw new ArgumentOutOfRangeException(name, value, "음수는 넣을 수 없다.");
        }

        static void RequirePositive(int amount)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "확장량은 1 이상이어야 한다.");
        }
    }
}
