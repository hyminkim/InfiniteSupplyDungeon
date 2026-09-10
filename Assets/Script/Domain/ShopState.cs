using System;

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

    public ShopState(int gold, int storageCapacity, int stallCapacity, int workshopCapacity)
    {
        if (gold < 0) throw new ArgumentOutOfRangeException(nameof(gold));
        if (storageCapacity < 0) throw new ArgumentOutOfRangeException(nameof(storageCapacity));
        if (stallCapacity < 0) throw new ArgumentOutOfRangeException(nameof(stallCapacity));
        if (workshopCapacity < 0) throw new ArgumentOutOfRangeException(nameof(workshopCapacity));

        Gold = gold;
        StorageCapacity = storageCapacity;
        StallCapacity = stallCapacity;
        WorkshopCapacity = workshopCapacity;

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
        => quantity >= 0 && unitPrice >= 0 && (long)quantity * unitPrice <= Gold && quantity <= StorageFree;

    /// <summary>매입한 물건은 바로 창고로 들어간다.</summary>
    public void Buy(ItemId id, int quantity, int unitPrice)
    {
        RequireNonNegative(quantity, nameof(quantity));
        RequireNonNegative(unitPrice, nameof(unitPrice));
        if (quantity == 0) return;

        int cost = quantity * unitPrice;
        if (cost > Gold)
            throw new InvalidOperationException($"소지금 부족: {cost} G가 필요한데 {Gold} G뿐이다.");
        if (quantity > StorageFree)
            throw new InvalidOperationException($"창고 부족: {quantity}개를 넣어야 하는데 여유는 {StorageFree}칸이다.");

        Gold -= cost;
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
        foreach (ItemId material in ItemIds.Materials)
        {
            int n = inWorkshop[(int)material];
            if (n == 0) continue;

            inWorkshop[(int)material] = 0;
            stock[(int)ItemIds.CraftedInto(material)] += n;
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

    /// <summary>확장 비용과 유지비 곡선은 Data 계층(CostCurve)이 들고 있고, 여기는 결과만 받는다.</summary>
    public void ExpandStorage(int amount, int cost) { Pay(cost); StorageCapacity += RequirePositive(amount); }
    public void ExpandStall(int amount, int cost) { Pay(cost); StallCapacity += RequirePositive(amount); }
    public void ExpandWorkshop(int amount, int cost) { Pay(cost); WorkshopCapacity += RequirePositive(amount); }

    // ── 내부 ────────────────────────────────────────────────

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

    static int RequirePositive(int amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "확장량은 1 이상이어야 한다.");
        return amount;
    }
}
