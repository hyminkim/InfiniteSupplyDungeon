using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// ③영업 단계에서 플레이어가 내린 결정 묶음. "오늘 무엇을 몇 개 살 것인가 / 몇 개를 진열할 것인가 / 몇 개를 가공할 것인가".
    /// 기획서 §4.1 — 플레이어의 유일한 레버가 물량이므로, 하루치 입력은 이 세 배열(매입 · 진열 목표 · 가공 지시)이 전부다.
    /// 가공 지시는 ③영업에서 정하지만 실제 투입은 ⑤밤에 일어난다 — EconomySimulation이 그날 밤 재고 사정에 맞춰 지시를 조인다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    ///
    /// UI는 슬라이더를 움직이는 동안 이 객체만 채우고 <see cref="ShopState"/>는 건드리지 않는다.
    /// 확정(Decide)할 때 <see cref="ShopState.Apply"/>로 한 번에 넘긴다. 이 순서를 지켜야
    ///   ① 슬라이더를 0으로 되돌릴 수 있고 (매입 취소에 환불 코드가 필요 없다)
    ///   ② 계층 ①→②→③ 단방향이 유지되며
    ///   ③ UI 없이 밸런싱 루프가 같은 입력을 만들어낼 수 있다.
    ///
    /// ※ 값 타입으로 계획됐으나(초기 스크립트_구조.md §③) class로 구현했다 — 문서는 2026-09-14에 맞춰 고쳤다.
    ///   배열 2개를 품은 struct는 복사해도 내용이 공유돼 값 타입 의미가 거짓말이 되기 때문이다.
    ///   대신 <see cref="Clear"/>로 매일 재사용해서 배속 밸런싱 루프의 할당을 0으로 유지한다.
    /// </summary>
    public class PlayerOrder
    {
        readonly int[] buyQuantities;     // 재료만 의미가 있다
        readonly int[] displayQuantities; // 완제품만 의미가 있다
        readonly int[] craftQuantities;   // 재료만 의미가 있다

        public PlayerOrder()
        {
            buyQuantities = new int[ItemIds.Count];
            displayQuantities = new int[ItemIds.Count];
            craftQuantities = new int[ItemIds.Count];
        }

        // ── 조회 ────────────────────────────────────────────────

        public int BuyOf(ItemId material) => buyQuantities[(int)material];
        public int DisplayOf(ItemId product) => displayQuantities[(int)product];
        public int CraftOf(ItemId material) => craftQuantities[(int)material];

        /// <summary>오늘 사기로 한 총 개수. 그만큼 창고를 채운다.</summary>
        public int TotalBuyQuantity => Sum(buyQuantities);

        /// <summary>매대에 올려둘 목표 총합. 현재 진열량과의 차이만큼만 실제로 움직인다.</summary>
        public int TotalDisplayQuantity => Sum(displayQuantities);

        /// <summary>오늘 가공 지시로 넣은 총 개수. 실제 투입은 ⑤밤에 일어난다.</summary>
        public int TotalCraftQuantity => Sum(craftQuantities);

        /// <summary>
        /// 오늘 지불할 총 매입 대금.
        /// int로 곱하면 수량 × 단가가 넘칠 수 있다. 판정은 항상 long으로 한다(ShopState.CostOf와 같은 이유).
        /// </summary>
        public long TotalBuyCost(DailyQuote quote)
        {
            long total = 0;
            foreach (var material in ItemIds.Materials)
                total += (long)buyQuantities[(int)material] * quote[material].Price;
            return total;
        }

        /// <summary>매대 위 전 재고가 다 팔렸을 때의 매출. 실제로 다 팔린다는 보장은 없다(모험가 지갑 한도).</summary>
        public int DisplayedValue(DailyQuote quote)
        {
            int total = 0;
            foreach (var product in ItemIds.Products)
                total += displayQuantities[(int)product] * quote[product].Price;
            return total;
        }

        // ── 변경 ────────────────────────────────────────────────

        /// <summary>이 재료를 몇 개 살지 정한다. 상한 검증은 <see cref="ShopState.MaxBuyable"/>이 한다.</summary>
        public void SetBuy(ItemId material, int quantity)
        {
            RequireNonNegative(quantity);
            if (!ItemIds.IsMaterial(material))
                throw new ArgumentException($"{material}은(는) 재료가 아니라 매입 대상이 아니다.", nameof(material));

            buyQuantities[(int)material] = quantity;
        }

        /// <summary>
        /// 이 완제품을 매대에 몇 개 올려둘지(목표 수량) 정한다. 현재보다 적으면 그만큼 창고로 내려간다.
        /// 상한은 <see cref="ShopState.MaxDisplayable"/>, 하한은 <see cref="ShopState.MinDisplayable"/>이 정한다.
        /// </summary>
        public void SetDisplay(ItemId product, int quantity)
        {
            RequireNonNegative(quantity);
            if (!ItemIds.IsProduct(product))
                throw new ArgumentException($"{product}은(는) 완제품이 아니라 진열 대상이 아니다.", nameof(product));

            displayQuantities[(int)product] = quantity;
        }

        /// <summary>이 재료를 몇 개 가공에 넣을지 정한다. 상한 검증은 <see cref="ShopState.MaxCraftable"/>이 한다.</summary>
        public void SetCraft(ItemId material, int quantity)
        {
            RequireNonNegative(quantity);
            if (!ItemIds.IsMaterial(material))
                throw new ArgumentException($"{material}은(는) 재료가 아니라 가공 대상이 아니다.", nameof(material));

            craftQuantities[(int)material] = quantity;
        }

        /// <summary>
        /// 하루가 끝나면 비우고 다음 날 그대로 재사용한다.
        /// ⚠️ 목표 수량 계약에서 전부 0은 "건드리지 않음"이 아니라 "매대를 비워라"다.
        /// 하루 시작에는 `Clear`가 아니라 `ShopState.ResetOrder`를 쓴다.
        /// </summary>
        public void Clear()
        {
            Array.Clear(buyQuantities, 0, buyQuantities.Length);
            Array.Clear(displayQuantities, 0, displayQuantities.Length);
            Array.Clear(craftQuantities, 0, craftQuantities.Length);
        }

        // ── 내부 ────────────────────────────────────────────────

        static int Sum(int[] counts)
        {
            int total = 0;
            for (int i = 0; i < counts.Length; i++) total += counts[i];
            return total;
        }

        static void RequireNonNegative(int quantity)
        {
            if (quantity < 0)
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "음수는 넣을 수 없다.");
        }
    }
}
