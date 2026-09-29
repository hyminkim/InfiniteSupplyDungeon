using System;
using System.Globalization;
using System.Text;
using InfiniteSupplyDungeon.Domain;

namespace Sim.Runner
{
    /// <summary>
    /// 밸런싱용 요약 지표. 하루가 끝날 때마다 <see cref="Record"/>로 쌓고, 마지막에 <see cref="Format"/>이 `key=value` 한 줄로 만든다.
    /// CSV 형식은 건드리지 않는다 — 새 지표는 요약 줄에만 나온다. 상태 표본은 CSV와 같은 시점(밤이 지난 뒤 = 다음 날 아침)이고,
    /// 위험도 표본만 그날 밤 전투에 걸린 값이다(CSV의 danger 열과 같다).
    /// </summary>
    public sealed class RunMetrics
    {
        readonly int days;
        readonly int boundary1; // 1..boundary1
        readonly int boundary2; // boundary1+1..boundary2, 그 뒤가 세 번째 구간. 1000일이면 100 / 500.

        readonly int[] failsInSegment = new int[3];
        readonly int[] daysInSegment = new int[3];
        int greatCount;
        long dangerDay100 = -1, dangerDay500 = -1;
        int minPopulation = int.MaxValue;
        long minGold = long.MaxValue, maxGold;
        long playerRevenue, competitorRevenue;
        int daysWarehouseDamaged;
        int raids;
        readonly int[] daysAtFloor = new int[ItemIds.Count];
        readonly int[] daysAtCeiling = new int[ItemIds.Count];
        int competitorShelfMax;
        double rationCoverageSum;

        public RunMetrics(int days, EconomySimulation sim)
        {
            this.days = days;
            // 1000일의 100 / 500 구간을 실행 길이에 같은 비율로 옮긴다(days=1000이면 정확히 100 / 500).
            boundary1 = days / 10;
            boundary2 = days / 2;
            competitorShelfMax = TotalShelf(sim); // 시작 재고(CompetitorInitialShelf)도 최대치 후보다.
        }

        /// <param name="dayNumber">방금 끝난 날(1부터).</param>
        /// <param name="populationBeforeBusiness">그날 영업 개시 직전 인구(식량 충족률의 분모).</param>
        /// <param name="researchBeforeTrade">그날 아침 시세가 정해진 시점의 연구 레벨(완제품 가격 하한/상한 계산용).</param>
        public void Record(int dayNumber, EconomySimulation sim, NightResult night, BusinessResult business, DailyQuote quoteToday,
            int populationBeforeBusiness, int[] researchBeforeTrade)
        {
            int segment = dayNumber <= boundary1 ? 0 : dayNumber <= boundary2 ? 1 : 2;
            daysInSegment[segment]++;
            if (night.Combat.Grade == OutcomeGrade.Fail) failsInSegment[segment]++;
            if (night.Combat.Grade == OutcomeGrade.GreatSuccess) greatCount++;
            if (night.Combat.RaidTriggered) raids++;

            if (dayNumber == 100) dangerDay100 = night.DangerBefore;
            if (dayNumber == 500) dangerDay500 = night.DangerBefore;

            minPopulation = Math.Min(minPopulation, sim.Adventurers.Population);
            minGold = Math.Min(minGold, sim.Shop.Gold);
            maxGold = Math.Max(maxGold, sim.Shop.Gold);
            playerRevenue += business.Purchase.PlayerRevenue;
            competitorRevenue += business.Purchase.CompetitorRevenue;
            if (sim.Shop.WarehouseDamaged) daysWarehouseDamaged++;

            var p = sim.Parameters;
            foreach (var product in ItemIds.Products)
            {
                // MarketModel.SmoothedPrice와 같은 한계식: [max(1, ceil(Base·Floor)), max(low, floor(Base·Ceiling))], Base = 연구 반영 가치.
                double value = p.BaseValueOf(product) * (1.0 + p.ResearchValueBonus * researchBeforeTrade[(int)product]);
                int low = Math.Max(1, (int)Math.Ceiling(value * p.PriceFloor));
                int high = Math.Max(low, (int)Math.Floor(value * p.PriceCeiling));
                int price = quoteToday[product].Price;
                if (price <= low) daysAtFloor[(int)product]++;
                if (price >= high) daysAtCeiling[(int)product]++;
            }

            competitorShelfMax = Math.Max(competitorShelfMax, TotalShelf(sim));

            int rationsBought = business.Purchase.PlayerSold[ItemId.Rations] + business.Purchase.CompetitorSold[ItemId.Rations];
            rationCoverageSum += populationBeforeBusiness <= 0 ? 1.0 : Math.Min(1.0, (double)rationsBought / populationBeforeBusiness);
        }

        static int TotalShelf(EconomySimulation sim)
        {
            int total = 0;
            foreach (var product in ItemIds.Products) total += sim.Competitor.ShelfOf(product);
            return total;
        }

        public string Format(EconomySimulation sim)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("metrics:");

            void Add(string key, string value) => sb.Append(' ').Append(key).Append('=').Append(value);
            string Fixed(double v, string fmt = "0.0000") => v.ToString(fmt, inv);

            string[] labels = { $"1_{boundary1}", $"{boundary1 + 1}_{boundary2}", $"{boundary2 + 1}_{days}" };
            for (int i = 0; i < 3; i++)
                Add("failRate_" + labels[i], daysInSegment[i] == 0 ? "na" : Fixed((double)failsInSegment[i] / daysInSegment[i]));

            Add("greatCount", greatCount.ToString(inv));
            Add("finalDanger", sim.Dungeon.Danger.ToString(inv));
            Add("dangerDay100", dangerDay100 < 0 ? "na" : dangerDay100.ToString(inv));
            Add("dangerDay500", dangerDay500 < 0 ? "na" : dangerDay500.ToString(inv));
            Add("finalPopulation", sim.Adventurers.Population.ToString(inv));
            Add("minPopulation", (minPopulation == int.MaxValue ? sim.Adventurers.Population : minPopulation).ToString(inv));
            Add("playerGoldMin", (minGold == long.MaxValue ? sim.Shop.Gold : minGold).ToString(inv));
            Add("playerGoldFinal", sim.Shop.Gold.ToString(inv));
            Add("playerGoldMax", maxGold.ToString(inv));
            Add("playerRevenueTotal", playerRevenue.ToString(inv));
            Add("competitorRevenueTotal", competitorRevenue.ToString(inv));
            long totalRevenue = playerRevenue + competitorRevenue;
            Add("playerShareOfSales", totalRevenue == 0 ? "na" : Fixed((double)playerRevenue / totalRevenue));
            foreach (var product in ItemIds.Products)
                Add("research_" + product, sim.Research.Level(product).ToString(inv));
            Add("daysWarehouseDamaged", daysWarehouseDamaged.ToString(inv));
            Add("raids", raids.ToString(inv));
            foreach (var product in ItemIds.Products)
                Add("floorPct_" + product, Fixed(Percent(daysAtFloor[(int)product]), "0.0"));
            foreach (var product in ItemIds.Products)
                Add("ceilPct_" + product, Fixed(Percent(daysAtCeiling[(int)product]), "0.0"));
            Add("competitorShelfMax", competitorShelfMax.ToString(inv));
            Add("adventurerCashFinal", sim.Adventurers.Cash.ToString(inv));
            Add("averageRationCoverage", days == 0 ? "na" : Fixed(rationCoverageSum / days));
            return sb.ToString();
        }

        double Percent(int daysCount) => days == 0 ? 0 : 100.0 * daysCount / days;
    }
}
