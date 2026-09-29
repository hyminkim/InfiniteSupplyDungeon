using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 길드 할당(기획서 §4.2-5, 도메인_모델.md §3.2). 하루 공급을 경쟁 상점과 플레이어에게 나눈다.
    /// 플레이어 몫은 시세표의 <see cref="ItemQuote.MarketStock"/>이 된다 — 그날 안 사면 소멸한다(§4.2-3.1).
    /// </summary>
    public static class GuildQuota
    {
        /// <summary>
        /// ★ Formula: competitor_i = floor(qty_i · CompetitorQuota), player_i = qty_i − competitor_i (전 재료, Q8).
        /// 반올림을 플레이어에게 유리하게 두는 셈이다(경쟁자는 내림). rng를 쓰지 않는다.
        /// </summary>
        public static void Split(ItemTally supply, SimulationParameters p, out ItemTally competitor, out ItemTally player)
        {
            // 하루 두 번 쓰는 작은 누산기라 정적 공유 대신 그때그때 만든다(정적 Builder는 스레드 안전하지 않다).
            var competitorBuilder = new ItemTally.Builder();
            var playerBuilder = new ItemTally.Builder();

            foreach (var material in ItemIds.Materials)
            {
                int qty = supply[material];
                int competitorQty = (int)Math.Floor(qty * p.CompetitorQuota);
                competitorBuilder.Add(material, competitorQty);
                playerBuilder.Add(material, qty - competitorQty);
            }

            competitor = competitorBuilder.Build();
            player = playerBuilder.Build();
        }
    }
}
