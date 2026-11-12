using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 선물 거래의 계산(선물 거래 시스템 §4). 정적 순수 계산이다 — 상태 클래스를 모르고 값과 <see cref="SimulationParameters"/>만 받는다.
    /// 돈 계산은 전부 정수(long)다. 배율은 10배 정수(L10, 2.3배 = 23)로 다뤄 부동소수점 오차를 피한다(§4.1-3). 수수료율만 double이다.
    /// 계수는 전부 SimulationParameters에서 읽는다(하드코딩 금지).
    /// </summary>
    public static class FuturesModel
    {
        /// <summary>
        /// ★ Formula §4.1-4: 잔금 R = ⌊F × Q × (L10 − 10) / L10⌋. 증거금이 최소 1G(§6-9)이도록 R은 F × Q − 1을 넘지 않는다. F는 최소 1로 본다.
        /// </summary>
        public static long Remainder(long price, long quantity, int leverage10)
        {
            if (leverage10 < 11) throw new ArgumentOutOfRangeException(nameof(leverage10), leverage10, "배율은 1.1배(11) 이상이어야 한다.");
            long notional = Notional(price, quantity);
            if (notional <= 0) return 0;
            long remainder = notional * (leverage10 - 10) / leverage10;
            return Math.Min(remainder, notional - 1);
        }

        /// <summary>★ Formula §4.1-4: 증거금 M = F × Q − R (= ⌈F × Q × 10 / L10⌉, 최소 1G).</summary>
        public static long Margin(long price, long quantity, int leverage10)
        {
            long notional = Notional(price, quantity);
            if (notional <= 0) return 0;
            return notional - Remainder(price, quantity, leverage10);
        }

        /// <summary>★ Formula §4.1-5: 수수료 = ⌈F × Q × rate⌉. 수수료율이 0 이하면 0, 0보다 크면 최소 1G(§6-9).</summary>
        public static long Fee(long price, long quantity, double feeRate)
        {
            if (feeRate <= 0) return 0;
            long notional = Notional(price, quantity);
            if (notional <= 0) return 0;
            // 1500 × 0.1 = 150.00000000000003 같은 오차가 올림을 한 칸 밀지 않도록 1e-9를 뺀다.
            double ceil = Math.Ceiling(notional * feeRate - 1e-9);
            return Math.Max(1, (long)ceil);
        }

        /// <summary>선택 가능한 최소 배율 × 10 = round(rndFuturesBaseMultiplier × 10).</summary>
        public static int MinLeverage10(SimulationParameters p) => ToLeverage10(p.RndFuturesBaseMultiplier);

        /// <summary>선택 가능한 최대 배율 × 10 = round(FuturesMaxLeverage × 10). 해금 전이면 0.</summary>
        public static int MaxLeverage10(SimulationParameters p, ResearchState research)
            => ToLeverage10(ResearchModel.FuturesMaxLeverage(research, p));

        static int ToLeverage10(double leverage) => (int)Math.Round(leverage * 10.0, MidpointRounding.AwayFromZero);

        /// <summary>
        /// ★ Formula §4.2: 레버리지 수량 상한 Q^lev_max = ⌊n × α × max(1, D) × M_expected × Ratio_i / BasePrice_i × GuildQuotaRatio × futuresLevCapRatio⌋.
        /// D는 계약 시점의 던전 위험도(채굴량 Supply_value = α × max(1, D)와 같은 항, <see cref="MiningModel.SupplyValue(double, SimulationParameters)"/>).
        /// </summary>
        public static int LevCap(SimulationParameters p, ItemId raw, int term, double danger)
        {
            if (term <= 0) return 0;
            int i = (int)raw;
            double supply = MiningModel.SupplyValue(danger, p);
            double perDay = supply * p.FuturesExpectedM * p.MaterialRatio[i] / Math.Max(1, p.BaseBuyPrice[i]) * p.GuildQuotaRatio * p.FuturesLevCapRatio;
            return EngineMath.FloorQty(term * perDay);
        }

        /// <summary>★ Formula §4.3: 리버스 수량 상한 Q^rev_max = ⌊max(0, GuildGold − Escrow) × futuresRevVaultRatio / F⌋.</summary>
        public static int RevCap(long guildGold, long escrow, long price, double vaultRatio)
        {
            long available = Math.Max(0, guildGold - escrow);
            double cap = available * vaultRatio / Math.Max(1, price);
            return EngineMath.FloorQty(cap);
        }

        /// <summary>
        /// ★ Formula §4.4-4 앞항: 증거금 + 수수료 ≤ gold를 만족하는 가장 큰 Q. ⌊gold × L10 / (F × 10)⌋에서 시작해 수수료로 모자라면 한 칸씩 내린다
        /// (증거금은 Q에 대해 줄지 않으므로 그 값이 상한이다).
        /// </summary>
        public static int PlayerCap(long gold, long price, int leverage10, double feeRate)
        {
            if (gold <= 0 || leverage10 < 11) return 0;
            long f = Math.Max(1, price);
            long q = gold * leverage10 / (f * 10);
            if (q > int.MaxValue) q = int.MaxValue;
            while (q > 0 && Margin(f, q, leverage10) + Fee(f, q, feeRate) > gold) q--;
            return (int)q;
        }

        /// <summary>★ Formula §4.4-4: Q_max = min(PlayerCap, 상단 한도), 최소 0.</summary>
        public static int QMax(int playerCap, int guildCap) => Math.Max(0, Math.Min(playerCap, guildCap));

        /// <summary>★ Formula §6-1: 부분 인도 지불액 = F × Q' − ⌊M × Q' / Q⌋ (증거금 중 인도분 비율만 대금에 충당).</summary>
        public static long PartialPayment(long price, long deliveredQuantity, long margin, long quantity)
        {
            if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            return Math.Max(1, price) * deliveredQuantity - margin * deliveredQuantity / quantity;
        }

        /// <summary>부분 인도에서 대금에 충당되는 증거금 몫 ⌊M × Q' / Q⌋. 나머지는 몰수된다.</summary>
        public static long PartialMarginCredit(long margin, long deliveredQuantity, long quantity)
        {
            if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
            return margin * deliveredQuantity / quantity;
        }

        // F ≥ 1로 클램프한 계약 금액(§6-9).
        static long Notional(long price, long quantity) => Math.Max(1, price) * Math.Max(0, quantity);
    }
}
