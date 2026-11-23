using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 모험가 구매 정산의 결과(§5.6 출력). 배열은 ItemId 인덱스이고 완제품 칸만 값이 있다.
    /// </summary>
    public readonly struct MarketClearingResult
    {
        /// <summary>D_demand,j — 품목별 모험가 총 수요.</summary>
        public readonly int[] Demand;
        /// <summary>D_eff,j — 예산 제약을 반영한 실효 수요.</summary>
        public readonly int[] EffectiveDemand;
        /// <summary>AbsorptionRate_j = min(1, D_eff / max(1, S_total)).</summary>
        public readonly double[] Absorption;
        public readonly int[] SoldPlayer;
        public readonly int[] SoldGuild;
        /// <summary>플레이어 매대 판매 대금(= SoldPlayer × price)을 합한 것. Gold로 들어간다.</summary>
        public readonly long PlayerRevenue;
        /// <summary>길드 매장 판매 대금. GuildGold로 들어간다.</summary>
        public readonly long GuildRevenue;
        /// <summary>순서 ⑨에서 PrevProductCR로 저장할 오늘의 ProductCR(ItemId 인덱스).</summary>
        public readonly double[] ProductCR;

        public MarketClearingResult(int[] demand, int[] effectiveDemand, double[] absorption, int[] soldPlayer, int[] soldGuild,
            long playerRevenue, long guildRevenue, double[] productCR)
        {
            Demand = demand;
            EffectiveDemand = effectiveDemand;
            Absorption = absorption;
            SoldPlayer = soldPlayer;
            SoldGuild = soldGuild;
            PlayerRevenue = playerRevenue;
            GuildRevenue = guildRevenue;
            ProductCR = productCR;
        }

        /// <summary>Qty_sold,j = 플레이어 판매량 + 길드 판매량. 모험가가 실제로 산 수량이기도 하다(장비·포션 보유 증가분).</summary>
        public int Sold(ItemId product) => SoldPlayer[(int)product] + SoldGuild[(int)product];

        /// <summary>MarketCash에서 빠지는 총액 = PlayerRevenue + GuildRevenue.</summary>
        public long TotalRevenue => PlayerRevenue + GuildRevenue;

        /// <summary>미충족 수요 D_demand − Qty_sold(예산 부족분 포함). 이만큼의 모험가가 미착용·굶주림 상태로 출정한다(§5.6).</summary>
        public int Unmet(ItemId product) => Math.Max(0, Demand[(int)product] - Sold(product));
    }

    /// <summary>
    /// ⑦ 모험가 구매와 판매 정산(명세 v1.1 §5.6, 경제 개편으로 플레이어 우선 소화).
    ///
    /// 플레이어 매대와 길드 매장은 하나의 공동 시장을 이루되, 실효 수요는 **플레이어 재고부터** 채우고 남는 분만 길드가 판다.
    /// 흐름: 수요 D_demand → Want = min(D, S_total) → 예산(MarketCash) 제약의 가중 충족률 배분 → D_eff = ⌊Want × f⌋ →
    /// effective = min(D_eff, S_total) → soldPlayer = min(S_player, effective), soldGuild = min(S_guild, effective − soldPlayer).
    ///
    /// 합계 판매 대금은 D_eff × price ≤ MarketCash이므로 MarketCash를 넘지 않는다.
    /// 구매 우선순위 효과 E^weight는 이번 빌드에 구현하지 않아 기본 1.0이다(§5.12).
    /// 정적 순수 계산이다 — 상태 클래스를 모르고 ItemId 인덱스 배열만 받는다.
    /// </summary>
    public static class MarketClearing
    {
        /// <summary>
        /// ★ Formula §5.6-1 D_demand: 식량 = N, 철검 = max(0, N − EquippedWeapon), 갑옷 = max(0, N − EquippedArmor),
        /// 포션 = max(0, N − HeldPotion). N은 ⌊N⌋(최소 1). 사건 효과는 수요에 직접 곱하지 않는다.
        /// 경제 개편: 식량 = max(0, N × rationStockDays − HeldRations) — 모험가가 며칠 치를 쌓아 두려 한다.
        /// </summary>
        public static int[] Demands(double population, int equippedWeapon, int equippedArmor, int heldPotion, int heldRations, int rationStockDays)
        {
            int n = EngineMath.PopulationFloor(population);
            var d = new int[ItemIds.Count];
            d[(int)ItemId.Rations] = Math.Max(0, n * Math.Max(1, rationStockDays) - heldRations);
            d[(int)ItemId.IronSword] = Math.Max(0, n - equippedWeapon);
            d[(int)ItemId.LeatherArmor] = Math.Max(0, n - equippedArmor);
            d[(int)ItemId.Potion] = Math.Max(0, n - heldPotion);
            return d;
        }

        /// <summary>
        /// 구매 정산을 실행한다. productPrice는 오늘 완제품 시세(§5.4), playerSupply/guildSupply는 S_player/S_guild(ItemId 인덱스),
        /// prevProductCR은 시장 총 공급이 0인 품목의 ProductCR 유지용(판단: <see cref="ProductPriceModel.ProductCR"/>),
        /// eWeight는 구매 우선순위 효과 배율(ItemId 인덱스, null이면 전부 1.0).
        /// </summary>
        public static MarketClearingResult Clear(SimulationParameters p, double population, int equippedWeapon, int equippedArmor,
            int heldPotion, int heldRations, long marketCash, int[] productPrice, int[] playerSupply, int[] guildSupply,
            double[] prevProductCR, double[] eWeight = null)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));

            var demand = Demands(population, equippedWeapon, equippedArmor, heldPotion, heldRations, p.RationStockDays);

            var want = new int[ItemIds.Count];
            var unitPrice = new long[ItemIds.Count];
            var weight = new double[ItemIds.Count];
            foreach (var product in ItemIds.Products)
            {
                int j = (int)product;
                int sTotal = Math.Max(0, playerSupply[j]) + Math.Max(0, guildSupply[j]);
                want[j] = Math.Min(demand[j], sTotal);
                unitPrice[j] = Math.Max(1, productPrice[j]);
                weight[j] = p.BuyWeight[j] * (eWeight == null ? 1.0 : EngineMath.NonNegative(eWeight[j]));
            }

            // 예산 제약: 부드러운 가중 배분. D_eff는 내림이며 총지출 ≤ MarketCash가 보증된다.
            var dEff = WeightedAllocation.AllocateQuantities(want, unitPrice, weight, Math.Max(0, marketCash));

            var absorption = new double[ItemIds.Count];
            var soldPlayer = new int[ItemIds.Count];
            var soldGuild = new int[ItemIds.Count];
            var cr = new double[ItemIds.Count];
            long playerRevenue = 0, guildRevenue = 0;

            foreach (var product in ItemIds.Products)
            {
                int j = (int)product;
                int sp = Math.Max(0, playerSupply[j]);
                int sg = Math.Max(0, guildSupply[j]);
                int sTotal = sp + sg;
                int safeTotal = Math.Max(1, sTotal); // §6: 분모 S_total은 max(1, ·)

                absorption[j] = Math.Min(1.0, (double)dEff[j] / safeTotal);

                // 플레이어 우선: 실효 수요를 플레이어 재고부터 채우고 남는 분만 길드가 판다.
                int effective = Math.Min(dEff[j], sTotal);
                soldPlayer[j] = Math.Min(sp, effective);
                soldGuild[j] = Math.Min(sg, effective - soldPlayer[j]);

                playerRevenue += (long)soldPlayer[j] * unitPrice[j];
                guildRevenue += (long)soldGuild[j] * unitPrice[j];

                cr[j] = ProductPriceModel.ProductCR(soldPlayer[j] + soldGuild[j], sTotal, prevProductCR == null ? p.InitialConsumptionRate : prevProductCR[j]);
            }

            return new MarketClearingResult(demand, dEff, absorption, soldPlayer, soldGuild, playerRevenue, guildRevenue, cr);
        }
    }
}
