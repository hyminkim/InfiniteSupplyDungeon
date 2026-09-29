using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using Sim.Runner.Bots;

namespace Sim.Runner
{
    /// <summary>
    /// 헤드리스 경제 시뮬레이터. 봇이 GameSession의 명령으로만 게임을 N일 굴리고, 하루 한 줄씩 CSV를 남긴다.
    /// 하루: 봇(거래) → OpenBusiness → 봇(정산) → Continue(EndDay). 매일 불변식(골드 보존·NaN·음수)을 검사하고 깨지면 exit 1.
    ///
    ///   dotnet run --project Tools/Sim/Sim.Runner -- --days 1000 --seed 20260911 --bot greedy --out Tools/Sim/out/greedy.csv
    ///
    /// 밸런싱 옵션: --preset spec은 Step 4 이전의 기획서 값(네 손잡이)을 복원한다(--set보다 먼저 적용).
    /// --set Name=Value(반복 가능, 배열은 Name[ItemId]=Value)로 SimulationParameters를 덮어쓰고,
    /// --summary-only는 CSV를 쓰지 않는다. 요약 끝의 `metrics:` 줄은 key=value 목록이라 스크립트가 바로 읽는다.
    /// </summary>
    public static class Program
    {
        const int ExitOk = 0;
        const int ExitViolation = 1;
        const int ExitBadArgs = 2;

        static readonly ItemId[] AllItems = (ItemId[])Enum.GetValues(typeof(ItemId));

        sealed class Options
        {
            public int Days = 365;
            public int Seed = 20260911;
            public string BotName = "greedy";
            public string OutPath;
            public bool SummaryOnly;
            public readonly List<string> Sets = new List<string>();
            public string Preset;
        }

        /// <summary>
        /// 이름 붙은 덮어쓰기 묶음. `spec`은 Step 4 이전의 기획서 값(기본값이 바뀐 네 손잡이)이라 기획서 기준선을 그대로 재현한다.
        /// --set보다 먼저 적용되므로 --set이 이긴다.
        /// </summary>
        static readonly Dictionary<string, string[]> Presets = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["spec"] = new[] { "MarketScale=10000", "DangerReductionOnFail=0", "CompetitorInitialShelf[Rations]=0", "CompetitorShelfDecayRate=0" },
        };

        public static int Main(string[] args)
        {
            // 오류 메시지에 한국어(Domain 검증 문구)가 섞여 나오므로 stderr를 UTF-8로 고정한다.
            Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });

            var options = ParseArgs(args, out string error);
            if (options == null)
            {
                Console.Error.WriteLine(error);
                Console.Error.WriteLine("usage: Sim.Runner [--days N] [--seed S] [--bot idle|buyall|greedy|smart|trader] [--out file.csv] [--summary-only] [--preset spec] [--set Name=Value]...");
                return ExitBadArgs;
            }

            IBot bot = CreateBot(options.BotName);
            if (bot == null)
            {
                Console.Error.WriteLine($"unknown bot '{options.BotName}' (idle|buyall|greedy|smart|trader)");
                return ExitBadArgs;
            }

            var allSets = new List<string>();
            if (options.Preset != null)
            {
                if (!Presets.TryGetValue(options.Preset, out var presetSets))
                {
                    Console.Error.WriteLine($"unknown preset '{options.Preset}' ({string.Join("|", Presets.Keys)})");
                    return ExitBadArgs;
                }
                allSets.AddRange(presetSets); // 프리셋이 먼저, --set이 그 위에 덮는다.
            }
            int presetCount = allSets.Count;
            allSets.AddRange(options.Sets);

            SimulationParameters parameters;
            List<string> applied;
            try
            {
                parameters = ParameterOverrides.Build(allSets, out applied);
                if (options.Preset != null)
                {
                    applied.RemoveRange(0, presetCount); // 프리셋 항목은 이름 하나로 요약해 앞에 붙인다.
                    applied.Insert(0, "preset=" + options.Preset.ToLowerInvariant());
                }
                parameters.Validate();
            }
            catch (ParameterOverrides.OverrideException e)
            {
                Console.Error.WriteLine($"error: {e.Message}");
                Console.Error.WriteLine("valid parameter names:");
                foreach (string name in ParameterOverrides.ValidNames()) Console.Error.WriteLine("  " + name);
                return ExitBadArgs;
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine($"error: invalid parameter combination: {e.Message}");
                return ExitBadArgs;
            }

            try
            {
                return Run(options, bot, parameters, applied);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"FAILED with {e.GetType().Name}: {e.Message}");
                Console.Error.WriteLine(e.StackTrace);
                return ExitViolation;
            }
        }

        static Options ParseArgs(string[] args, out string error)
        {
            var options = new Options();
            error = null;
            for (int i = 0; i < args.Length; i++)
            {
                string key = args[i];
                if (key == "--summary-only") { options.SummaryOnly = true; continue; }
                if (i + 1 >= args.Length) { error = $"missing value for {key}"; return null; }
                string value = args[++i];
                switch (key)
                {
                    case "--days":
                        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out options.Days) || options.Days < 1)
                        { error = $"invalid --days '{value}'"; return null; }
                        break;
                    case "--seed":
                        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out options.Seed))
                        { error = $"invalid --seed '{value}'"; return null; }
                        break;
                    case "--bot":
                        options.BotName = value;
                        break;
                    case "--out":
                        options.OutPath = value;
                        break;
                    case "--set":
                        options.Sets.Add(value);
                        break;
                    case "--preset":
                        options.Preset = value;
                        break;
                    default:
                        error = $"unknown option '{key}'";
                        return null;
                }
            }
            return options;
        }

        static IBot CreateBot(string name)
        {
            switch (name)
            {
                case "idle": return new IdleBot();
                case "buyall": return new BuyAllBot();
                case "greedy": return new GreedyBot();
                case "smart": return new SmartBot();
                case "trader": return new TraderBot();
                default: return null;
            }
        }

        static int Run(Options options, IBot bot, SimulationParameters parameters, List<string> overrides)
        {
            var sim = new EconomySimulation(parameters, new Random(options.Seed));
            var session = new GameSession(sim); // Initialize도 여기서 한다.

            StreamWriter csv = null;
            if (options.OutPath != null && !options.SummaryOnly)
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(options.OutPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                csv = new StreamWriter(options.OutPath, false, new UTF8Encoding(false)) { NewLine = "\n" };
                csv.WriteLine(Header());
            }

            var gradeCounts = new int[3];
            int raids = 0;
            long maxDanger = 0;
            int minPopulation = int.MaxValue;
            long maxAdventurerCash = 0;
            long minPlayerGold = long.MaxValue;
            long maxPlayerGold = 0;
            long playerRevenueTotal = 0;
            long competitorRevenueTotal = 0;
            bool ledgerOk = true;
            var metrics = new RunMetrics(options.Days, sim);
            var researchBeforeTrade = new int[ItemIds.Count];

            try
            {
                for (int i = 0; i < options.Days; i++)
                {
                    // 봇은 세션으로만 움직인다. 러너가 sim을 따로 쥔 것은 CSV·불변식의 숨은 값(위험도·인구·자금·장부)을 읽기 위해서다.
                    while (session.Phase != GamePhase.ShopOps) BotUtil.Require(session.Continue(), "Continue");

                    foreach (var product in ItemIds.Products) researchBeforeTrade[(int)product] = sim.Research.Level(product);
                    var quoteToday = sim.CurrentQuote; // 밤이 지나면 시세표가 바뀌므로 오늘 것을 잡아 둔다.
                    int populationBeforeBusiness = sim.Adventurers.Population;
                    bot.Trade(session);
                    BotUtil.Require(session.OpenBusiness(), "OpenBusiness");
                    var business = sim.LastBusiness;
                    BotUtil.Require(session.Continue(), "Continue");   // Business → Settlement
                    bot.Settle(session);
                    BotUtil.Require(session.Continue(), "Continue");   // Settlement → Night (EndDay)
                    var night = sim.LastNight;

                    gradeCounts[(int)night.Combat.Grade]++;
                    if (night.Combat.RaidTriggered) raids++;
                    maxDanger = Math.Max(maxDanger, night.DangerBefore);
                    minPopulation = Math.Min(minPopulation, sim.Adventurers.Population);
                    maxAdventurerCash = Math.Max(maxAdventurerCash, sim.Adventurers.Cash);
                    minPlayerGold = Math.Min(minPlayerGold, sim.Shop.Gold);
                    maxPlayerGold = Math.Max(maxPlayerGold, sim.Shop.Gold);
                    playerRevenueTotal += business.Purchase.PlayerRevenue;
                    competitorRevenueTotal += business.Purchase.CompetitorRevenue;

                    string violation = CheckInvariants(sim, night, quoteToday);
                    if (violation != null)
                    {
                        ledgerOk = sim.TotalGold == sim.ExpectedTotalGold;
                        csv?.Flush();
                        Console.WriteLine($"INVARIANT VIOLATION on day {night.Day}: {violation}");
                        Console.WriteLine($"days={night.Day} bot={bot.Name} seed={options.Seed} ledger={(ledgerOk ? "OK" : "FAIL")}");
                        return ExitViolation;
                    }

                    metrics.Record(night.Day, sim, night, business, quoteToday, populationBeforeBusiness, researchBeforeTrade);
                    csv?.WriteLine(Row(sim, night, business, quoteToday));
                }
            }
            finally
            {
                csv?.Dispose();
            }

            var inv = CultureInfo.InvariantCulture;
            Console.WriteLine(string.Format(inv,
                "days={0} bot={1} seed={2} playerGold={3} danger={4} population={5} grades=Fail:{6}/Success:{7}/Great:{8} raids={9} ledger={10}",
                options.Days, bot.Name, options.Seed, sim.Shop.Gold, sim.Dungeon.Danger, sim.Adventurers.Population,
                gradeCounts[(int)OutcomeGrade.Fail], gradeCounts[(int)OutcomeGrade.Success], gradeCounts[(int)OutcomeGrade.GreatSuccess],
                raids, ledgerOk ? "OK" : "FAIL"));
            Console.WriteLine(string.Format(inv,
                "  extra: maxDanger={0} minPopulation={1} maxAdventurerCash={2} playerGold[min={3},max={4}] competitorCash={5} adventurerCash={6} " +
                "revenue[player={7},competitor={8}] manaGoldTotal={9} livingCostTotal={10} upkeepPaidTotal={11} expansionSpent={12} researchSpent={13} repairSpent={14}",
                maxDanger, minPopulation, maxAdventurerCash, minPlayerGold, maxPlayerGold, sim.Competitor.Cash, sim.Adventurers.Cash,
                playerRevenueTotal, competitorRevenueTotal, sim.ManaGoldTotal, sim.LivingCostTotal, sim.UpkeepPaidTotal,
                sim.ExpansionSpentTotal, sim.ResearchSpentTotal, sim.RepairSpentTotal));
            Console.WriteLine("  overrides: " + (overrides.Count == 0 ? "none" : string.Join(" ", overrides)));
            Console.WriteLine(metrics.Format(sim));
            return ExitOk;
        }

        // 하루가 끝난 뒤의 불변식. 위반이면 사유 문자열, 정상이면 null.
        static string CheckInvariants(EconomySimulation sim, NightResult night, DailyQuote quoteToday)
        {
            if (sim.TotalGold != sim.ExpectedTotalGold)
                return $"gold not conserved: total={sim.TotalGold} expected={sim.ExpectedTotalGold} (diff {sim.TotalGold - sim.ExpectedTotalGold})";

            if (double.IsNaN(night.Combat.Ratio) || double.IsInfinity(night.Combat.Ratio)) return $"ratio is {night.Combat.Ratio}";
            if (double.IsNaN(night.Combat.CpTotal) || double.IsInfinity(night.Combat.CpTotal)) return $"cpTotal is {night.Combat.CpTotal}";
            if (double.IsNaN(sim.EquipmentBaselineCp) || double.IsInfinity(sim.EquipmentBaselineCp)) return "equipment baseline CP is NaN/Infinity";

            if (sim.Dungeon.Danger < 0) return $"danger negative ({sim.Dungeon.Danger})";
            if (sim.Adventurers.Population < 0) return "population negative";
            if (sim.Adventurers.EquippedWeapons < 0 || sim.Adventurers.EquippedArmors < 0) return "equipment negative";
            if (sim.Adventurers.Cash < 0) return "adventurer cash negative";
            if (sim.Competitor.Cash < 0) return "competitor cash negative";
            if (sim.Shop.Gold < 0) return "player gold negative";

            foreach (var item in AllItems)
            {
                if (quoteToday[item].Price < 1) return $"price of {item} < 1 today";
                if (sim.CurrentQuote[item].Price < 1) return $"price of {item} < 1 tomorrow";
            }
            return null;
        }

        static string Header()
        {
            var sb = new StringBuilder("day,grade,ratio,danger,population,weapons,armors,cpTotal,adventurerCash,playerGold,competitorCash,totalGold,expectedTotalGold,manaGold,livingCost,raid,warehouseDamaged");
            foreach (var item in AllItems) sb.Append(",price_").Append(item);
            foreach (var product in ItemIds.Products) sb.Append(",playerSold_").Append(product);
            foreach (var product in ItemIds.Products) sb.Append(",competitorSold_").Append(product);
            sb.Append(",dangerAfter,populationDelta,playerRevenue,competitorRevenue,upkeepPaid,firedEventId");
            return sb.ToString();
        }

        // day = 방금 끝난 날. danger는 그날 밤 전투에 걸린 값(감소·회복 전), 나머지 상태는 밤이 지난 뒤(=다음 날 아침) 값이다.
        // 시세는 그날 영업에 쓰인 시세(quoteToday)다.
        static string Row(EconomySimulation sim, NightResult night, BusinessResult business, DailyQuote quoteToday)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append(night.Day).Append(',')
              .Append(night.Combat.Grade).Append(',')
              .Append(night.Combat.Ratio.ToString("0.####", inv)).Append(',')
              .Append(night.DangerBefore).Append(',')
              .Append(sim.Adventurers.Population).Append(',')
              .Append(sim.Adventurers.EquippedWeapons).Append(',')
              .Append(sim.Adventurers.EquippedArmors).Append(',')
              .Append(night.Combat.CpTotal.ToString("0.##", inv)).Append(',')
              .Append(sim.Adventurers.Cash).Append(',')
              .Append(sim.Shop.Gold).Append(',')
              .Append(sim.Competitor.Cash).Append(',')
              .Append(sim.TotalGold).Append(',')
              .Append(sim.ExpectedTotalGold).Append(',')
              .Append(night.ManaGold).Append(',')
              .Append(night.LivingCost).Append(',')
              .Append(night.Combat.RaidTriggered ? 1 : 0).Append(',')
              .Append(sim.Shop.WarehouseDamaged ? 1 : 0);
            foreach (var item in AllItems) sb.Append(',').Append(quoteToday[item].Price);
            foreach (var product in ItemIds.Products) sb.Append(',').Append(business.Purchase.PlayerSold[product]);
            foreach (var product in ItemIds.Products) sb.Append(',').Append(business.Purchase.CompetitorSold[product]);
            sb.Append(',').Append(night.DangerAfter)
              .Append(',').Append(night.PopulationDelta)
              .Append(',').Append(business.Purchase.PlayerRevenue)
              .Append(',').Append(business.Purchase.CompetitorRevenue)
              .Append(',').Append(business.UpkeepPaid)
              .Append(',').Append(night.FiredEventId);
            return sb.ToString();
        }
    }
}
