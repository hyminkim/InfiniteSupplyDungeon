using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>가공품 입고(<see cref="PlayerShop.Craft"/>)의 결과.</summary>
    public readonly struct CraftResult
    {
        /// <summary>완제품별 입고 수량.</summary>
        public readonly ItemTally Crafted;
        /// <summary>입고 후 창고 과적. 0이 아니면 결산 팝업을 닫기 전에 창고 정리가 필요하다(§5.7-2).</summary>
        public readonly int OverflowAfter;

        public CraftResult(ItemTally crafted, int overflowAfter)
        {
            Crafted = crafted;
            OverflowAfter = overflowAfter;
        }
    }

    /// <summary>
    /// 플레이어 상점(명세 v1.1 §4.3.1, §5.5, §5.7, §5.9): 골드와 세 공간 — 창고(원재료+완제품),
    /// 매대(완제품, 팔 물건), 작업장(원재료, 가공 대기열). 단계(Preparation/Settlement) 검사는
    /// 호출자(Session)의 몫이라 여기서 하지 않는다 — 이 클래스는 물건과 돈이 규칙에 맞게 오가는지만 지킨다.
    /// 시장 공급량(Qty_market)의 상한도 여기가 아니라 호출자가 지킨다(MaxBuy_i의 min 항 중 하나).
    ///
    /// v1.1 변경: 구역 확장·긴급 확장은 없다 — 용량은 R&amp;D 연구(RND-001~003)로만 늘어난다(§5.7-2, R&amp;D 기획서 v1.0).
    /// 용량 프로퍼티는 바깥에서 읽기 전용이고 <see cref="ApplyResearchCapacities"/>만 바꾼다. 수리는 예약이 아니라 즉시 반영이다(§5.9-2).
    /// 연구비는 골드가 아니라 창고의 마석이다(<see cref="SpendManaStone"/>).
    ///
    /// 모든 명령은 <c>CanXxx</c>(사유를 <see cref="DomainError"/>로) / <c>Xxx</c>(같은 조건에서 예외) 쌍이다.
    /// 밸런스 상수는 생성 시 받은 <see cref="SimulationParameters"/>에서 읽는다(손상 시 창고 용량이 상수에 의존하므로).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class PlayerShop
    {
        readonly SimulationParameters p;
        readonly RecipeBook recipes;

        readonly int[] warehouse = new int[ItemIds.Count];
        readonly int[] counter = new int[ItemIds.Count];
        readonly int[] workshop = new int[ItemIds.Count];

        // 가공품 입고는 매일 도는 경로라 누산기를 재사용한다(ItemTally.Builder와 같은 이유).
        readonly ItemTally.Builder craftedBuilder = new ItemTally.Builder();
        readonly ItemTally.Builder lootBuilder = new ItemTally.Builder();

        public long Gold { get; private set; }
        /// <summary>작업장 용량(CraftCapacity). 가공 횟수(배치) 단위로 센다 — 재료를 몇 개 넣었는지가 아니라 몇 번 가공하는지가 자리를 차지한다(§4.3.1).</summary>
        public int CraftCapacity { get; private set; }
        /// <summary>매대 용량(CounterCapacity). 진열 중인 완제품 총 수량의 상한이다.</summary>
        public int CounterCapacity { get; private set; }
        /// <summary>손상 전 창고 용량(WarehouseCapacity).</summary>
        public int WarehouseBaseCapacity { get; private set; }
        /// <summary>창고 확장 레벨(시작 1, §4.3.1). 수리비 산정 기준이다. R&amp;D 창고 확장(RND-001) 완료 레벨 + 1이다(R&amp;D 기획서 §5-3).</summary>
        public int WarehouseLevel { get; private set; } = 1;
        /// <summary>IsWarehouseDamaged(§4.3.1). 습격 시 참, <see cref="Repair"/>로 해제.</summary>
        public bool WarehouseDamaged { get; private set; }
#if UNITY_EDITOR
        /// <summary>에디터 전용(ISD/Dev 토글): 습격 없이 창고 손상 상태를 켜고 끈다.</summary>
        public void DevSetWarehouseDamaged(bool damaged) => WarehouseDamaged = damaged;
#endif

        public PlayerShop(SimulationParameters parameters, RecipeBook recipes = null)
            : this(parameters, parameters.InitialPlayerGold, parameters.InitialCapCraft,
                   parameters.InitialCapCounter, parameters.InitialCapWarehouse, recipes)
        {
        }

        /// <summary>테스트·세이브 복원용.</summary>
        public PlayerShop(SimulationParameters parameters, long gold, int craftCapacity, int counterCapacity, int warehouseBaseCapacity,
            RecipeBook recipes = null)
        {
            p = parameters ?? throw new ArgumentNullException(nameof(parameters));
            this.recipes = recipes ?? RecipeBook.Default;
            if (gold < 0) throw new ArgumentOutOfRangeException(nameof(gold));
            if (craftCapacity < 0) throw new ArgumentOutOfRangeException(nameof(craftCapacity));
            if (counterCapacity < 0) throw new ArgumentOutOfRangeException(nameof(counterCapacity));
            if (warehouseBaseCapacity < 0) throw new ArgumentOutOfRangeException(nameof(warehouseBaseCapacity));

            Gold = gold;
            CraftCapacity = craftCapacity;
            CounterCapacity = counterCapacity;
            WarehouseBaseCapacity = warehouseBaseCapacity;
        }

        // ── 조회 ─────────────────────────────────────────────────

        /// <summary>★ Formula §5.7-2: 유효 창고 용량 = 손상 ? floor(base · DamagedWarehouseRate) : base (명세: 60%, 내림).</summary>
        public int EffectiveWarehouseCapacity =>
            WarehouseDamaged ? (int)Math.Floor(WarehouseBaseCapacity * p.DamagedWarehouseRate) : WarehouseBaseCapacity;

        /// <summary>창고에 든 총 수량(원재료 + 완제품).</summary>
        public int WarehouseUsed => Sum(warehouse);
        public int Overflow => Math.Max(0, WarehouseUsed - EffectiveWarehouseCapacity);

        public int CounterUsed => Sum(counter);
        /// <summary>작업장이 차지한 가공 횟수 = 재료별 floor(든 재료 / 투입 수)의 합.</summary>
        public int WorkshopUsed
        {
            get
            {
                int total = 0;
                foreach (var material in ItemIds.Materials)
                    if (recipes.HasRecipeFor(material)) total += workshop[(int)material] / recipes.InputCountOf(material);
                return total;
            }
        }
        public int FreeCounterSpace => Math.Max(0, CounterCapacity - CounterUsed);
        public int FreeWorkshopSpace => Math.Max(0, CraftCapacity - WorkshopUsed);

        public int WarehouseOf(ItemId item) => warehouse[(int)item];
        public int CounterOf(ItemId product) => counter[(int)product];
        public int WorkshopOf(ItemId material) => workshop[(int)material];

        /// <summary>★ Formula §5.9-2(경제 개편): 수리비 = RepairFeeBase × 창고 기본 용량(칸당 10G, 확장하면 비싸진다).</summary>
        public long RepairCost => (long)p.RepairFeeBase * WarehouseBaseCapacity;

        // ── 원재료 매입 (§5.5-1) ─────────────────────────────────

        /// <summary>
        /// 원재료 매입 가능 여부(§5.5-1). 시장 공급량(Qty_market)과 단계(WrongStage)는 호출자가 이미 확인했다고 본다.
        /// 마석(ManaStone)도 원재료이므로 살 수 있다(R&amp;D 연구비로 쓴다, §4.3.1 RawStock 주석).
        /// 매입한 재료는 전부 창고로 들어오므로 창고 빈 자리를 넘겨서는 살 수 없다(WouldOverflow) — MaxBuy_i의 '남은 창고 여유 공간' 항.
        /// </summary>
        public DomainError CanBuy(ItemId material, int quantity, int unitPrice)
        {
            if (quantity <= 0 || unitPrice < 1) return DomainError.InvalidQuantity;
            if (!ItemIds.IsMaterial(material)) return DomainError.NotAMaterial;
            if ((long)quantity * unitPrice > Gold) return DomainError.NotEnoughGold;
            if (WarehouseUsed + quantity > EffectiveWarehouseCapacity) return DomainError.WouldOverflow;
            return DomainError.None;
        }

        /// <summary>매입: 전부 창고로 들어온다(작업장 투입은 <see cref="LoadWorkshop"/>으로 따로 한다). 쓴 금액을 돌려준다. (모험가 수입 MarketCash 가산은 호출자가 한다.)</summary>
        public long Buy(ItemId material, int quantity, int unitPrice)
        {
            DomainErrors.ThrowIfError(CanBuy(material, quantity, unitPrice), nameof(Buy));

            long cost = (long)quantity * unitPrice;
            warehouse[(int)material] += quantity;
            Gold -= cost;
            return cost;
        }

        // ── 작업장 투입 (가공 대기열 등록, §5.5-2) ───────────────

        /// <summary>
        /// 창고의 원재료를 가공 횟수(batches)만큼 작업장으로 옮길 수 있는지. 재료는 batches × 투입 수가 든다.
        /// 창고 재료가 모자라면 NotEnoughStock, 작업장 빈 자리(가공 횟수)가 모자라면 WorkshopFull.
        /// 레시피가 없는 마석은 NotAMaterial로 거절한다. 단계는 호출자의 몫이다.
        /// </summary>
        public DomainError CanLoadWorkshop(ItemId material, int batches)
        {
            if (batches <= 0) return DomainError.InvalidQuantity;
            if (!ItemIds.IsMaterial(material)) return DomainError.NotAMaterial;
            if (!recipes.HasRecipeFor(material)) return DomainError.NotAMaterial;
            if ((long)batches * recipes.InputCountOf(material) > warehouse[(int)material]) return DomainError.NotEnoughStock;
            if (batches > FreeWorkshopSpace) return DomainError.WorkshopFull;
            return DomainError.None;
        }

        /// <summary>창고의 원재료를 batches번 가공할 만큼(batches × 투입 수) 작업장으로 옮긴다. 되돌리는 명령은 없다(§5.5: 취소 불가, 영업 개시 때 입고).</summary>
        public void LoadWorkshop(ItemId material, int batches)
        {
            DomainErrors.ThrowIfError(CanLoadWorkshop(material, batches), nameof(LoadWorkshop));
            int units = batches * recipes.InputCountOf(material);
            warehouse[(int)material] -= units;
            workshop[(int)material] += units;
        }

        // ── 매대 (§5.5-3) ────────────────────────────────────────

        /// <summary>
        /// 매대 진열 목표를 target으로 맞출 수 있는지. 늘릴 땐 창고 재고가 받쳐 줘야 하고, 줄일 땐 되돌린 물건이
        /// 창고 용량을 넘기면(과적 유발) 거절한다.
        /// </summary>
        public DomainError CanSetCounter(ItemId product, int target)
        {
            if (target < 0) return DomainError.InvalidQuantity;
            if (!ItemIds.IsProduct(product)) return DomainError.NotAProduct;

            int current = counter[(int)product];
            int delta = target - current;
            if (delta > 0)
            {
                if (CounterUsed + delta > CounterCapacity) return DomainError.CounterFull;
                if (delta > warehouse[(int)product]) return DomainError.NotEnoughStock;
            }
            else if (delta < 0)
            {
                if (WarehouseUsed - delta > EffectiveWarehouseCapacity) return DomainError.WouldOverflow;
            }
            return DomainError.None;
        }

        /// <summary>창고와 매대 사이에서 물건을 옮겨 이 완제품의 진열 수량을 target으로 만든다.</summary>
        public void SetCounter(ItemId product, int target)
        {
            DomainErrors.ThrowIfError(CanSetCounter(product, target), nameof(SetCounter));

            int delta = target - counter[(int)product];
            counter[(int)product] = target;
            warehouse[(int)product] -= delta;
        }

        /// <summary>매대에서 팔린다(§5.6). 받은 금액을 돌려주고 골드에 더한다. <see cref="MarketClearing"/> 결과를 반영하는 호출자가 부른다.</summary>
        public long SellFromCounter(ItemId product, int quantity, int price)
        {
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            if (price < 1) throw new ArgumentOutOfRangeException(nameof(price));
            if (!ItemIds.IsProduct(product)) throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
            if (quantity > counter[(int)product]) throw new InvalidOperationException($"매대 {product} 재고 {counter[(int)product]}개보다 많이 팔 수 없다.");

            long revenue = (long)quantity * price;
            counter[(int)product] -= quantity;
            Gold += revenue;
            return revenue;
        }

        // ── 창고 비우기 (§5.7-2 초과분 무상 폐기) ────────────────

        /// <summary>창고에서 버릴 수 있는지. 매대·작업장의 물건은 여기서 버리지 않는다.</summary>
        public DomainError CanDiscard(ItemId item, int quantity)
        {
            if (quantity <= 0) return DomainError.InvalidQuantity;
            if (quantity > warehouse[(int)item]) return DomainError.NotEnoughStock;
            return DomainError.None;
        }

        public void Discard(ItemId item, int quantity)
        {
            DomainErrors.ThrowIfError(CanDiscard(item, quantity), nameof(Discard));
            warehouse[(int)item] -= quantity;
        }

        // ── 가공품 입고 (§5.7-1) ─────────────────────────────────

        /// <summary>
        /// 정산 때의 가공품 입고(§5.7-1). 작업장에 든 재료만 쓴다 — 창고에서 자동으로 끌어오지 않는다(투입은 <see cref="LoadWorkshop"/>).
        /// 재료별 ★ Formula §5.5-2/§5.7-1: batches = floor(units / InputCount), products = batches · OutputCount.
        /// 투입은 항상 배치 단위라 나머지는 보통 0이지만, 복원 훅으로 들어온 값이 사라지지 않도록 나머지 재료는 창고로 돌려보낸다.
        /// 완제품은 창고로 들어온다(매대 진열은 플레이어가 한다). 과적은 허용하고 창고 정리(§5.7-2)로 푼다.
        /// </summary>
        public CraftResult Craft(RecipeBook recipes)
        {
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));

            craftedBuilder.Clear();

            foreach (var material in ItemIds.Materials)
            {
                if (!recipes.HasRecipeFor(material)) continue;

                var recipe = recipes.OfMaterial(material);
                int units = workshop[(int)material];
                int batches = units / recipe.InputCount;
                int products = batches * recipe.OutputCount;
                workshop[(int)material] = 0;
                warehouse[(int)material] += units - batches * recipe.InputCount; // 나머지는 창고로

                if (products <= 0) continue;

                warehouse[(int)recipe.Product] += products;
                craftedBuilder.Add(recipe.Product, products);
            }

            return new CraftResult(craftedBuilder.Build(), Overflow);
        }

        // ── 습격 / 수리 (§5.9-2) ─────────────────────────────────

        /// <summary>
        /// ★ Formula §5.9-2: 습격 — 창고의 각 품목(원재료·완제품)과 매대의 각 완제품이 공간별로 floor(재고 · RaidLossRate)(명세: 30%)만큼 털리고,
        /// 아직 손상 전이면 손상된다(이미 손상이면 겹치지 않는다). 작업장은 습격 대상이 아니다. rng를 쓰지 않는다.
        /// 공간마다 따로 내림하므로 창고 3 + 매대 3은 0개가 털린다(합쳐 6이었다면 1개). 리포트에는 두 공간 손실이 품목별로 합쳐 들어간다.
        /// 발동 여부(P_raid)는 호출자(<see cref="PostExpedition"/>의 결과)가 정한다. 용량이 60%로 줄면서 생긴 과적은 창고 정리(§5.7-2)로 푼다.
        /// </summary>
        public RaidLoss Raid()
        {
            lootBuilder.Clear();
            for (int i = 0; i < warehouse.Length; i++)
            {
                int loss = (int)Math.Floor(warehouse[i] * p.RaidLossRate);
                int counterLoss = (int)Math.Floor(counter[i] * p.RaidLossRate);
                if (loss + counterLoss <= 0) continue;
                warehouse[i] -= loss;
                counter[i] -= counterLoss;
                lootBuilder.Add((ItemId)i, loss + counterLoss);
            }

            bool newlyDamaged = !WarehouseDamaged;
            WarehouseDamaged = true;
            return new RaidLoss(lootBuilder.Build(), newlyDamaged);
        }

        /// <summary>수리 가능 여부. 손상이 없으면 NothingToRepair, 골드가 모자라면 NotEnoughGold(§5.9-2: 눌러도 작동하지 않음).</summary>
        public DomainError CanRepair()
        {
            if (!WarehouseDamaged) return DomainError.NothingToRepair;
            if (RepairCost > Gold) return DomainError.NotEnoughGold;
            return DomainError.None;
        }

        /// <summary>
        /// 수리비를 내고 파손을 **즉시** 해제한다(§5.9-2 — 옛 '다음 날 아침 복구 예약'은 폐기). 낸 금액을 돌려준다.
        /// [닫기](보류)는 이 메서드를 부르지 않는 것으로 표현하므로 별도 상태가 없다.
        /// </summary>
        public long Repair()
        {
            DomainErrors.ThrowIfError(CanRepair(), nameof(Repair));

            long cost = RepairCost;
            Gold -= cost;
            WarehouseDamaged = false;
            return cost;
        }

        // ── R&D (R&D 기획서 v1.0) ────────────────────────────────

        /// <summary>
        /// 연구비로 창고의 마석을 영구 소멸시킨다(통화는 움직이지 않는다). 가진 것보다 많이 쓰거나 0 이하면 예외 —
        /// 부족 여부는 호출자(<see cref="EconomySimulation.CanResearch"/>)가 먼저 거른다.
        /// </summary>
        public void SpendManaStone(int count)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count > warehouse[(int)ItemId.ManaStone])
                throw new InvalidOperationException($"창고 마석 {warehouse[(int)ItemId.ManaStone]}개보다 많이 쓸 수 없다({count}개).");
            warehouse[(int)ItemId.ManaStone] -= count;
        }

        /// <summary>
        /// R&amp;D 확장 결과를 용량에 반영한다. 파생값(유효 창고 용량·남은 매대/작업장 자리)은 읽을 때 계산하므로 손상 중에도 즉시 맞는다
        /// (창고 손상 중 60% 재계산, 공방 잔여 횟수 즉시 증가 — R&amp;D 기획서 §5-3, §5-4).
        /// </summary>
        public void ApplyResearchCapacities(int warehouseCapacity, int counterCapacity, int craftCapacity, int warehouseLevel)
        {
            if (warehouseCapacity < 0) throw new ArgumentOutOfRangeException(nameof(warehouseCapacity));
            if (counterCapacity < 0) throw new ArgumentOutOfRangeException(nameof(counterCapacity));
            if (craftCapacity < 0) throw new ArgumentOutOfRangeException(nameof(craftCapacity));
            if (warehouseLevel < 1) throw new ArgumentOutOfRangeException(nameof(warehouseLevel));
            WarehouseBaseCapacity = warehouseCapacity;
            CounterCapacity = counterCapacity;
            CraftCapacity = craftCapacity;
            WarehouseLevel = warehouseLevel;
        }

        // ── 유지비 / 골드 ────────────────────────────────────────

        /// <summary>★ Formula §5.7-3: 유지비 청구액 = MaintBase + 창고 용량 · MaintPerSlot (기본 둘 다 0 = 비활성). 내림 계약을 지킨다.</summary>
        public long UpkeepDue => (long)Math.Floor((double)p.MaintBase + (double)WarehouseBaseCapacity * p.MaintPerSlot);

        /// <summary>유지비를 가진 골드 한도까지 낸다(§5.7-3: 소지금이 부족하면 가진 만큼만, Gold가 음수가 되지 않는다). 못 낸 몫은 unpaid로만 남긴다(빚은 없다).</summary>
        public (long paid, long unpaid) PayUpkeep()
        {
            long due = UpkeepDue;
            long paid = Math.Min(Gold, due);
            Gold -= paid;
            return (paid, due - paid);
        }

        /// <summary>수입(판매 대금 등). 음수는 넣을 수 없다.</summary>
        public void Earn(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "음수는 넣을 수 없다.");
            Gold += amount;
        }

        /// <summary>선물 거래의 증거금·잔금·수수료 지출. 가진 골드보다 많이 쓸 수 없다(검사는 호출자가 먼저 한다).</summary>
        internal void Spend(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "음수는 쓸 수 없다.");
            if (amount > Gold) throw new InvalidOperationException($"소지금 {Gold}G보다 많이 쓸 수 없다({amount}G).");
            Gold -= amount;
        }

        /// <summary>선물 거래(리버스) 인도: 완제품을 창고에서 먼저, 모자라면 매대에서 뺀다. 합계가 모자라면 예외(호출자가 먼저 확인한다).</summary>
        internal void RemoveForDelivery(ItemId product, int quantity)
        {
            if (!ItemIds.IsProduct(product)) throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            int i = (int)product;
            if ((long)warehouse[i] + counter[i] < quantity)
                throw new InvalidOperationException($"{product} 재고(창고 {warehouse[i]} + 매대 {counter[i]})가 {quantity}개에 모자란다.");
            int fromWarehouse = Math.Min(quantity, warehouse[i]);
            warehouse[i] -= fromWarehouse;
            counter[i] -= quantity - fromWarehouse;
        }

        // ── 복원 훅 ──────────────────────────────────────────────

        /// <summary>창고에 재고를 직접 넣는다(시작 재고·세이브 복원·테스트 준비용). 골드는 움직이지 않는다.</summary>
        public void AddToWarehouse(ItemId item, int quantity)
        {
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            warehouse[(int)item] += quantity;
        }

        static int Sum(int[] values)
        {
            int total = 0;
            for (int i = 0; i < values.Length; i++) total += values[i];
            return total;
        }
    }
}
