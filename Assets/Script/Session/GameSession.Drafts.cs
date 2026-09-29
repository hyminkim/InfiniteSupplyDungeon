using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    // 매입·진열 초안. 슬라이더는 확정 전까지 도메인을 건드리지 않고, Confirm이 전부 아니면 전무로 반영한다.
    // 초안 값은 언제나 "지금 그 줄에서 허락되는 최대값" 이하로 붙잡아 둔다 — 그래서 슬라이더를 어디로 끌어도
    // 총 비용이 골드를, 총 진열이 매대 용량을 넘지 않는다(Confirm의 검증은 그래도 다시 한다).
    public sealed partial class GameSession
    {
        readonly int[] buyDraft = new int[ItemIds.Count];     // ItemId가 인덱스. 재료만 쓴다.
        readonly int[] displayDraft = new int[ItemIds.Count]; // ItemId가 인덱스. 완제품만 쓴다.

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
        /// 이 재료를 살 수 있는 만큼 채운다: min(오늘 할당 잔여, 다른 줄의 비용을 빼고 남은 골드로 살 수 있는 수량).
        /// 창고 여유는 보지 않는다 — 과적은 매입을 막지 않는다(영업 개시 전에 비우면 된다).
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
        /// 매입 초안을 한 번에 산다. 먼저 전체를 검증하고(총비용 ≤ 골드, 줄마다 ≤ 할당 잔여) 하나라도 어긋나면 아무것도 사지 않는다.
        /// 성공하면 재료 순서(<see cref="ItemIds.Materials"/>)로 적용하고 초안을 0으로 되돌린다.
        /// ★ Domain은 작업장 빈 자리부터 채우므로 줄의 적용 순서가 재료별 작업장/창고 배분을 바꾼다 — 순서가 중요하면 한 줄씩 확정하라.
        /// </summary>
        public CommandResult ConfirmBuy()
        {
            var check = ValidateBuyDraft();
            if (!check.Ok) return check;

            foreach (var material in ItemIds.Materials)
            {
                int quantity = buyDraft[(int)material];
                if (quantity > 0) purchaseCostToday += sim.Buy(material, quantity);
            }

            Array.Clear(buyDraft, 0, buyDraft.Length);
            ClampDrafts();
            return Succeed();
        }

        int PriceOf(ItemId item) => Math.Max(1, sim.CurrentQuote[item].Price);

        int BuyMax(ItemId material)
        {
            long otherCost = 0;
            foreach (var other in ItemIds.Materials)
                if (other != material) otherCost += (long)buyDraft[(int)other] * PriceOf(other);

            long affordable = Math.Max(0L, (sim.Shop.Gold - otherCost) / PriceOf(material));
            return (int)Math.Min(sim.RemainingQuotaOf(material), affordable);
        }

        CommandResult ValidateBuyDraft()
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);

            bool any = false;
            long total = 0;
            foreach (var material in ItemIds.Materials)
            {
                int quantity = buyDraft[(int)material];
                if (quantity == 0) continue;
                any = true;

                if (quantity > sim.RemainingQuotaOf(material)) return CommandResult.Fail(DomainError.QuotaExceeded);
                // 줄 하나씩의 골드 검사는 여기서 하지 않는다 — 합계를 아래에서 본다.
                var error = sim.CanBuy(material, quantity);
                if (error != DomainError.None && error != DomainError.NotEnoughGold) return CommandResult.Fail(error);
                total += (long)quantity * PriceOf(material);
            }

            if (!any) return CommandResult.Fail(DomainError.InvalidQuantity);
            if (total > sim.Shop.Gold) return CommandResult.Fail(DomainError.NotEnoughGold);
            return CommandResult.Success;
        }

        // ── 진열 초안 ────────────────────────────────────────────

        /// <summary>완제품의 진열 목표를 정한다(ShopOps). 0..Max로 붙잡는다. 음수는 InvalidQuantity, 완제품이 아니면 NotAProduct.</summary>
        public CommandResult SetDisplay(ItemId product, int target)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(product) || !ItemIds.IsProduct(product)) return CommandResult.Fail(DomainError.NotAProduct);
            if (target < 0) return CommandResult.Fail(DomainError.InvalidQuantity);

            displayDraft[(int)product] = Math.Min(target, DisplayMax(product));
            return Succeed();
        }

        /// <summary>진열 목표를 채울 수 있는 만큼: min(지금 매대 + 창고 재고, 다른 줄이 쓰고 남은 매대 자리).</summary>
        public CommandResult SetDisplayMax(ItemId product)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(product) || !ItemIds.IsProduct(product)) return CommandResult.Fail(DomainError.NotAProduct);

            displayDraft[(int)product] = DisplayMax(product);
            return Succeed();
        }

        /// <summary>진열 초안을 지금 매대 상태로 되돌린다(모든 목표 = 지금 진열 수량).</summary>
        public CommandResult ClearDisplay()
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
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
                for (int i = applied.Count - 1; i >= 0; i--)
                {
                    var undo = sim.CanSetCounter(applied[i].Key, applied[i].Value);
                    if (undo != DomainError.None)
                        throw new InvalidOperationException($"진열 되돌리기 실패({applied[i].Key}): {undo}");
                    sim.SetCounter(applied[i].Key, applied[i].Value);
                }
                return CommandResult.Fail(error);
            }

            ResetDisplayDraft();
            ClampDrafts();
            return Succeed();
        }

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
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);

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

        // ── 초안 관리 ────────────────────────────────────────────

        // 매입은 0, 진열은 지금 매대 수량에서 다시 시작한다.
        void ResetDrafts()
        {
            Array.Clear(buyDraft, 0, buyDraft.Length);
            ResetDisplayDraft();
        }

        void ResetDisplayDraft()
        {
            Array.Clear(displayDraft, 0, displayDraft.Length);
            foreach (var product in ItemIds.Products) displayDraft[(int)product] = sim.Shop.CounterOf(product);
        }

        // 골드·창고 재고·매대 용량이 바뀐 뒤(비우기·확장·연구·수리·확정) 초안이 허락 범위를 넘지 않게 다시 붙잡는다.
        // 앞 줄이 우선이다: 재료 순서로 골드를, 완제품 순서로 매대 자리를 나눠 준다.
        void ClampDrafts()
        {
            long gold = sim.Shop.Gold;
            foreach (var material in ItemIds.Materials)
            {
                int price = PriceOf(material);
                int quantity = Math.Min(buyDraft[(int)material], sim.RemainingQuotaOf(material));
                quantity = (int)Math.Min(quantity, Math.Max(0L, gold / price));
                buyDraft[(int)material] = quantity;
                gold -= (long)quantity * price;
            }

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
