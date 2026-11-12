using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 상인 길드 상태(명세 v1.1 §4.3.2) — 옛 경쟁 상점(CompetitorShop)의 자리를 대신한다. 길드는 시세를 정하지 않는 가격 순응자이고
    /// 이 클래스는 금고·완제품 재고·원재료 재고·미매입 이월 물량·쿼터 비율을 들고 있을 뿐이다.
    /// 가격·수량 계산은 <see cref="GuildPurchaseModel"/>, <see cref="GuildCrafting"/>, <see cref="MarketClearing"/>이 하고 결과만 여기에 적는다.
    ///
    /// 길드 정보는 플레이어에게 비공개다(IsGuildStockHidden, §4.3.2) — 이 클래스를 UI/스냅샷으로 내보내는 것은 Session의 금지 사항이다.
    /// 재고·금고는 0 미만이 될 수 없다(§6). 배열은 <see cref="ItemId"/>가 인덱스이고 해당 칸(원재료/완제품)만 값이 있다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class GuildState
    {
        readonly int[] productStock;
        readonly int[] rawStock = new int[ItemIds.Count];
        readonly int[] backlog = new int[ItemIds.Count];

        /// <summary>GuildGold — 길드 금고(초기 10,000 G).</summary>
        public long Gold { get; private set; }

        /// <summary>GuildQuotaRatio — 일일 쿼터 배분율(0.5). 변하지 않는다.</summary>
        public double QuotaRatio { get; }

        /// <summary>GuildProductStock — 길드 매장 출품 완제품 재고(초기 20/20/20/20).</summary>
        public IReadOnlyList<int> ProductStock => productStock;

        /// <summary>GuildRawStock — 쿼터로 사들여 아직 가공하지 못한 원재료. 마석은 매입 직후 납품되어 항상 0이다.</summary>
        public IReadOnlyList<int> RawStock => rawStock;

        /// <summary>GuildQuotaBacklog — 현금 부족으로 못 산 미매입 이월 물량(초기 0, 다음 날 ① 모험가 전체 물량에 합산).</summary>
        public IReadOnlyList<int> Backlog => backlog;

        // 계산 모델이 int[]를 받으므로 같은 어셈블리(오케스트레이터)에만 배열을 열어 둔다. 읽기 전용으로만 쓴다.
        internal int[] ProductStockArray => productStock;
        internal int[] RawStockArray => rawStock;
        internal int[] BacklogArray => backlog;

        public GuildState(SimulationParameters parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            Gold = parameters.InitialGuildGold;
            QuotaRatio = parameters.GuildQuotaRatio;
            productStock = new int[ItemIds.Count];
            Array.Copy(parameters.InitialGuildProductStock, productStock, Math.Min(parameters.InitialGuildProductStock.Length, productStock.Length));
        }

        public int ProductStockOf(ItemId product) => productStock[(int)product];
        public int RawStockOf(ItemId raw) => rawStock[(int)raw];
        public int BacklogOf(ItemId raw) => backlog[(int)raw];

        /// <summary>수입(완제품 판매 대금, 마석 납품 대금). 음수는 넣을 수 없다.</summary>
        public void Earn(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "음수는 넣을 수 없다.");
            Gold += amount;
        }

        /// <summary>지출(원재료 매입 대금). 금고보다 많이 쓸 수 없다.</summary>
        public void Spend(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "음수는 쓸 수 없다.");
            if (amount > Gold) throw new InvalidOperationException($"길드 금고 {Gold}G보다 많이 쓸 수 없다({amount}G).");
            Gold -= amount;
        }

        /// <summary>③ 쿼터로 매입한 원재료가 길드 원재료 재고로 들어온다.</summary>
        public void ReceiveRaw(ItemId raw, int quantity)
        {
            if (!ItemIds.IsMaterial(raw)) throw new ArgumentException($"{raw}은(는) 원재료가 아니다.", nameof(raw));
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            rawStock[(int)raw] += quantity;
        }

        /// <summary>선물 거래: 길드 원재료 재고에서 레버리지 적립분으로 옮겨 가거나(③) 취소된 적립분이 돌아온다(<see cref="ReceiveRaw"/>). 재고보다 많이 꺼낼 수 없다.</summary>
        internal void TakeRaw(ItemId raw, int quantity)
        {
            if (!ItemIds.IsMaterial(raw)) throw new ArgumentException($"{raw}은(는) 원재료가 아니다.", nameof(raw));
            if (quantity < 0 || quantity > rawStock[(int)raw])
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity, $"길드 {raw} 재고 {rawStock[(int)raw]}개.");
            rawStock[(int)raw] -= quantity;
        }

        /// <summary>선물 거래: 리버스 인도품이 길드 완제품 재고로 합쳐진다(⑧).</summary>
        internal void ReceiveProduct(ItemId product, int quantity)
        {
            if (!ItemIds.IsProduct(product)) throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
            if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            productStock[(int)product] += quantity;
        }

        /// <summary>⑦ 길드 매장에서 완제품이 팔린다. 재고보다 많이 팔 수 없다.</summary>
        public void SellProduct(ItemId product, int quantity)
        {
            if (!ItemIds.IsProduct(product)) throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
            if (quantity < 0 || quantity > productStock[(int)product])
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity, $"길드 {product} 재고 {productStock[(int)product]}개.");
            productStock[(int)product] -= quantity;
        }

        /// <summary>
        /// ⑧ 길드 가공 결과를 반영한다: 완제품이 재고로 입고되고 원재료 재고는 가공 후 남은 값으로 바뀐다.
        /// 배열은 <see cref="GuildCraftingResult"/>의 것이며 ItemId 인덱스다.
        /// </summary>
        public void ApplyCrafting(int[] products, int[] rawLeftover)
        {
            if (products == null) throw new ArgumentNullException(nameof(products));
            if (rawLeftover == null) throw new ArgumentNullException(nameof(rawLeftover));
            foreach (var product in ItemIds.Products)
                if (products[(int)product] < 0) throw new ArgumentOutOfRangeException(nameof(products));
            foreach (var raw in ItemIds.Materials)
                if (rawLeftover[(int)raw] < 0) throw new ArgumentOutOfRangeException(nameof(rawLeftover));

            foreach (var product in ItemIds.Products) productStock[(int)product] += products[(int)product];
            foreach (var raw in ItemIds.Materials) rawStock[(int)raw] = rawLeftover[(int)raw];
        }

        /// <summary>③ 오늘 못 산 잔량으로 이월 물량을 통째로 덮어쓴다(Backlog(t+1) = Q − Qty_guild, 이전 이월분은 이미 쿼터에 합산되었다).</summary>
        public void SetBacklog(int[] next)
        {
            if (next == null) throw new ArgumentNullException(nameof(next));
            foreach (var raw in ItemIds.Materials)
                if (next[(int)raw] < 0) throw new ArgumentOutOfRangeException(nameof(next));
            foreach (var raw in ItemIds.Materials) backlog[(int)raw] = next[(int)raw];
        }
    }
}
