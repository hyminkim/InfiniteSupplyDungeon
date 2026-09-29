using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>모험가 구매 한 번(영업 개시)의 결과.</summary>
    public readonly struct PurchaseResult
    {
        public readonly ItemTally PlayerSold;
        public readonly ItemTally CompetitorSold;
        public readonly long PlayerRevenue;
        public readonly long CompetitorRevenue;
        /// <summary>모험가가 낸 총액. 항상 PlayerRevenue + CompetitorRevenue다(골드 보존).</summary>
        public readonly long AdventurerSpent;

        public PurchaseResult(ItemTally playerSold, ItemTally competitorSold, long playerRevenue, long competitorRevenue, long adventurerSpent)
        {
            PlayerSold = playerSold;
            CompetitorSold = competitorSold;
            PlayerRevenue = playerRevenue;
            CompetitorRevenue = competitorRevenue;
            AdventurerSpent = adventurerSpent;
        }
    }

    /// <summary>
    /// 영업 개시 때의 모험가 구매(기획서 §4.2-3, §5.3, 도메인_모델.md §3.7). 티어 순서로 산다:
    /// 1 보급 식량(생존, 예산 전액) → 2 장비(성능/가격 선호순, 필요량 상한) → 3 포션(남는 예산).
    /// 티어 2·3의 총지출은 ★ MarketScale·deficit로 묶인다 — 전투력이 충분하면 장비·포션 시장이 조용해진다.
    /// 살 수량은 두 상점의 진열 재고에 비례해 나뉜다. rng를 쓰지 않는다.
    /// </summary>
    public static class AdventurerPurchasing
    {
        /// <summary>
        /// ★ Formula: 유보가격 = Value · (1 + θ · Cash / (max(1, N) · AvgCost)). 공시가가 이보다 비싸면 그 품목은 오늘 건너뛴다.
        /// 현금이 넉넉할수록 비싸게도 산다.
        /// </summary>
        public static double ReservationPrice(double value, long cash, int population, SimulationParameters p)
        {
            return value * (1.0 + p.ReservationTheta * cash / (Math.Max(1, population) * p.AverageProductValue));
        }

        /// <summary>
        /// ★ Formula: 장비 선호 = CP_item^β / Price. β는 전투력이 CP_opt에 못 미치면 PreferenceBetaLow(성능 중시),
        /// 이상이면 PreferenceBetaHigh(가격 중시). CP_item은 연구 반영 값.
        /// </summary>
        public static double EquipmentPreference(double cpItem, int price, bool belowOptimum, SimulationParameters p)
        {
            double beta = belowOptimum ? p.PreferenceBetaLow : p.PreferenceBetaHigh;
            return Math.Pow(cpItem, beta) / Math.Max(1, price);
        }

        /// <summary>기본 지수(k = 1, 재고에 비례)로 나눈다. <see cref="Allocate(int,int,int,double,out int,out int)"/> 참고.</summary>
        public static void Allocate(int qty, int playerOffer, int competitorOffer, out int fromPlayer, out int fromCompetitor)
        {
            Allocate(qty, playerOffer, competitorOffer, 1.0, out fromPlayer, out fromCompetitor);
        }

        /// <summary>
        /// ★ Formula: 두 상점 사이의 배분. playerQty = min(playerOffer, floor(qty · wP / (wP + wC))), w = offer^k
        /// (k = <see cref="SimulationParameters.SalesSplitOfferExponent"/>; k = 1이면 재고에 비례, k = 0이면 재고가 있는 쪽끼리 절반씩).
        /// 나머지는 경쟁 상점(진열 재고 한도), 모자라는 몫은 재고가 남은 쪽에서 채운다(플레이어 먼저).
        /// 재고가 0인 상점의 가중치는 k가 얼마든 0이다(0^0을 1로 세면 빈 매대가 몫을 가져간다). 호출자가 qty ≤ totalOffer를 보장한다.
        /// k = 1은 예전 정수 경로를 그대로 타서 기본 동작이 비트까지 같다. 나눗셈 내림이 경쟁 상점 쪽으로 기운다(홀수 qty의 k = 0에서 플레이어 몫이 한 개 적다).
        /// </summary>
        public static void Allocate(int qty, int playerOffer, int competitorOffer, double offerExponent, out int fromPlayer, out int fromCompetitor)
        {
            if (offerExponent == 1.0)
            {
                long total = (long)playerOffer + competitorOffer;
                fromPlayer = total == 0 ? 0 : (int)Math.Min(playerOffer, (long)qty * playerOffer / total);
            }
            else
            {
                double weightPlayer = playerOffer > 0 ? Math.Pow(playerOffer, offerExponent) : 0.0;
                double weightCompetitor = competitorOffer > 0 ? Math.Pow(competitorOffer, offerExponent) : 0.0;
                double weightTotal = weightPlayer + weightCompetitor;
                fromPlayer = weightTotal > 0 ? (int)Math.Min(playerOffer, Math.Floor(qty * weightPlayer / weightTotal)) : 0;
            }
            fromCompetitor = Math.Min(competitorOffer, qty - fromPlayer);

            int shortfall = qty - fromPlayer - fromCompetitor;
            if (shortfall > 0)
            {
                int extra = Math.Min(shortfall, playerOffer - fromPlayer);
                fromPlayer += extra;
                shortfall -= extra;
            }
            if (shortfall > 0)
                fromCompetitor += Math.Min(shortfall, competitorOffer - fromCompetitor);
        }

        public static PurchaseResult Run(AdventurerMarket adventurers, DailyQuote quote, PlayerShop player, CompetitorShop competitor,
            ResearchState research, long danger, double cpTotal, EventScheduler events, SimulationParameters p)
        {
            var playerSold = new ItemTally.Builder();
            var competitorSold = new ItemTally.Builder();
            long playerRevenue = 0, competitorRevenue = 0;

            long startCash = adventurers.Cash;
            int population = adventurers.Population;
            long budget = (long)Math.Floor(startCash * p.SpendPropensity);
            long remaining = budget;

            double deficit = AdventurerMarket.Deficit(cpTotal, danger, p);
            bool belowOptimum = cpTotal < AdventurerMarket.CpOpt(danger, p);
            // 티어 2·3이 합쳐서 쓸 수 있는 상한(V_demand). 티어 1은 이 상한에 걸리지 않는다.
            long tier23Cap = (long)Math.Floor(p.MarketScale * deficit);
            long tier23Spent = 0;

            // 살 품목을 티어 순서로 늘어놓는다. 티어 2의 두 장비는 선호가 높은 쪽이 먼저.
            var order = new ItemId[4];
            int count = 0;
            order[count++] = ItemId.Rations;

            var weapon = ItemId.IronSword;
            var armor = ItemId.LeatherArmor;
            double weaponPref = EquipmentPreference(p.CpOf(weapon) * research.CpMultiplierOf(weapon, p), quote[weapon].Price, belowOptimum, p);
            double armorPref = EquipmentPreference(p.CpOf(armor) * research.CpMultiplierOf(armor, p), quote[armor].Price, belowOptimum, p);
            if (armorPref > weaponPref) { order[count++] = armor; order[count++] = weapon; }
            else { order[count++] = weapon; order[count++] = armor; }
            order[count++] = ItemId.Potion;

            for (int i = 0; i < count; i++)
            {
                var product = order[i];
                var category = ItemIds.CategoryOf(product);
                int price = quote[product].Price;
                if (price < 1) continue;

                double reservation = ReservationPrice(research.ValueOf(product, p), startCash, population, p);
                if (price > reservation) continue;

                bool tier1 = category == ProductCategory.Rations;
                long budgetHere = tier1 ? remaining : Math.Min(remaining, Math.Max(0L, tier23Cap - tier23Spent));
                long affordable = budgetHere / price;

                long want;
                switch (category)
                {
                    case ProductCategory.Rations: want = population; break;
                    case ProductCategory.Weapon: want = adventurers.EmptyWeaponSlots; break;
                    case ProductCategory.Armor: want = adventurers.EmptyArmorSlots; break;
                    default: want = affordable; break; // 포션: 남는 예산이 허락하는 만큼
                }
                if (events != null)
                    want = want * events.DemandMultiplierPercent(product) / 100;

                int playerOffer = player.CounterOf(product);
                int competitorOffer = competitor.ShelfOf(product);

                long qtyLong = Math.Min(Math.Min(want, (long)playerOffer + competitorOffer), affordable);
                // 수요 충격이 장비 필요량을 넘겨도 빈 슬롯보다 더 살 수는 없다.
                if (category == ProductCategory.Weapon) qtyLong = Math.Min(qtyLong, adventurers.EmptyWeaponSlots);
                if (category == ProductCategory.Armor) qtyLong = Math.Min(qtyLong, adventurers.EmptyArmorSlots);
                int qty = (int)Math.Max(0L, qtyLong);
                if (qty == 0) continue;

                Allocate(qty, playerOffer, competitorOffer, p.SalesSplitOfferExponent, out int fromPlayer, out int fromCompetitor);

                long paidToPlayer = fromPlayer > 0 ? player.SellFromCounter(product, fromPlayer, price) : 0;
                long paidToCompetitor = fromCompetitor > 0 ? competitor.SellFromShelf(product, fromCompetitor, price) : 0;
                long spent = paidToPlayer + paidToCompetitor;
                adventurers.Spend(spent);

                remaining -= spent;
                if (!tier1) tier23Spent += spent;
                playerRevenue += paidToPlayer;
                competitorRevenue += paidToCompetitor;
                playerSold.Add(product, fromPlayer);
                competitorSold.Add(product, fromCompetitor);

                switch (category)
                {
                    case ProductCategory.Weapon: adventurers.AddWeapons(qty); break;
                    case ProductCategory.Armor: adventurers.AddArmors(qty); break;
                    case ProductCategory.Rations: adventurers.AddRations(qty); break;
                    default: adventurers.AddPotions(qty); break;
                }
            }

            return new PurchaseResult(playerSold.Build(), competitorSold.Build(), playerRevenue, competitorRevenue,
                playerRevenue + competitorRevenue);
        }
    }
}
