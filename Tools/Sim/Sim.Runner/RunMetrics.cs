using System;
using System.Globalization;
using System.Text;
using InfiniteSupplyDungeon.Domain;

namespace Sim.Runner
{
    /// <summary>
    /// 밸런싱용 요약 지표. 하루가 끝날 때마다 <see cref="Record"/>로 쌓고, 마지막에 <see cref="Format"/>이 `key=value` 한 줄로 만든다.
    /// CSV 형식은 건드리지 않는다 — 새 지표는 요약 줄에만 나온다. 상태 표본은 CSV와 같은 시점(밤이 지난 뒤 = 다음 날 아침)이고,
    /// 위험도 표본만 그날 원정에 쓰인 값이다(CSV의 danger 열과 같다).
    /// </summary>
    public sealed class RunMetrics
    {
        readonly int days;
        readonly int boundary1; // 1..boundary1
        readonly int boundary2; // boundary1+1..boundary2, 그 뒤가 세 번째 구간. 1000일이면 100 / 500.

        readonly int[] failsInSegment = new int[3];
        readonly int[] daysInSegment = new int[3];
        int greatCount;
        double dangerDay100 = -1, dangerDay500 = -1;
        double minPopulation = double.MaxValue;
        long minGold = long.MaxValue, maxGold;
        long minGuildGold = long.MaxValue;
        long playerRevenue, guildRevenue;
        int daysWarehouseDamaged;
        int raids;
        double progressSum;
        int maxBacklog;
        double foodCoverageSum;
        int recordedDays;          // 실제로 기록한 날 수(게임 오버로 일찍 끝나면 days보다 작다) — 평균의 분모
        int dungeonsCleared;
        long daysLeftOnClearSum;
        int gameOverDay;           // 게임 오버가 난 날(없으면 0)
        DefeatReason defeat = DefeatReason.None;

        public RunMetrics(int days)
        {
            this.days = days;
            // 1000일의 100 / 500 구간을 실행 길이에 같은 비율로 옮긴다(days=1000이면 정확히 100 / 500).
            boundary1 = days / 10;
            boundary2 = days / 2;
        }

        /// <param name="dayNumber">방금 끝난 날(1부터).</param>
        /// <param name="adventurersBeforeBusiness">그날 영업 개시 직전 모험가 수 max(1, floor(N))(식량 충족률의 분모).</param>
        public void Record(int dayNumber, EconomySimulation sim, NightResult night, BusinessResult business, int adventurersBeforeBusiness)
        {
            int segment = dayNumber <= boundary1 ? 0 : dayNumber <= boundary2 ? 1 : 2;
            recordedDays++;
            daysInSegment[segment]++;
            if (night.Cleared)
            {
                dungeonsCleared++;
                daysLeftOnClearSum += Math.Max(0, sim.Parameters.DungeonDeadlineDays - night.DayInDungeon); // 공략한 날 기준 기한까지 남은 날
            }
            if (night.Defeat != DefeatReason.None && defeat == DefeatReason.None)
            {
                defeat = night.Defeat;
                gameOverDay = dayNumber;
            }
            if (night.Grade == OutcomeGrade.Fail) failsInSegment[segment]++;
            if (night.Grade == OutcomeGrade.GreatSuccess) greatCount++;
            if (night.Raided) raids++;
            progressSum += night.Progress;

            if (dayNumber == 100) dangerDay100 = night.DangerBefore;
            if (dayNumber == 500) dangerDay500 = night.DangerBefore;

            minPopulation = Math.Min(minPopulation, sim.Adventurers.Population);
            minGold = Math.Min(minGold, sim.Shop.Gold);
            maxGold = Math.Max(maxGold, sim.Shop.Gold);
            minGuildGold = Math.Min(minGuildGold, sim.Guild.Gold);
            playerRevenue += business.Market.PlayerRevenue;
            guildRevenue += business.Market.GuildRevenue;
            if (sim.Shop.WarehouseDamaged) daysWarehouseDamaged++;

            int backlog = 0;
            foreach (var raw in ItemIds.Materials) backlog += sim.Guild.BacklogOf(raw);
            maxBacklog = Math.Max(maxBacklog, backlog);

            int rationsBought = business.Market.Sold(ItemId.Rations);
            foodCoverageSum += adventurersBeforeBusiness <= 0 ? 1.0 : Math.Min(1.0, (double)rationsBought / adventurersBeforeBusiness);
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
            Add("avgProgress", recordedDays == 0 ? "na" : Fixed(progressSum / recordedDays));
            Add("defeat", defeat.ToString());
            Add("gameOverDay", gameOverDay.ToString(inv));
            Add("dungeonsCleared", dungeonsCleared.ToString(inv));
            Add("avgDaysLeftOnClear", dungeonsCleared == 0 ? "na" : Fixed((double)daysLeftOnClearSum / dungeonsCleared, "0.00"));
            Add("finalDanger", Fixed(sim.Dungeon.Danger, "0.##"));
            Add("dangerDay100", dangerDay100 < 0 ? "na" : Fixed(dangerDay100, "0.##"));
            Add("dangerDay500", dangerDay500 < 0 ? "na" : Fixed(dangerDay500, "0.##"));
            Add("finalPopulation", Fixed(sim.Adventurers.Population, "0.#"));
            Add("minPopulation", Fixed(minPopulation == double.MaxValue ? sim.Adventurers.Population : minPopulation, "0.#"));
            Add("playerGoldMin", (minGold == long.MaxValue ? sim.Shop.Gold : minGold).ToString(inv));
            Add("playerGoldFinal", sim.Shop.Gold.ToString(inv));
            Add("playerGoldMax", maxGold.ToString(inv));
            Add("playerRevenueTotal", playerRevenue.ToString(inv));
            Add("guildRevenueTotal", guildRevenue.ToString(inv));
            long totalRevenue = playerRevenue + guildRevenue;
            Add("playerShareOfSales", totalRevenue == 0 ? "na" : Fixed((double)playerRevenue / totalRevenue));
            Add("daysWarehouseDamaged", daysWarehouseDamaged.ToString(inv));
            Add("raids", raids.ToString(inv));
            Add("guildGoldMin", (minGuildGold == long.MaxValue ? sim.Guild.Gold : minGuildGold).ToString(inv));
            Add("guildGoldFinal", sim.Guild.Gold.ToString(inv));
            Add("guildBacklogMax", maxBacklog.ToString(inv));
            Add("magicIssuedTotal", sim.MagicIssuedTotal.ToString(inv));
            Add("marketCashFinal", sim.Adventurers.Cash.ToString(inv));
            Add("averageRationCoverage", recordedDays == 0 ? "na" : Fixed(foodCoverageSum / recordedDays));
            return sb.ToString();
        }
    }
}
