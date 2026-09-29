using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>제작 정산(<see cref="PlayerShop.Craft"/>)의 결과.</summary>
    public readonly struct CraftResult
    {
        /// <summary>완제품별 제작 수량.</summary>
        public readonly ItemTally Crafted;
        /// <summary>그중 매대에 바로 놓인 몫.</summary>
        public readonly ItemTally PlacedOnCounter;
        /// <summary>그중 창고로 간 몫(매대가 찬 뒤 남은 것).</summary>
        public readonly ItemTally PlacedInWarehouse;
        /// <summary>제작 후 창고 과적. 0이 아니면 하루를 끝내기 전에 비워야 한다(§3.3).</summary>
        public readonly int OverflowAfter;

        public CraftResult(ItemTally crafted, ItemTally placedOnCounter, ItemTally placedInWarehouse, int overflowAfter)
        {
            Crafted = crafted;
            PlacedOnCounter = placedOnCounter;
            PlacedInWarehouse = placedInWarehouse;
            OverflowAfter = overflowAfter;
        }
    }

    /// <summary>
    /// 플레이어 상점(기획서 §3.3, §3.4, §4.3, 도메인_모델.md §3.9): 골드와 세 공간 — 창고(재료+완제품),
    /// 매대(완제품, 팔 물건), 작업장(재료, 제작 대기). 단계(Trading/Settlement) 검사와 일일 물량 상한(길드 할당)은
    /// 호출자(Session)의 몫이라 여기서 하지 않는다 — 이 클래스는 물건과 돈이 규칙에 맞게 오가는지만 지킨다.
    ///
    /// 모든 명령은 <c>CanXxx</c>(사유를 <see cref="DomainError"/>로) / <c>Xxx</c>(같은 조건에서 예외) 쌍이다.
    /// 밸런스 상수는 생성 시 받은 <see cref="SimulationParameters"/>에서 읽는다(손상 시 창고 용량이 상수에 의존하므로).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class PlayerShop
    {
        readonly SimulationParameters p;

        readonly int[] warehouse = new int[ItemIds.Count];
        readonly int[] counter = new int[ItemIds.Count];
        readonly int[] workshop = new int[ItemIds.Count];

        // 제작 정산은 매일 도는 경로라 누산기를 재사용한다(ItemTally.Builder와 같은 이유).
        readonly ItemTally.Builder craftedBuilder = new ItemTally.Builder();
        readonly ItemTally.Builder counterBuilder = new ItemTally.Builder();
        readonly ItemTally.Builder warehouseBuilder = new ItemTally.Builder();
        readonly ItemTally.Builder lootBuilder = new ItemTally.Builder();

        public long Gold { get; private set; }
        /// <summary>작업장 용량. 재료 단위로 센다(제작 결과물이 아니라 투입 재료가 차지한다).</summary>
        public int CraftCapacity { get; private set; }
        /// <summary>매대 용량. 진열 중인 완제품 총 수량의 상한이다.</summary>
        public int CounterCapacity { get; private set; }
        /// <summary>손상 전 창고 용량.</summary>
        public int WarehouseBaseCapacity { get; private set; }
        /// <summary>창고 확장 횟수 + 1(시작 1). 수리비가 여기에 비례한다.</summary>
        public int WarehouseLevel { get; private set; } = 1;
        public bool WarehouseDamaged { get; private set; }
        /// <summary>수리비를 이미 냈고 다음 날 아침에 복구될 예정이다.</summary>
        public bool RepairScheduled { get; private set; }

        public PlayerShop(SimulationParameters parameters)
            : this(parameters, parameters.InitialPlayerGold, parameters.InitialCraftCapacity,
                   parameters.InitialCounterCapacity, parameters.InitialWarehouseCapacity)
        {
        }

        /// <summary>테스트·세이브 복원용.</summary>
        public PlayerShop(SimulationParameters parameters, long gold, int craftCapacity, int counterCapacity, int warehouseBaseCapacity)
        {
            p = parameters ?? throw new ArgumentNullException(nameof(parameters));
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

        /// <summary>★ Formula: 유효 창고 용량 = 손상 ? floor(base · DamagedWarehouseRate) : base (기획서: 60%).</summary>
        public int EffectiveWarehouseCapacity =>
            WarehouseDamaged ? (int)Math.Floor(WarehouseBaseCapacity * p.DamagedWarehouseRate) : WarehouseBaseCapacity;

        /// <summary>창고에 든 총 수량(재료 + 완제품).</summary>
        public int WarehouseUsed => Sum(warehouse);
        public int Overflow => Math.Max(0, WarehouseUsed - EffectiveWarehouseCapacity);

        public int CounterUsed => Sum(counter);
        public int WorkshopUsed => Sum(workshop);
        public int FreeCounterSpace => Math.Max(0, CounterCapacity - CounterUsed);
        public int FreeWorkshopSpace => Math.Max(0, CraftCapacity - WorkshopUsed);

        public int WarehouseOf(ItemId item) => warehouse[(int)item];
        public int CounterOf(ItemId product) => counter[(int)product];
        public int WorkshopOf(ItemId material) => workshop[(int)material];

        /// <summary>수리비 = BaseRepairFee · WarehouseLevel (기획서: 200 × 등급).</summary>
        public long RepairCost => p.BaseRepairFee * WarehouseLevel;

        // ── 재료 매입 ────────────────────────────────────────────

        /// <summary>
        /// 재료 매입 가능 여부. 길드 할당 잔여량(QuotaExceeded)과 단계(WrongStage)는 호출자가 이미 확인했다고 본다.
        /// 창고 과적은 매입을 막지 않는다 — 영업 개시 전에 비우면 된다(§3.3).
        /// </summary>
        public DomainError CanBuy(ItemId material, int quantity, int unitPrice)
        {
            if (quantity <= 0 || unitPrice < 1) return DomainError.InvalidQuantity;
            if (!ItemIds.IsMaterial(material)) return DomainError.NotAMaterial;
            if ((long)quantity * unitPrice > Gold) return DomainError.NotEnoughGold;
            return DomainError.None;
        }

        /// <summary>
        /// 매입: 작업장 빈 자리(<see cref="FreeWorkshopSpace"/>)가 먼저 차고 나머지는 창고로 간다.
        /// 쓴 금액을 돌려준다.
        /// </summary>
        public long Buy(ItemId material, int quantity, int unitPrice)
        {
            DomainErrors.ThrowIfError(CanBuy(material, quantity, unitPrice), nameof(Buy));

            long cost = (long)quantity * unitPrice;
            int toWorkshop = Math.Min(quantity, FreeWorkshopSpace);
            workshop[(int)material] += toWorkshop;
            warehouse[(int)material] += quantity - toWorkshop;
            Gold -= cost;
            return cost;
        }

        // ── 매대 ─────────────────────────────────────────────────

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

        /// <summary>매대에서 팔린다. 받은 금액을 돌려주고 골드에 더한다. 모험가 구매(<see cref="AdventurerPurchasing"/>)가 부른다.</summary>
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

        // ── 창고 비우기 / 확장 (§4.3-3) ──────────────────────────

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

        /// <summary>
        /// ★ Formula: 확장 비용 = 곡선 비용(현재 용량, amount). 창고에 과적이 있는 동안의 창고 확장만
        /// EmergencyExpansionMultiplier(1.5)배(올림)다(§4.3-3, TODO(design)). Expand에 넘길 cost를 이 값으로 만든다.
        /// </summary>
        public long QuoteExpansion(ExpansionCostTable table, ExpansionZone zone, int amount)
        {
            long cost = table.CostOf(zone, CapacityOf(zone), amount);
            if (zone == ExpansionZone.Warehouse && Overflow > 0)
                cost = (long)Math.Ceiling(cost * p.EmergencyExpansionMultiplier);
            return cost;
        }

        public int CapacityOf(ExpansionZone zone)
        {
            switch (zone)
            {
                case ExpansionZone.Warehouse: return WarehouseBaseCapacity;
                case ExpansionZone.Counter: return CounterCapacity;
                case ExpansionZone.Workshop: return CraftCapacity;
                default: throw new ArgumentOutOfRangeException(nameof(zone), zone, null);
            }
        }

        public DomainError CanExpand(ExpansionZone zone, int amount, long cost)
        {
            if (amount <= 0 || cost < 0) return DomainError.InvalidQuantity;
            if (cost > Gold) return DomainError.NotEnoughGold;
            return DomainError.None;
        }

        /// <summary>구역 용량을 amount만큼 늘리고 cost를 낸다. 창고 확장은 <see cref="WarehouseLevel"/>도 1 올린다.</summary>
        public void Expand(ExpansionZone zone, int amount, long cost)
        {
            DomainErrors.ThrowIfError(CanExpand(zone, amount, cost), nameof(Expand));

            switch (zone)
            {
                case ExpansionZone.Warehouse:
                    WarehouseBaseCapacity += amount;
                    WarehouseLevel++;
                    break;
                case ExpansionZone.Counter:
                    CounterCapacity += amount;
                    break;
                case ExpansionZone.Workshop:
                    CraftCapacity += amount;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(zone), zone, null);
            }
            Gold -= cost;
        }

        // ── 제작 정산 (Q9, Q14) ──────────────────────────────────

        /// <summary>
        /// 정산 때의 제작. 순서:
        /// ① 작업장 빈 자리만큼 창고의 재료를 자동으로 끌어온다(<see cref="ItemIds.Materials"/> 순서, Q14 기본값);
        /// ② 재료별 ★ products = floor(units / InputCount), 나머지 재료는 창고로 돌아간다;
        /// ③ 완제품은 매대 빈 자리부터 채우고 남은 것은 창고로 간다(과적 허용 — 하루 종료 전에 비운다).
        /// </summary>
        public CraftResult Craft(RecipeBook recipes)
        {
            if (recipes == null) throw new ArgumentNullException(nameof(recipes));

            // ① 자동 투입. 이미 작업장에 든 재료는 그대로 두고 남는 자리만 채운다.
            foreach (var material in ItemIds.Materials)
            {
                int pull = Math.Min(warehouse[(int)material], FreeWorkshopSpace);
                if (pull <= 0) continue;
                warehouse[(int)material] -= pull;
                workshop[(int)material] += pull;
            }

            craftedBuilder.Clear();
            counterBuilder.Clear();
            warehouseBuilder.Clear();

            foreach (var material in ItemIds.Materials)
            {
                if (!recipes.HasRecipeFor(material)) continue;

                var recipe = recipes.OfMaterial(material);
                int units = workshop[(int)material];
                int products = units / recipe.InputCount;
                workshop[(int)material] = 0;
                warehouse[(int)material] += units - products * recipe.InputCount; // ② 나머지는 창고로

                if (products <= 0) continue;

                // ③ 매대 우선. 매대 용량은 전 품목 합계라 만들 때마다 남은 자리를 다시 본다.
                int toCounter = Math.Min(products, FreeCounterSpace);
                counter[(int)recipe.Product] += toCounter;
                warehouse[(int)recipe.Product] += products - toCounter;

                craftedBuilder.Add(recipe.Product, products);
                counterBuilder.Add(recipe.Product, toCounter);
                warehouseBuilder.Add(recipe.Product, products - toCounter);
            }

            return new CraftResult(craftedBuilder.Build(), counterBuilder.Build(), warehouseBuilder.Build(), Overflow);
        }

        // ── 습격 / 수리 (§4.3-2, §5.1-2) ─────────────────────────

        /// <summary>
        /// ★ Formula: 습격 — 창고의 각 품목이 floor(재고 · RaidLossRate)(기획서: 30%)만큼 털리고, 아직 손상 전이면
        /// 손상된다(이미 손상이면 겹치지 않는다). 매대·작업장은 습격 대상이 아니다(Q12). rng를 쓰지 않는다.
        /// 창고 용량이 60%로 줄면서 생긴 과적은 다음 날 영업 개시 전에 비워야 한다.
        /// </summary>
        public RaidLoss Raid()
        {
            lootBuilder.Clear();
            for (int i = 0; i < warehouse.Length; i++)
            {
                int loss = (int)Math.Floor(warehouse[i] * p.RaidLossRate);
                if (loss <= 0) continue;
                warehouse[i] -= loss;
                lootBuilder.Add((ItemId)i, loss);
            }

            bool newlyDamaged = !WarehouseDamaged;
            WarehouseDamaged = true;
            return new RaidLoss(lootBuilder.Build(), newlyDamaged);
        }

        public DomainError CanScheduleRepair()
        {
            if (!WarehouseDamaged) return DomainError.NothingToRepair;
            if (RepairScheduled) return DomainError.AlreadyScheduled;
            if (RepairCost > Gold) return DomainError.NotEnoughGold;
            return DomainError.None;
        }

        /// <summary>수리비를 지금 내고 다음 날 아침 복구를 예약한다. 낸 금액을 돌려준다.</summary>
        public long ScheduleRepair()
        {
            DomainErrors.ThrowIfError(CanScheduleRepair(), nameof(ScheduleRepair));

            long cost = RepairCost;
            Gold -= cost;
            RepairScheduled = true;
            return cost;
        }

        /// <summary>날이 바뀔 때 예약된 수리를 반영한다. 반영했으면 true.</summary>
        public bool ApplyScheduledRepair()
        {
            if (!RepairScheduled) return false;
            WarehouseDamaged = false;
            RepairScheduled = false;
            return true;
        }

        // ── 유지비 / 골드 ────────────────────────────────────────

        /// <summary>정산 때의 유지비(싱크) 청구액. ★ Formula: floor(BaseUpkeep + WarehouseBaseCapacity · UpkeepPerSlot) (TODO(design), Q4).</summary>
        public long UpkeepDue => (long)Math.Floor(p.BaseUpkeep + WarehouseBaseCapacity * p.UpkeepPerSlot);

        /// <summary>유지비를 가진 골드 한도까지 낸다. 못 낸 몫은 unpaid로만 남긴다(아직 빚은 없다).</summary>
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

        public DomainError CanSpend(long amount)
        {
            if (amount < 0) return DomainError.InvalidQuantity;
            if (amount > Gold) return DomainError.NotEnoughGold;
            return DomainError.None;
        }

        /// <summary>연구비 같은 싱크로 골드를 낸다.</summary>
        public void Spend(long amount)
        {
            DomainErrors.ThrowIfError(CanSpend(amount), nameof(Spend));
            Gold -= amount;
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
