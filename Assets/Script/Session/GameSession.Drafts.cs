using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    // 매입·제작·진열 초안. 슬라이더는 확정 전까지 도메인을 건드리지 않고, Confirm이 전부 아니면 전무로 반영한다.
    // 초안 값은 언제나 "지금 그 줄에서 허락되는 최대값" 이하로 붙잡아 둔다 — 그래서 슬라이더를 어디로 끌어도
    // 총 비용이 골드를, 총 매입 수량이 창고 빈 자리를, 총 투입이 작업장 빈 자리를, 총 진열이 매대 용량을 넘지 않는다(Confirm의 검증은 그래도 다시 한다).
    public sealed partial class GameSession
    {
        readonly int[] buyDraft = new int[ItemIds.Count];     // ItemId가 인덱스. 재료만 쓴다.
        readonly int[] craftDraft = new int[ItemIds.Count];   // ItemId가 인덱스. 재료만 쓴다(작업장에 넣을 수량).
        readonly int[] displayDraft = new int[ItemIds.Count]; // ItemId가 인덱스. 완제품만 쓴다.

        // 선물 초안(품목별). 0은 "아직 안 골랐다"라서 읽을 때 기본값(최소 배율·최소 만기)으로 본다. 배율·만기는 날이 바뀌어도 남고 수량만 매일 0에서 시작한다.
        readonly int[] futuresLeverageDraft = new int[ItemIds.Count];
        readonly int[] futuresTermDraft = new int[ItemIds.Count];
        readonly int[] futuresQuantityDraft = new int[ItemIds.Count];

        // ── 매입 초안 ────────────────────────────────────────────

        /// <summary>재료의 매입 수량을 정한다(ShopOps). 0..Max로 붙잡는다. 음수는 InvalidQuantity, 재료가 아니면 NotAMaterial.</summary>
        public CommandResult SetBuy(ItemId material, int quantity)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(material) || !ItemIds.IsMaterial(material)) return CommandResult.Fail(DomainError.NotAMaterial);
            if (quantity < 0) return CommandResult.Fail(DomainError.InvalidQuantity);

            buyDraft[(int)material] = Math.Min(quantity, BuyMax(material));
            return Succeed();
        }

        /// <summary>
        /// 이 재료를 살 수 있는 만큼 채운다: min(오늘 시장 잔여 물량, 다른 줄의 비용을 빼고 남은 골드로 살 수 있는 수량,
        /// 다른 줄의 수량을 빼고 남은 창고 빈 자리). 매입은 전부 창고로 들어오므로 창고 빈 자리를 넘지 못한다.
        /// </summary>
        public CommandResult SetBuyMax(ItemId material)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(material) || !ItemIds.IsMaterial(material)) return CommandResult.Fail(DomainError.NotAMaterial);

            buyDraft[(int)material] = BuyMax(material);
            return Succeed();
        }

        /// <summary>매입 초안을 모두 0으로.</summary>
        public CommandResult ClearBuy()
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            Array.Clear(buyDraft, 0, buyDraft.Length);
            return Succeed();
        }

        /// <summary>
        /// 매입 초안을 한 번에 산다. 먼저 전체를 검증하고(총비용 ≤ 골드, 줄마다 ≤ 시장 잔여 물량) 하나라도 어긋나면 아무것도 사지 않는다.
        /// 성공하면 재료 순서(<see cref="ItemIds.Materials"/>)로 적용하고 초안을 0으로 되돌린다. 산 재료는 전부 창고로 간다.
        /// </summary>
        public CommandResult ConfirmBuy()
        {
            var check = ValidateBuyDraft();
            if (!check.Ok) return check;

            var boughtLines = new List<ItemAmount>();
            long spent = 0;
            foreach (var material in ItemIds.Materials)
            {
                int quantity = buyDraft[(int)material];
                if (quantity <= 0) continue;

                // ★ 평균 단가(가중 평균): 사기 전 보유량(창고 + 작업장)에 오늘 산 만큼을 섞는다. 경제에는 영향을 주지 않는 장부다.
                int held = sim.Shop.WarehouseOf(material) + sim.Shop.WorkshopOf(material);
                int price = PriceOf(material);
                long cost = sim.Buy(material, quantity);
                purchaseCostByMaterial[(int)material] += cost;
                purchaseQuantityByMaterial[(int)material] += quantity;
                boughtLines.Add(new ItemAmount(material, quantity));
                spent += cost;
                averageCost[(int)material] = held + quantity > 0
                    ? (averageCost[(int)material] * held + (double)price * quantity) / (held + quantity)
                    : 0;
            }

            Array.Clear(buyDraft, 0, buyDraft.Length);
            ClampDrafts();
            Emit(PlayActionKind.Buy, boughtLines.AsReadOnly(), cost: spent);
            return Succeed();
        }

        int PriceOf(ItemId item) => Math.Max(1, sim.CurrentQuote[item].Price);

        int BuyMax(ItemId material)
        {
            long otherCost = 0;
            foreach (var other in ItemIds.Materials)
                if (other != material) otherCost += (long)buyDraft[(int)other] * PriceOf(other);

            int otherUnits = 0;
            foreach (var other in ItemIds.Materials)
                if (other != material) otherUnits += buyDraft[(int)other];

            long affordable = Math.Max(0L, (sim.Shop.Gold - otherCost) / PriceOf(material));
            int bySpace = Math.Max(0, FreeWarehouseSpace() - otherUnits);
            return (int)Math.Min(Math.Min(sim.RemainingMarketSupplyOf(material), affordable), bySpace);
        }

        int FreeWarehouseSpace() => Math.Max(0, sim.Shop.EffectiveWarehouseCapacity - sim.Shop.WarehouseUsed);

        CommandResult ValidateBuyDraft()
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);

            bool any = false;
            long total = 0;
            long totalUnits = 0;
            foreach (var material in ItemIds.Materials)
            {
                int quantity = buyDraft[(int)material];
                if (quantity == 0) continue;
                any = true;

                if (quantity > sim.RemainingMarketSupplyOf(material)) return CommandResult.Fail(DomainError.MarketSupplyExceeded);
                // 줄 하나씩의 골드·창고 검사는 여기서 하지 않는다 — 합계를 아래에서 본다.
                var error = sim.CanBuy(material, quantity);
                if (error != DomainError.None && error != DomainError.NotEnoughGold && error != DomainError.WouldOverflow)
                    return CommandResult.Fail(error);
                total += (long)quantity * PriceOf(material);
                totalUnits += quantity;
            }

            if (!any) return CommandResult.Fail(DomainError.InvalidQuantity);
            if (total > sim.Shop.Gold) return CommandResult.Fail(DomainError.NotEnoughGold);
            if (totalUnits > FreeWarehouseSpace()) return CommandResult.Fail(DomainError.WouldOverflow);
            return CommandResult.Success;
        }

        // ── 제작(작업장 투입) 초안 ───────────────────────────────

        /// <summary>
        /// 재료의 작업장 투입 수량을 정한다(ShopOps). 레시피 투입 수량의 배수로 내림해서 0..Max로 붙잡는다.
        /// 음수는 InvalidQuantity, 재료가 아니면 NotAMaterial.
        /// </summary>
        public CommandResult SetCraft(ItemId material, int quantity)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(material) || !ItemIds.IsMaterial(material)) return CommandResult.Fail(DomainError.NotAMaterial);
            if (quantity < 0) return CommandResult.Fail(DomainError.InvalidQuantity);

            craftDraft[(int)material] = Math.Min(RoundDown(quantity, InputCountOf(material)), CraftMax(material));
            return Succeed();
        }

        /// <summary>이 재료를 넣을 수 있는 만큼 채운다(<see cref="CraftMax"/>).</summary>
        public CommandResult SetCraftMax(ItemId material)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(material) || !ItemIds.IsMaterial(material)) return CommandResult.Fail(DomainError.NotAMaterial);

            craftDraft[(int)material] = CraftMax(material);
            return Succeed();
        }

        /// <summary>제작 초안을 모두 0으로.</summary>
        public CommandResult ClearCraft()
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            Array.Clear(craftDraft, 0, craftDraft.Length);
            return Succeed();
        }

        /// <summary>
        /// 제작 초안을 한 번에 작업장에 넣는다. 먼저 전체를 검증하고(하나라도 > 0, 줄마다 ≤ 창고 재고, 합계 ≤ 작업장 빈 자리)
        /// 어긋나면 아무것도 옮기지 않는다. 성공하면 재료 순서로 투입하고 초안을 0으로 되돌린다.
        /// 투입은 되돌릴 수 없다 — 영업 개시 때 제작되고 남는 재료만 창고로 돌아온다.
        /// </summary>
        public CommandResult ConfirmCraft()
        {
            var check = ValidateCraftDraft();
            if (!check.Ok) return check;

            var craftLines = new List<ItemAmount>();
            foreach (var material in ItemIds.Materials)
            {
                int quantity = craftDraft[(int)material];
                if (quantity <= 0) continue;
                sim.LoadWorkshop(material, quantity / InputCountOf(material)); // 초안은 재료 개수, 작업장은 가공 횟수
                craftLines.Add(new ItemAmount(material, quantity)); // 기록은 재료 개수 단위
            }

            Array.Clear(craftDraft, 0, craftDraft.Length);
            ClampDrafts();
            Emit(PlayActionKind.Craft, craftLines.AsReadOnly());
            return Succeed();
        }

        // ★ CraftMax(재료 개수) = 투입 수 × max(0, min(창고 재고 / 투입 수, 작업장 빈 자리 − 다른 줄의 가공 횟수 합)).
        // 작업장 자리는 가공 횟수 단위다. 레시피가 없는 재료는 0.
        int CraftMax(ItemId material)
        {
            if (!sim.Recipes.HasRecipeFor(material)) return 0;

            int others = 0;
            foreach (var other in ItemIds.Materials)
                if (other != material) others += craftDraft[(int)other] / InputCountOf(other);

            int input = InputCountOf(material);
            int batches = Math.Min(sim.Shop.WarehouseOf(material) / input, sim.Shop.FreeWorkshopSpace - others);
            return Math.Max(0, batches) * input;
        }

        int InputCountOf(ItemId material) => sim.Recipes.HasRecipeFor(material) ? sim.Recipes.InputCountOf(material) : 1;

        static int RoundDown(int x, int n) => x - x % n;

        CommandResult ValidateCraftDraft()
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);

            bool any = false;
            long total = 0; // 가공 횟수의 합
            foreach (var material in ItemIds.Materials)
            {
                int quantity = craftDraft[(int)material];
                if (quantity == 0) continue;
                any = true;
                total += quantity / InputCountOf(material);
            }
            if (!any) return CommandResult.Fail(DomainError.InvalidQuantity);

            foreach (var material in ItemIds.Materials)
                if (craftDraft[(int)material] > sim.Shop.WarehouseOf(material)) return CommandResult.Fail(DomainError.NotEnoughStock);

            if (total > sim.Shop.FreeWorkshopSpace) return CommandResult.Fail(DomainError.WorkshopFull);
            return CommandResult.Success;
        }

        // ── 진열 초안 ────────────────────────────────────────────

        /// <summary>완제품의 진열 목표를 정한다(ShopOps, Settlement). 0..Max로 붙잡는다. 음수는 InvalidQuantity, 완제품이 아니면 NotAProduct.</summary>
        public CommandResult SetDisplay(ItemId product, int target)
        {
            if (!InDisplayPhase) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(product) || !ItemIds.IsProduct(product)) return CommandResult.Fail(DomainError.NotAProduct);
            if (target < 0) return CommandResult.Fail(DomainError.InvalidQuantity);

            displayDraft[(int)product] = Math.Min(target, DisplayMax(product));
            return Succeed();
        }

        /// <summary>
        /// 매대 슬라이더 전용: 진열 목표를 정하는 즉시 창고와 매대에 반영한다(ShopOps, Settlement). 확정 단계가 없다.
        /// 목표는 [<see cref="DisplayMin"/>, <see cref="DisplayMax"/>]로 붙잡는다 — 줄여서 창고로 돌릴 때는 창고 빈 자리를 넘지 못한다.
        /// 다른 줄의 진열은 건드리지 않는다. 음수는 InvalidQuantity, 완제품이 아니면 NotAProduct.
        /// </summary>
        public CommandResult SetCounterNow(ItemId product, int target)
        {
            if (!InDisplayPhase) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(product) || !ItemIds.IsProduct(product)) return CommandResult.Fail(DomainError.NotAProduct);
            if (target < 0) return CommandResult.Fail(DomainError.InvalidQuantity);

            ResetDisplayDraft(); // 다른 줄은 지금 매대 그대로
            displayDraft[(int)product] = Math.Max(DisplayMin(product), Math.Min(target, DisplayMax(product)));

            if (displayDraft[(int)product] != sim.Shop.CounterOf(product))
            {
                var error = ApplyDisplayDraft();
                if (error != DomainError.None)
                {
                    ResetDisplayDraft();
                    return CommandResult.Fail(error);
                }
            }
            ResetDisplayDraft();
            ClampDrafts();
            Emit(PlayActionKind.CounterNow, Lines(new ItemAmount(product, sim.Shop.CounterOf(product))));
            return Succeed();
        }

        // 지금 매대에서 줄일 수 있는 하한: 내린 만큼은 창고로 돌아오므로 창고 빈 자리를 넘겨 내릴 수 없다.
        int DisplayMin(ItemId product) => Math.Max(0, sim.Shop.CounterOf(product) - FreeWarehouseSpace());

        /// <summary>진열 목표를 채울 수 있는 만큼: min(지금 매대 + 창고 재고, 다른 줄이 쓰고 남은 매대 자리).</summary>
        public CommandResult SetDisplayMax(ItemId product)
        {
            if (!InDisplayPhase) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(product) || !ItemIds.IsProduct(product)) return CommandResult.Fail(DomainError.NotAProduct);

            displayDraft[(int)product] = DisplayMax(product);
            return Succeed();
        }

        /// <summary>진열 초안을 지금 매대 상태로 되돌린다(모든 목표 = 지금 진열 수량).</summary>
        public CommandResult ClearDisplay()
        {
            if (!InDisplayPhase) return CommandResult.Fail(DomainError.WrongStage);
            ResetDisplayDraft();
            return Succeed();
        }

        /// <summary>
        /// 진열 초안을 반영한다. 줄여서 창고로 돌리는 쪽을 먼저, 늘리는 쪽을 나중에 적용한다 — 매대가 가득 찬 상태에서
        /// 두 품목을 맞바꾸려면 이 순서여야 한다. 도메인 규칙과 같은 순서로 미리 시뮬레이션해 전부 통과할 때만 적용하고,
        /// 그래도 중간에 어긋나면 이미 옮긴 것을 되돌린다(상태가 반쯤 바뀐 채 남지 않는다).
        /// ★ 도메인은 창고에 여유가 있어야 줄일 수 있다(창고가 꽉 차 있으면 WouldOverflow) — 그때는 먼저 비워야 한다.
        /// </summary>
        public CommandResult ConfirmDisplay()
        {
            var check = ValidateDisplayDraft();
            if (!check.Ok) return check;

            var error = ApplyDisplayDraft();
            if (error != DomainError.None) return CommandResult.Fail(error);

            var targets = new List<ItemAmount>();
            foreach (var product in ItemIds.Products) targets.Add(new ItemAmount(product, sim.Shop.CounterOf(product)));

            ResetDisplayDraft();
            ClampDrafts();
            Emit(PlayActionKind.Display, targets.AsReadOnly());
            return Succeed();
        }

        // 진열 초안을 도메인에 반영한다(Succeed 없이). 중간에 어긋나면 이미 옮긴 것을 되돌리고 그 사유를 돌려준다.
        DomainError ApplyDisplayDraft()
        {
            var applied = new List<KeyValuePair<ItemId, int>>(); // (품목, 되돌릴 진열 수량)
            var error = DomainError.None;

            foreach (var product in ItemIds.Products)
            {
                if (displayDraft[(int)product] >= sim.Shop.CounterOf(product)) continue;
                error = ApplyCounter(product, applied);
                if (error != DomainError.None) break;
            }
            if (error == DomainError.None)
            {
                foreach (var product in ItemIds.Products)
                {
                    if (displayDraft[(int)product] <= sim.Shop.CounterOf(product)) continue;
                    error = ApplyCounter(product, applied);
                    if (error != DomainError.None) break;
                }
            }

            if (error != DomainError.None)
            {
                for (int k = applied.Count - 1; k >= 0; k--)
                {
                    var undo = sim.CanSetCounter(applied[k].Key, applied[k].Value);
                    if (undo != DomainError.None)
                        throw new InvalidOperationException($"진열 되돌리기 실패({applied[k].Key}): {undo}");
                    sim.SetCounter(applied[k].Key, applied[k].Value);
                }
            }
            return error;
        }

        // 진열 명령은 ShopOps와 Settlement에서 허용된다(매입·가공은 ShopOps만).
        bool InDisplayPhase => phase == GamePhase.ShopOps || phase == GamePhase.Settlement;

        DomainError ApplyCounter(ItemId product, List<KeyValuePair<ItemId, int>> applied)
        {
            int target = displayDraft[(int)product];
            var error = sim.CanSetCounter(product, target);
            if (error != DomainError.None) return error;

            applied.Add(new KeyValuePair<ItemId, int>(product, sim.Shop.CounterOf(product)));
            sim.SetCounter(product, target);
            return DomainError.None;
        }

        int DisplayMax(ItemId product)
        {
            int others = 0;
            foreach (var other in ItemIds.Products)
                if (other != product) others += displayDraft[(int)other];

            int byStock = sim.Shop.CounterOf(product) + sim.Shop.WarehouseOf(product);
            int bySpace = sim.Shop.CounterCapacity - others;
            return Math.Max(0, Math.Min(byStock, bySpace));
        }

        // 도메인의 CanSetCounter를 같은 순서(줄이기 먼저 → 늘리기)로 지역 복사본에서 돌려 본다.
        CommandResult ValidateDisplayDraft()
        {
            if (!InDisplayPhase) return CommandResult.Fail(DomainError.WrongStage);

            var shop = sim.Shop;
            int counterUsed = shop.CounterUsed;
            int warehouseUsed = shop.WarehouseUsed;
            int effectiveCapacity = shop.EffectiveWarehouseCapacity;
            var stock = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products) stock[(int)product] = shop.WarehouseOf(product);

            bool any = false;
            foreach (var product in ItemIds.Products)
            {
                int delta = displayDraft[(int)product] - shop.CounterOf(product);
                if (delta >= 0) continue;
                any = true;
                if (warehouseUsed - delta > effectiveCapacity) return CommandResult.Fail(DomainError.WouldOverflow);
                warehouseUsed -= delta;
                counterUsed += delta;
                stock[(int)product] -= delta;
            }
            foreach (var product in ItemIds.Products)
            {
                int delta = displayDraft[(int)product] - shop.CounterOf(product);
                if (delta <= 0) continue;
                any = true;
                if (counterUsed + delta > shop.CounterCapacity) return CommandResult.Fail(DomainError.CounterFull);
                if (delta > stock[(int)product]) return CommandResult.Fail(DomainError.NotEnoughStock);
                counterUsed += delta;
                warehouseUsed -= delta;
            }

            return any ? CommandResult.Success : CommandResult.Fail(DomainError.InvalidQuantity);
        }

        // ── 선물 초안 ────────────────────────────────────────────
        //
        // 초안 수량 정책: "쓰기 쪽에서 한 번, 읽기 쪽에서 한 번" 붙잡는다. Set*은 새 값을 QMax로 자르고, 배율·만기를 바꾸면 이미 있던 수량도 새 QMax로 줄인다.
        // 골드가 바뀌는 확정 명령(ClampDrafts)에서도 줄인다. 그래도 놓치는 경로(선물 선택, 시세 변화)가 있어서 읽을 때(보드·Confirm) 한 번 더 QMax로 자른다.
        // 그래서 보드가 보여 주는 수량 = Confirm이 실제로 쓰는 수량이다. 품목마다 따로 자르므로 8개 초안의 합이 골드를 넘을 수 있지만
        // 그건 보드의 CanConfirm / Confirm의 도메인 검증이 거른다(먼저 확정한 쪽이 골드를 쓰고, 나머지 초안은 다음 읽기에서 다시 줄어든다).

        /// <summary>선물 거래 8품목: 원재료 4종(Leverage) 다음 완제품 4종(Reverse).</summary>
        static readonly ItemId[] FuturesItems = BuildFuturesItems();

        static ItemId[] BuildFuturesItems()
        {
            var list = new List<ItemId>();
            foreach (var m in ShopCatalog.CraftMaterials) list.Add(m);
            foreach (var p in ItemIds.Products) list.Add(p);
            return list.ToArray();
        }

        static bool TryFuturesType(ItemId item, out FuturesType type)
        {
            type = FuturesType.Leverage;
            if (!IsKnownItem(item)) return false;
            if (ItemIds.IsProduct(item)) { type = FuturesType.Reverse; return true; }
            return ItemIds.IsMaterial(item) && item != ItemId.ManaStone;
        }

        CommandResult CheckFuturesDraftCommand(ItemId item, out FuturesType type)
        {
            type = FuturesType.Leverage;
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!TryFuturesType(item, out type)) return CommandResult.Fail(DomainError.FuturesInvalidItem);
            if (!sim.Research.IsFuturesUnlocked) return CommandResult.Fail(DomainError.FuturesLocked);
            return CommandResult.Success;
        }

        // 지금 유효한 초안 배율 × 10: 안 골랐으면 최소 배율, 고른 값은 [최소, 최대]로 붙잡는다.
        int FuturesLeverageOf(ItemId item)
        {
            int min = sim.FuturesMinLeverage10;
            int value = futuresLeverageDraft[(int)item];
            if (value <= 0) return min;
            return Math.Max(min, Math.Min(value, Math.Max(min, sim.FuturesMaxLeverage10)));
        }

        int FuturesTermOf(ItemId item)
        {
            int min = sim.Parameters.FuturesMinTerm;
            int value = futuresTermDraft[(int)item];
            if (value <= 0) return min;
            return Math.Max(min, Math.Min(value, sim.Parameters.FuturesMaxTerm));
        }

        int FuturesQMaxOf(ItemId item)
        {
            if (!TryFuturesType(item, out var type)) return 0;
            return sim.FuturesQMax(type, item, FuturesLeverageOf(item), FuturesTermOf(item));
        }

        // 지금 유효한 초안 수량(= QMax로 붙잡은 값).
        int FuturesQuantityOf(ItemId item) => Math.Max(0, Math.Min(futuresQuantityDraft[(int)item], FuturesQMaxOf(item)));

        void ClampFuturesDrafts()
        {
            foreach (var item in FuturesItems) futuresQuantityDraft[(int)item] = FuturesQuantityOf(item);
        }

        /// <summary>선물 초안의 배율 × 10을 정한다(ShopOps). [최소, 최대 배율]로 붙잡고, 이미 있던 수량은 새 QMax로 줄인다. 해금 전이면 FuturesLocked.</summary>
        public CommandResult SetFuturesLeverage(ItemId item, int leverage10)
        {
            var check = CheckFuturesDraftCommand(item, out _);
            if (!check.Ok) return check;

            int min = sim.FuturesMinLeverage10;
            futuresLeverageDraft[(int)item] = Math.Max(min, Math.Min(leverage10, Math.Max(min, sim.FuturesMaxLeverage10)));
            futuresQuantityDraft[(int)item] = FuturesQuantityOf(item);
            return Succeed();
        }

        /// <summary>선물 초안의 만기(일)를 정한다(ShopOps). [최소, 최대 만기]로 붙잡고, 이미 있던 수량은 새 QMax로 줄인다.</summary>
        public CommandResult SetFuturesTerm(ItemId item, int term)
        {
            var check = CheckFuturesDraftCommand(item, out _);
            if (!check.Ok) return check;

            futuresTermDraft[(int)item] = Math.Max(sim.Parameters.FuturesMinTerm, Math.Min(term, sim.Parameters.FuturesMaxTerm));
            futuresQuantityDraft[(int)item] = FuturesQuantityOf(item);
            return Succeed();
        }

        /// <summary>선물 초안의 수량을 정한다(ShopOps). 0..QMax로 붙잡는다. 음수는 InvalidQuantity.</summary>
        public CommandResult SetFuturesQuantity(ItemId item, int quantity)
        {
            var check = CheckFuturesDraftCommand(item, out _);
            if (!check.Ok) return check;
            if (quantity < 0) return CommandResult.Fail(DomainError.InvalidQuantity);

            futuresQuantityDraft[(int)item] = Math.Min(quantity, FuturesQMaxOf(item));
            return Succeed();
        }

        /// <summary>
        /// 이 품목의 선물 초안으로 계약한다(비가역, ShopOps). 도메인 검증(<c>CanOpenFutures</c>)이 곧 이 명령의 검증이다 —
        /// 수량은 읽는 시점의 QMax로 붙잡은 초안 수량이고, 0이면 InvalidQuantity다. 성공하면 그 품목의 수량 초안만 0으로 돌아가고(배율·만기는 유지)
        /// 골드가 줄었으니 다른 초안도 다시 붙잡는다.
        /// </summary>
        public CommandResult ConfirmFutures(ItemId item)
        {
            var check = CheckFuturesDraftCommand(item, out var type);
            if (!check.Ok) return check;

            int leverage10 = FuturesLeverageOf(item);
            int term = FuturesTermOf(item);
            int quantity = FuturesQuantityOf(item);

            var error = sim.CanOpenFutures(type, item, leverage10, term, quantity);
            if (error != DomainError.None) return CommandResult.Fail(error);

            sim.OpenFutures(type, item, leverage10, term, quantity);
            futuresQuantityDraft[(int)item] = 0;
            ClampDrafts();
            Emit(PlayActionKind.FuturesOpen, Lines(new ItemAmount(item, quantity)), leverage10: leverage10, term: term);
            return Succeed();
        }

        /// <summary>레버리지 상단 물량 부족 선택 가능 여부(ShopOps).</summary>
        public CommandResult CanChooseFuturesShortfall(int contractId, FuturesShortfallChoice choice)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!Enum.IsDefined(typeof(FuturesShortfallChoice), choice)) return CommandResult.Fail(DomainError.InvalidQuantity);
            return FromError(sim.CanChooseFuturesShortfall(contractId, choice));
        }

        /// <summary>
        /// 선택 대기 중인 레버리지 계약에 대해 일부 인도 / 연장을 고른다(ShopOps). 고르기 전에는 매입·제작·연구·영업 개시·새 계약이 FuturesChoicePending으로 막힌다.
        /// 일부 인도는 골드를 쓰므로 다른 초안도 다시 붙잡는다.
        /// </summary>
        public CommandResult ChooseFuturesShortfall(int contractId, FuturesShortfallChoice choice)
        {
            var check = CanChooseFuturesShortfall(contractId, choice);
            if (!check.Ok) return check;

            sim.ChooseFuturesShortfall(contractId, choice);
            ClampDrafts();
            Emit(PlayActionKind.FuturesChoice, contractId: contractId, choice: choice);
            return Succeed();
        }

        // ── 초안 관리 ────────────────────────────────────────────

        // 매입·제작은 0, 진열은 지금 매대 수량에서 다시 시작한다.
        void ResetDrafts()
        {
            Array.Clear(buyDraft, 0, buyDraft.Length);
            Array.Clear(craftDraft, 0, craftDraft.Length);
            Array.Clear(futuresQuantityDraft, 0, futuresQuantityDraft.Length); // 배율·만기는 남기고 수량만 0에서 다시 시작
            ResetDisplayDraft();
        }

        void ResetDisplayDraft()
        {
            Array.Clear(displayDraft, 0, displayDraft.Length);
            foreach (var product in ItemIds.Products) displayDraft[(int)product] = sim.Shop.CounterOf(product);
        }

        // 골드·창고 재고·매대 용량이 바뀐 뒤(비우기·수리·확정) 초안이 허락 범위를 넘지 않게 다시 붙잡는다.
        // 앞 줄이 우선이다: 재료 순서로 골드·창고 빈 자리·작업장 빈 자리를, 완제품 순서로 매대 자리를 나눠 준다.
        void ClampDrafts()
        {
            long gold = sim.Shop.Gold;
            int warehouseSpace = FreeWarehouseSpace();
            foreach (var material in ItemIds.Materials)
            {
                int price = PriceOf(material);
                int quantity = Math.Min(buyDraft[(int)material], sim.RemainingMarketSupplyOf(material));
                quantity = (int)Math.Min(quantity, Math.Max(0L, gold / price));
                quantity = Math.Min(quantity, warehouseSpace);
                buyDraft[(int)material] = quantity;
                gold -= (long)quantity * price;
                warehouseSpace -= quantity;
            }

            int workshopSpace = sim.Shop.FreeWorkshopSpace;
            foreach (var material in ItemIds.Materials)
            {
                int input = InputCountOf(material);
                int batches = Math.Min(craftDraft[(int)material], sim.Shop.WarehouseOf(material)) / input;
                batches = sim.Recipes.HasRecipeFor(material) ? Math.Max(0, Math.Min(batches, workshopSpace)) : 0;
                craftDraft[(int)material] = batches * input;
                workshopSpace -= batches;
            }

            ClampFuturesDrafts();

            int space = sim.Shop.CounterCapacity;
            foreach (var product in ItemIds.Products)
            {
                int target = Math.Min(displayDraft[(int)product], sim.Shop.CounterOf(product) + sim.Shop.WarehouseOf(product));
                target = Math.Max(0, Math.Min(target, space));
                displayDraft[(int)product] = target;
                space -= target;
            }
        }
    }
}
