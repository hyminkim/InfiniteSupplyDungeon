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
        // 죽은 코드가 아니다 — 확정 2번(습격이 창고 용량을 깎는다)이 Stage 1-5에서 호출처를 만들어 준다.
        public bool IsStorageOver => StorageUsed > StorageCapacity;
        /// <summary>결산에서 폐기하거나 확장해야 하는 초과분. 초과가 아니면 0.</summary>
        // 죽은 코드가 아니다 — 확정 2번(습격이 창고 용량을 깎는다)이 Stage 1-5에서 호출처를 만들어 준다.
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

            BuyUnchecked(id, quantity, cost);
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
        /// ★ 1:1 전제. 재료가 공방에 들어갈 때 이미 창고에서 빠졌으므로, 1:1 수율에서는 가공이
        /// 창고를 순증시키지 않는다(따라서 여기서 창고 초과가 새로 생기지 않는다).
        /// 비율을 바꾸면(1:N) 가공 자체가 창고 초과 경로가 되므로 초과 처리를 새로 만들어야 한다.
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

            MoveToStall(product, quantity);
        }

        /// <summary>
        /// `Display`의 대칭 — 매대에서 창고로 내린다.
        /// ⚠️ `Apply`는 이 함수를 쓰지 않는다 — 중간 상태가 합법적으로 용량을 넘기 때문에 검사 없는
        /// 내부 이동을 쓴다(로드맵 §4-1). 따라서 지금 프로덕션 호출처는 0이다.
        /// </summary>
        public void Undisplay(ItemId product, int quantity)
        {
            RequireNonNegative(quantity, nameof(quantity));
            if (!ItemIds.IsProduct(product))
                throw new ArgumentException($"{product}은(는) 완제품이 아니라 매대에서 내릴 수 없다.", nameof(product));
            if (quantity == 0) return;

            if (quantity > displayed[(int)product])
                throw new InvalidOperationException($"진열 수량 초과: {product} 매대에는 {displayed[(int)product]}개뿐이다.");
            if (quantity > StorageFree)
                throw new InvalidOperationException($"창고 부족: {quantity}개를 넣어야 하는데 여유는 {StorageFree}칸이다.");

            MoveToStorage(product, quantity);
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

        /// <summary>
        /// 영업이 끝나고 안 팔린 진열품을 창고로 되돌린다. 창고가 넘칠 수 있다.
        /// ⚠️ 기획 확정 1번(2026-09-13 · 안 팔린 진열품은 매대에 그대로 남는다)으로 호출처가 0이 되었다.
        /// Stage 3에서 `AdvanceDay`가 완성된 뒤에도 끝내 안 쓰이면 삭제한다.
        /// </summary>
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

        // ── ⑤밤 습격 (확정 2·4·5번) ─────────────────────────────
        // 확정 2번: 창고 초과는 재고가 늘어서가 아니라 "용량이 줄어서" 생긴다 — 방향이 반대다.
        // 확정 4번: 대상 선정은 완전 랜덤이고 플레이어는 무엇을 잃을지 고르지 않는다.
        // 확정 5번: 매대도 창고와 동등한 습격 대상이다.

        /// <summary>
        /// 창고 용량을 깎는다. 몬스터 습격으로 창고 자체가 파괴될 때 쓴다.
        /// ⚠️ `ExpandStorage`의 <see cref="RequirePositive"/>와 반대로 <c>amount == 0</c>을 받아 0을
        /// 반환한다 — "조용한 밤"(습격이 없었다)은 정상 결과이지 잘못된 입력이 아니다.
        /// **초과를 허용한다** — 깎는 것 자체가 초과를 만드는 것이 확정 2번의 요지다. 해소(폐기)는
        /// 호출하는 쪽(<see cref="DiscardOverflow"/>)의 몫이다.
        /// </summary>
        /// <returns>실제로 깎인 양. 0 미만으로는 내려가지 않는다(현재 용량만큼만 깎인다).</returns>
        public int ShrinkStorage(int amount)
        {
            RequireNonNegative(amount, nameof(amount));
            int actual = Math.Min(amount, StorageCapacity);
            StorageCapacity -= actual;
            return actual;
        }

        /// <summary>매대 용량을 깎는다. <see cref="ShrinkStorage"/>와 같은 규칙(초과 허용, 0 허용).</summary>
        /// <returns>실제로 깎인 양.</returns>
        public int ShrinkStall(int amount)
        {
            RequireNonNegative(amount, nameof(amount));
            int actual = Math.Min(amount, StallCapacity);
            StallCapacity -= actual;
            return actual;
        }

        /// <summary>
        /// 몬스터가 <paramref name="count"/>개를 약탈해 간다. **창고와 매대를 하나의 풀로 묶어
        /// 균등 추출한다**(확정 5번) — 둘을 나눠 뽑지 않는다. "매대로 빼두면 안전하다"가 성립하면
        /// 이 게임의 긴장(§4.2)이 매대 쪽으로 도망치는 것으로 무너진다.
        ///
        /// 프로젝트_개요 §11에 단일 풀 vs 구역별 개별 판정이 **열린 질문으로 등록돼 있다.**
        /// 이 함수 하나만 바뀌면 되므로 되돌리기는 싸다.
        /// </summary>
        /// <param name="rng">
        /// ★ 반드시 호출하는 쪽이 들고 있는 시드 고정 인스턴스를 넘긴다. 여기서 새로 만들거나
        /// 필드로 보관하지 않는다 — `ShopState`는 지금까지 난수를 전혀 쓰지 않던 클래스라
        /// 여기가 결정론이 깨지기 가장 쉬운 자리다(프로토타입_구현_로드맵 §4-3).
        /// </param>
        /// <param name="into">재사용할 누산기. null이면 새로 만든다(테스트 등 1회성 호출용).</param>
        public ItemTally Loot(Random rng, int count, ItemTally.Builder into = null)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            RequireNonNegative(count, nameof(count));

            var builder = into ?? new ItemTally.Builder();
            builder.Clear();

            for (int i = 0; i < count; i++)
            {
                // 매 추출 전에 반드시 다시 센다 — rng.Next(0)은 0을 반환하므로, 풀이 빈 채로
                // 걸어가면 아무 것도 못 찾고 조용히 넘어가 버린다(버그가 아니라 정지 조건이다).
                int total = StorageUsed + DisplayedTotal;
                if (total == 0) break;

                int pick = rng.Next(total);
                if (!TryTakeOne(stock, ref pick, builder))
                    TryTakeOne(displayed, ref pick, builder);
            }

            return builder.Build();
        }

        /// <summary>
        /// 용량이 줄어 넘친 만큼 자동으로 버린다. 창고는 <see cref="IsStorageOver"/>인 동안,
        /// 매대는 <see cref="DisplayedTotal"/>이 <see cref="StallCapacity"/>를 넘는 동안 각각
        /// 균등 랜덤으로 1개씩 폐기한다.
        ///
        /// **매대 초과분은 창고로 되돌리지 않고 그 자리에서 폐기한다.** 되돌리면 창고 초과로
        /// 연쇄되어, 확정 1번이 없앤 <see cref="ReturnDisplayToStorage"/>가 사실상 되살아난다.
        /// </summary>
        public ItemTally DiscardOverflow(Random rng, ItemTally.Builder into = null)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var builder = into ?? new ItemTally.Builder();
            builder.Clear();

            while (StorageUsed > StorageCapacity)
            {
                int total = StorageUsed;
                if (total == 0) break; // 이론상 도달하지 않는다(StorageUsed > StorageCapacity >= 0이면 total > 0)
                int pick = rng.Next(total);
                TryTakeOne(stock, ref pick, builder);
            }

            while (DisplayedTotal > StallCapacity)
            {
                int total = DisplayedTotal;
                if (total == 0) break;
                int pick = rng.Next(total);
                TryTakeOne(displayed, ref pick, builder);
            }

            return builder.Build();
        }

        /// <summary>
        /// 하룻밤 습격 전체(확정 3번: 판정은 밤 안에서 전부 끝난다). 약탈 → 용량 파괴 → 초과 자동
        /// 폐기 순으로 <paramref name="rng"/> **하나를 그대로 전달**한다. Stage 3의 `AdvanceDay`는
        /// 밤마다 이 메서드 하나만 부르면 된다.
        /// </summary>
        public RaidLoss Raid(Random rng, int lootCount, int storageLoss, int stallLoss)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var looted = Loot(rng, lootCount);
            int actualStorageLoss = ShrinkStorage(storageLoss);
            int actualStallLoss = ShrinkStall(stallLoss);
            var discarded = DiscardOverflow(rng);

            return new RaidLoss(looted, discarded, actualStorageLoss, actualStallLoss);
        }

        /// <summary>
        /// <paramref name="pick"/>이 가리키는 칸을 <paramref name="counts"/>에서 찾아 1개 줄이고
        /// 누산기에 더한다. 못 찾으면(=pick이 이 배열의 합보다 크면) <paramref name="pick"/>에서
        /// 이 배열의 합을 뺀 채로 돌려주고 false — 호출하는 쪽이 다음 배열에서 이어서 찾는다.
        /// </summary>
        bool TryTakeOne(int[] counts, ref int pick, ItemTally.Builder into)
        {
            for (int idx = 0; idx < counts.Length; idx++)
            {
                if (pick < counts[idx])
                {
                    counts[idx]--;
                    into.Add((ItemId)idx, 1);
                    return true;
                }
                pick -= counts[idx];
            }
            return false;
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

        // 존 분기를 Domain에 두는 이유 — App/Presentation이 세 갈래 분기를 각자 복사하면
        // 확장 규칙이 세 곳으로 흩어진다.
        public int CapacityOf(ExpansionZone zone)
        {
            switch (zone)
            {
                case ExpansionZone.Storage: return StorageCapacity;
                case ExpansionZone.Stall: return StallCapacity;
                case ExpansionZone.Workshop: return WorkshopCapacity;
                default: throw new ArgumentOutOfRangeException(nameof(zone), zone, null);
            }
        }

        public void Expand(ExpansionZone zone, int amount, int cost)
        {
            switch (zone)
            {
                case ExpansionZone.Storage: ExpandStorage(amount, cost); break;
                case ExpansionZone.Stall: ExpandStall(amount, cost); break;
                case ExpansionZone.Workshop: ExpandWorkshop(amount, cost); break;
                default: throw new ArgumentOutOfRangeException(nameof(zone), zone, null);
            }
        }

        // ── ③영업 주문 처리 (PlayerOrder) ───────────────────────

        /// <summary>이 완제품의 목표 수량이 현재 진열량에서 얼마나 움직이는지. 양수면 올리기, 음수면 내리기.</summary>
        public int DisplayDeltaOf(ItemId product, PlayerOrder order)
            => order.DisplayOf(product) - displayed[(int)product];

        /// <summary>모든 완제품의 델타 합. 창고에 미치는 순영향(부호 있는 값)이다.</summary>
        int TotalDisplayDelta(PlayerOrder order)
        {
            int total = 0;
            foreach (var product in ItemIds.Products)
                total += DisplayDeltaOf(product, order);
            return total;
        }

        /// <summary>
        /// 하루의 시작. 매입은 비우고 진열 목표는 지금 매대 그대로로 맞춘다.
        /// 목표 수량 계약에서 0은 "매대를 비워라"이므로, `Clear`로 하루를 시작하면 매일 아침
        /// 매대를 쏟는 주문이 된다.
        /// </summary>
        public void ResetOrder(PlayerOrder order)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));

            order.Clear();
            foreach (var product in ItemIds.Products)
                order.SetDisplay(product, displayed[(int)product]);
        }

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
            long otherCost = order.TotalBuyCost(quote) - (long)mine * price;
            int otherQuantity = order.TotalBuyQuantity - mine;

            long byGold = price > 0 ? (Gold - otherCost) / price : int.MaxValue;
            // 진열 목표를 올리면 창고가 비고, 내리면 찬다. 그래서 부호 있는 항이다.
            int byStorage = StorageFree - otherQuantity + TotalDisplayDelta(order);
            int byMarket = quote[material].MarketStock;

            // byGold는 long이어도 실제로는 int 범위를 넘지 않는다(Gold·price가 int이므로) —
            // 다만 식의 형태(빼기)를 그대로 두려고 long으로 계산한다. 최종 결과는 슬라이더 maxValue용 int.
            long limited = Math.Min(byGold, Math.Min(byStorage, byMarket));
            return (int)Math.Max(0L, Math.Min(limited, int.MaxValue));
        }

        /// <summary>
        /// 오늘 이 완제품을 최대 몇 개까지 매대 목표로 올릴 수 있는지. 슬라이더의 `maxValue`에 그대로 쓴다.
        /// </summary>
        public int MaxDisplayable(ItemId product, PlayerOrder order)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            if (!ItemIds.IsProduct(product)) return 0;

            // 다른 완제품의 "목표" 합. 표현은 예전과 같지만(TotalDisplayQuantity - DisplayOf)
            // 진열이 "오늘 올리는 개수"에서 "매대 목표 수량"으로 바뀌면서 의미도 목표 기준으로 바뀌었다.
            int otherTargets = order.TotalDisplayQuantity - order.DisplayOf(product);

            // 이미 매대에 올라간 몫도 목표의 사정권이다 — 목표를 그대로 유지하는 것도 "선택"이기 때문이다.
            int byStock = stock[(int)product] + displayed[(int)product];
            // StallFree가 아니다. 목표가 곧 최종 점유량이므로 현재 진열량을 또 빼면 이중 차감이 된다.
            int byStall = StallCapacity - otherTargets;

            return Math.Max(0, Math.Min(byStock, byStall));
        }

        /// <summary>
        /// 오늘 이 완제품의 매대 목표를 최소 몇 개까지 내릴 수 있는지.
        /// 목표를 내리면 그만큼 창고가 차므로 바닥이 0이 아닐 수 있다.
        ///
        /// 유도: 최종 창고 사용량 = StorageUsed + order.TotalBuyQuantity - TotalDisplayDelta(order) 여야
        /// StorageCapacity를 넘지 않는다. TotalDisplayDelta(order) = otherDelta + delta_p,
        /// delta_p = t - displayed[p] (t = 이 품목의 목표). 넘지 않는 조건을 t에 대해 정리하면:
        ///   StorageUsed + buy - otherDelta - delta_p &lt;= StorageCapacity
        ///   -delta_p &lt;= StorageCapacity - StorageUsed - buy + otherDelta
        ///   delta_p &gt;= StorageUsed + buy - otherDelta - StorageCapacity
        ///   t &gt;= displayed[p] + StorageUsed + buy - otherDelta - StorageCapacity
        /// 이 우변이 바닥(floor)이다. 수량만 관여하므로 `quote`는 받지 않는다.
        /// </summary>
        public int MinDisplayable(ItemId product, PlayerOrder order)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            if (!ItemIds.IsProduct(product)) return 0;

            int otherDelta = TotalDisplayDelta(order) - DisplayDeltaOf(product, order);
            int floor = displayed[(int)product] + (StorageUsed + order.TotalBuyQuantity - otherDelta - StorageCapacity);

            return Math.Max(0, floor);
        }

        /// <summary>
        /// 오늘 이 재료를 최대 몇 개까지 가공 지시로 넣을 수 있는지. 슬라이더 maxValue에 그대로 쓴다.
        /// 진열과 달리 창고 용량은 걸리지 않는다 — 재료 1 : 상품 1이라 가공이 창고 총량을 바꾸지 않기 때문이다.
        /// </summary>
        public int MaxCraftable(ItemId material, PlayerOrder order)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            if (!ItemIds.IsMaterial(material)) return 0;

            int mine = order.CraftOf(material);
            int otherCraft = order.TotalCraftQuantity - mine;

            // 공방 처리량은 모든 재료가 나눠 쓰는 공유 자원이다
            int byWorkshop = WorkshopFree - otherCraft;
            // 오늘 매입분은 밤이 오기 전에 창고에 들어와 있다
            int byStock = stock[(int)material] + order.BuyOf(material);

            return Math.Max(0, Math.Min(byWorkshop, byStock));
        }

        /// <summary>
        /// 주문을 확정하면 이 품목의 창고 재고가 얼마가 되는지. 가공은 계산에 넣지 않는다 —
        /// 가공 투입은 ⑤밤이고, 재료 1 : 상품 1이라 창고 총량은 그대로다(품목 구성만 밤사이 바뀐다).
        /// </summary>
        public int ProjectedStockOf(ItemId id, PlayerOrder order)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));

            if (ItemIds.IsMaterial(id)) return stock[(int)id] + order.BuyOf(id);
            if (ItemIds.IsProduct(id)) return stock[(int)id] - DisplayDeltaOf(id, order);
            return stock[(int)id];
        }

        /// <summary>
        /// 주문을 확정하면 이 품목을 창고 + 매대를 합쳐 총 몇 개 쥐고 있게 되는지.
        /// 진열 목표를 올리든 내리든 창고와 매대 사이를 오갈 뿐이라 **합계는 진열 결정에
        /// 영향받지 않는다** — 오늘 이 품목을 실제로 몇 개 쥐고 있는지만 보여준다.
        /// </summary>
        public int ProjectedOnHandOf(ItemId id, PlayerOrder order)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));

            int onHand = ProjectedStockOf(id, order);
            if (ItemIds.IsProduct(id)) onHand += order.DisplayOf(id); // 재료는 매대에 오르지 않는다
            return onHand;
        }

        /// <summary>
        /// 주문을 적용하면 어떻게 되는지 미리 계산한다. **상태를 바꾸지 않는다.**
        /// 슬라이더를 드래그하는 동안 UI는 이 값만 읽고, 확정은 Decide 때 <see cref="Apply"/>로 한 번만 한다.
        ///
        /// `MaxBuyable`/`MaxDisplayable`이 UI 슬라이더로만 막던 두 상한(재고 · 시장 물량)이 여기로 들어왔다.
        /// 이제 `IsValid == true`는 `Apply` 성공을 **보장한다**(로드맵 §4-1의 구멍 3개가 여기서 닫힌다).
        /// </summary>
        public OrderPreview Preview(PlayerOrder order, DailyQuote quote)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));

            // 할당 0을 유지한다 — 드래그 중 매 프레임 호출된다. foreach는 ItemIds.Materials/Products
            // 배열의 고속 경로다(LINQ가 아니다).
            int buyQuantity = 0;
            long buyCost = 0L;
            OrderFault faults = OrderFault.None;
            ItemId faultItem = default;
            bool faultItemSet = false;

            foreach (var material in ItemIds.Materials)
            {
                int q = order.BuyOf(material);
                if (q == 0) continue;

                buyQuantity += q;
                buyCost += (long)q * quote[material].Price;

                if (q > quote[material].MarketStock)
                {
                    faults |= OrderFault.MarketShort;
                    if (!faultItemSet) { faultItem = material; faultItemSet = true; }
                }
            }

            int target = 0;
            int up = 0;
            int down = 0;

            foreach (var product in ItemIds.Products)
            {
                int t = order.DisplayOf(product);
                int d = t - displayed[(int)product];
                target += t;

                if (d > 0)
                {
                    up += d;
                    if (d > stock[(int)product])
                    {
                        faults |= OrderFault.StockShort;
                        if (!faultItemSet) { faultItem = product; faultItemSet = true; }
                    }
                }
                else
                {
                    down += -d;
                }
            }

            int craftQuantity = 0;
            foreach (var material in ItemIds.Materials)
            {
                int q = order.CraftOf(material);
                if (q == 0) continue;
                craftQuantity += q;
                if (q > stock[(int)material] + order.BuyOf(material))
                {
                    faults |= OrderFault.CraftShort;
                    if (!faultItemSet) { faultItem = material; faultItemSet = true; }
                }
            }

            long goldAfter = Gold - buyCost;
            int storageUsedAfter = StorageUsed + buyQuantity - up + down;
            int stallUsedAfter = target;

            if (goldAfter < 0) faults |= OrderFault.NotAffordable;
            if (storageUsedAfter > StorageCapacity) faults |= OrderFault.StorageOver;
            if (stallUsedAfter > StallCapacity) faults |= OrderFault.StallOver;
            // 공방은 밤에는 비어 있으므로 가공 지시 총합이 곧 그날 밤의 공방 사용량이다.
            if (craftQuantity > WorkshopFree) faults |= OrderFault.WorkshopOver;

            return new OrderPreview(
                buyQuantity, buyCost, target,
                up, down,
                goldAfter,
                storageUsedAfter, StorageCapacity,
                stallUsedAfter, StallCapacity,
                craftQuantity, craftQuantity, WorkshopCapacity,
                faults, faultItem);
        }

        /// <summary>
        /// 확정된 주문을 실제로 적용한다. UI는 Decide를 누를 때 이 메서드만 호출한다.
        ///
        /// 원자성은 롤백이 아니라 **관문(Preview) 뒤에 실패할 수 있는 단계가 없다**는 데서 온다.
        /// ①내리기는 `-d &lt;= displayed[p]`가 구조적으로 보장되고, ②올리기는 `StockShort`를 Preview가
        /// 이미 봤으며 ①이 창고를 채운 뒤라 더 여유롭고, ③매입은 `NotAffordable`을 Preview가 봤다.
        ///
        /// 검사 없는 내부 이동(MoveToStall/MoveToStorage/BuyUnchecked)을 쓰는 이유: **중간 상태가
        /// 합법적으로 용량을 넘는다**(예: 창고 100/100 · 철검 목표 0 + 갑옷 목표 20 → 중간 120/100,
        /// 최종 100/100). 순서로는 해결되지 않는다 — 반대 패턴(내리기가 나중이면 터지는 경우)도 존재한다.
        ///
        /// 순서를 ①→②→③으로 유지하는 이유는 정확성이 아니라 **매대가 중간에 용량을 넘지 않는
        /// 유일한 순서**라서다(나중에 단계 사이 불변식 검증을 넣을 여지로 남겨 둔다).
        ///
        /// 가공 지시는 여기서 다루지 않는다 — 가공 투입은 ⑤밤에 EconomySimulation이 한다.
        /// </summary>
        public void Apply(PlayerOrder order, DailyQuote quote)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));

            var preview = Preview(order, quote);
            if (!preview.IsValid)
                throw new InvalidOperationException($"적용할 수 없는 주문이다 — {preview}");

            // 여기부터는 실패할 수 없다.

            // ① 내리기 — 목표를 내린 품목부터 매대를 비워 창고 자리를 만든다.
            foreach (var product in ItemIds.Products)
            {
                int d = DisplayDeltaOf(product, order);
                if (d < 0) MoveToStorage(product, -d);
            }

            // ② 올리기 — ①이 만들어 준 창고 여유 안에서 매대로 옮긴다.
            foreach (var product in ItemIds.Products)
            {
                int d = DisplayDeltaOf(product, order);
                if (d > 0) MoveToStall(product, d);
            }

            // ③ 매입 — 진열로 비운 창고까지 포함해서 들어간다.
            foreach (var material in ItemIds.Materials)
            {
                int q = order.BuyOf(material);
                if (q > 0) BuyUnchecked(material, q, (long)q * quote[material].Price);
            }
        }

        // ── 내부 ────────────────────────────────────────────────

        /// <summary>창고→매대. 검사 없음 — 호출하는 쪽이 이미 검증했거나, 구조적으로 안전할 때만 쓴다.</summary>
        void MoveToStall(ItemId product, int quantity)
        {
            stock[(int)product] -= quantity;
            displayed[(int)product] += quantity;
        }

        /// <summary>매대→창고. 검사 없음.</summary>
        void MoveToStorage(ItemId product, int quantity)
        {
            displayed[(int)product] -= quantity;
            stock[(int)product] += quantity;
        }

        /// <summary>소지금→창고 재고. 검사 없음. cost는 이미 (long)quantity * unitPrice로 계산된 값을 받는다.</summary>
        void BuyUnchecked(ItemId id, int quantity, long cost)
        {
            Gold -= (int)cost; // 호출하는 쪽이 cost <= Gold(int)를 이미 보장했다
            stock[(int)id] += quantity;
        }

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
