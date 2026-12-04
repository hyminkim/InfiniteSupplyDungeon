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
    /// 밸런싱 옵션: --preset spec은 명세 v1.1 기본값 그대로(덮어쓰기 없음)다 — 옛 원본 기획서 값 복원용 프리셋은 v1.1 컷오버에서 폐기했다(--set보다 먼저 적용).
    /// --set Name=Value(반복 가능, 배열은 Name[ItemId]=Value)로 SimulationParameters를 덮어쓰고,
    /// 사건은 기본으로 켜진다: --events <path>는 content.json 경로(기본 Docs/콘텐츠테이블/content.json), --events off는 사건 없이 돌린다(옛 동작).
    /// 사건이 켜져 있으면 CSV 끝에 eventsStarted/eventsActive 열이 붙고 요약에 `events:` 줄이 더해진다.
    ///
    /// 플레이 기록(Tools/PlayLog): --record-log <file.jsonl>은 어떤 봇 실행에도 PlayLogRecorder를 붙여 실제 앱과 같은 형식으로 기록한다.
    ///   dotnet run --project Tools/Sim/Sim.Runner -- --analyze <log dir|file> --profile-out Tools/Sim/out/profile.json [--platform Android] [--player <installId>]
    /// 로 기록을 일 템플릿(profile.json)으로 바꾸고(시뮬레이션은 돌리지 않는다), --bot profile --profile profile.json 이 그 습관을 흉내 낸다.
    /// 재생: --bot replay --log <file.jsonl>은 기록된 한 판을 같은 시드·같은 명령으로 다시 실행해 아침·정산 값을 기록과 대조하고,
    /// 처음 어긋난 날을 `replay: result=DIVERGED day=..` 한 줄로 보고한다(일치하면 `result=MATCH`, 종료 코드 0/1). --set으로 밸런스를 바꿔 같은 행동을 재생할 수도 있다.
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
            public string EventsPath; // null = 기본 content.json, "off" = 사건 끄기
            public string RecordLogPath;
            public string AnalyzePath;
            public string ProfileOutPath;
            public string ProfilePath;
            public string Platform;
            public string Player;
            public string LogPath;
            public int PresentationSeed; // GameSession 연출 시드. 재생에서만 0이 아닐 수 있다.
        }

        /// <summary>
        /// 이름 붙은 덮어쓰기 묶음. `spec`은 덮어쓰기가 없다 — v1.1 기본값이 곧 명세 값이다. 밸런싱 실험용 묶음을 여기에 추가한다.
        /// --set보다 먼저 적용되므로 --set이 이긴다.
        /// </summary>
        static readonly Dictionary<string, string[]> Presets = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["spec"] = new string[0],
        };

        public static int Main(string[] args)
        {
            // 오류 메시지에 한국어(Domain 검증 문구)가 섞여 나오므로 stderr를 UTF-8로 고정한다.
            Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });

            var options = ParseArgs(args, out string error);
            if (options == null)
            {
                Console.Error.WriteLine(error);
                Console.Error.WriteLine("usage: Sim.Runner [--days N] [--seed S] [--bot idle|buyall|greedy|smart|trader|profile|replay] [--profile profile.json] [--record-log file.jsonl] [--log file.jsonl (--bot replay)] [--out file.csv] [--summary-only] [--preset spec] [--events <content.json>|off] [--set Name=Value]...");
                Console.Error.WriteLine("       Sim.Runner --analyze <log dir|file> --profile-out profile.json [--platform X] [--player <installId>]");
                return ExitBadArgs;
            }

            if (options.AnalyzePath != null)
            {
                if (options.ProfileOutPath == null)
                {
                    Console.Error.WriteLine("--analyze requires --profile-out <profile.json>");
                    return ExitBadArgs;
                }
                try { return ProfileBuilder.Analyze(options.AnalyzePath, options.ProfileOutPath, options.Platform, options.Player); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Console.Error.WriteLine($"error: {e.Message}");
                    return ExitBadArgs;
                }
            }

            Profile profile = null;
            if (options.BotName == "profile")
            {
                if (options.ProfilePath == null || !File.Exists(options.ProfilePath))
                {
                    Console.Error.WriteLine($"error: --bot profile needs --profile <profile.json> (got '{options.ProfilePath ?? "none"}')");
                    return ExitBadArgs;
                }
                try { profile = Profile.Load(options.ProfilePath); }
                catch (Exception e) when (e is System.Text.Json.JsonException || e is KeyNotFoundException || e is InvalidOperationException || e is IOException)
                {
                    Console.Error.WriteLine($"error: cannot load profile {options.ProfilePath}: {e.Message}");
                    return ExitBadArgs;
                }
                if (profile.Templates.Count == 0)
                {
                    Console.Error.WriteLine($"error: profile {options.ProfilePath} has no templates");
                    return ExitBadArgs;
                }
            }

            PlaySessionLog replayLog = null;
            if (options.BotName == "replay")
            {
                string loadError = LoadReplayLog(options, out replayLog);
                if (loadError != null)
                {
                    Console.Error.WriteLine("error: " + loadError);
                    return ExitBadArgs;
                }
            }

            IBot bot = replayLog != null ? new ReplayBot(replayLog) : CreateBot(options.BotName, profile, options.Seed);
            if (bot == null)
            {
                Console.Error.WriteLine($"unknown bot '{options.BotName}' (idle|buyall|greedy|smart|trader|profile|replay)");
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

            if (replayLog != null)
            {
                string hash = PlayLogHeader.ComputeParamsHash(parameters);
                if (hash != replayLog.ParamsHash)
                    Console.WriteLine($"WARNING: paramsHash differs (log={replayLog.ParamsHash} sim={hash}); divergence may come from balance changes");
            }

            ContentJsonLoader content = null;
            if (!string.Equals(options.EventsPath, "off", StringComparison.OrdinalIgnoreCase))
            {
                string path = options.EventsPath ?? ContentJsonLoader.DefaultPath();
                if (path == null || !File.Exists(path))
                {
                    Console.Error.WriteLine($"error: content.json not found ({path ?? "repo root unknown"}); pass --events <path> or --events off");
                    return ExitBadArgs;
                }
                try { content = ContentJsonLoader.LoadFile(path); }
                catch (Exception e) when (e is ArgumentException || e is System.Text.Json.JsonException || e is KeyNotFoundException || e is InvalidOperationException || e is IOException)
                {
                    Console.Error.WriteLine($"error: cannot load events from {path}: {e.Message}");
                    return ExitBadArgs;
                }
            }

            try
            {
                return Run(options, bot, parameters, applied, content);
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
                    case "--events":
                        options.EventsPath = value;
                        break;
                    case "--record-log":
                        options.RecordLogPath = value;
                        break;
                    case "--analyze":
                        options.AnalyzePath = value;
                        break;
                    case "--profile-out":
                        options.ProfileOutPath = value;
                        break;
                    case "--profile":
                        options.ProfilePath = value;
                        break;
                    case "--platform":
                        options.Platform = value;
                        break;
                    case "--player":
                        options.Player = value;
                        break;
                    case "--log":
                        options.LogPath = value;
                        break;
                    default:
                        error = $"unknown option '{key}'";
                        return null;
                }
            }
            return options;
        }

        // 재생 로그를 읽어 시드·일수를 옵션에 반영한다. 실패하면 사유 문자열, 성공하면 null.
        static string LoadReplayLog(Options options, out PlaySessionLog log)
        {
            log = null;
            if (options.LogPath == null) return "--bot replay needs --log <file.jsonl>";
            PlayLogReader.Result read;
            try { read = PlayLogReader.Read(options.LogPath); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return $"cannot read log {options.LogPath}: {e.Message}";
            }
            if (read.Sessions.Count == 0) return $"log {options.LogPath} has no session";
            if (read.Sessions.Count > 1)
                Console.WriteLine($"note: log has {read.Sessions.Count} sessions; replaying the first ({read.Sessions[0].SessionId})");

            log = read.Sessions[0];
            int completed = 0;
            foreach (var d in log.Days) if (d.Result != null) completed++;
            if (completed == 0) return $"log {options.LogPath} has no completed day";

            options.Seed = log.Seed;
            options.Days = completed;
            // 시뮬레이터 기록(--record-log)은 연출 시드 0으로 만들어지고, 실제 앱(GameBootstrap)은 시드를 연출 시드로도 쓴다.
            options.PresentationSeed = log.Platform == "Sim" ? 0 : log.Seed;
            return null;
        }

        static IBot CreateBot(string name, Profile profile, int seed)
        {
            switch (name)
            {
                case "idle": return new IdleBot();
                case "buyall": return new BuyAllBot();
                case "greedy": return new GreedyBot();
                case "smart": return new SmartBot();
                case "trader": return new TraderBot();
                case "profile": return new ProfileBot(profile, seed);
                default: return null;
            }
        }

        static int Run(Options options, IBot bot, SimulationParameters parameters, List<string> overrides, ContentJsonLoader content)
        {
            EventDirector director = content?.CreateDirector(parameters);
            var sim = new EconomySimulation(parameters, new Random(options.Seed), null, null, director);
            var session = new GameSession(sim, options.PresentationSeed); // Initialize도 여기서 한다.

            FilePlayLogSink logSink = null;
            PlayLogRecorder recorder = null;
            if (options.RecordLogPath != null)
            {
                logSink = new FilePlayLogSink(options.RecordLogPath);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                recorder = new PlayLogRecorder(session, new PlayLogHeader
                {
                    InstallId = "sim-" + bot.Name,
                    SessionId = "sim-" + bot.Name + "-" + options.Seed.ToString(CultureInfo.InvariantCulture),
                    Build = "sim",
                    Platform = "Sim",
                    Seed = options.Seed,
                    ParamsHash = PlayLogHeader.ComputeParamsHash(parameters),
                    StartedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                }, logSink, () => clock.ElapsedMilliseconds);
            }

            StreamWriter csv = null;
            if (options.OutPath != null && !options.SummaryOnly)
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(options.OutPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                csv = new StreamWriter(options.OutPath, false, new UTF8Encoding(false)) { NewLine = "\n" };
                csv.WriteLine(Header(director != null));
            }

            var replay = bot as ReplayBot;
            var gradeCounts = new int[3];
            int raids = 0;
            double maxDanger = 0;
            double minPopulation = double.MaxValue;
            long maxMarketCash = 0;
            long minPlayerGold = long.MaxValue;
            long maxPlayerGold = 0;
            long playerRevenueTotal = 0;
            long guildRevenueTotal = 0;
            bool ledgerOk = true;
            var metrics = new RunMetrics(options.Days);
            int eventsStartedTotal = 0, daysWithNewEvent = 0, daysWithActiveEvent = 0, maxActiveEvents = 0;

            try
            {
                for (int i = 0; i < options.Days; i++)
                {
                    // 봇은 세션으로만 움직인다. 러너가 sim을 따로 쥔 것은 CSV·불변식의 숨은 값(위험도·인구·자금·길드·장부)을 읽기 위해서다.
                    while (session.Phase != GamePhase.ShopOps) BotUtil.Require(session.Continue(), "Continue");

                    var quoteToday = sim.CurrentQuote; // 밤이 지나면 시세표가 바뀌므로 오늘 것을 잡아 둔다.
                    int adventurersBeforeBusiness = sim.Adventurers.Count;
                    bot.Trade(session);
                    if (replay?.First != null) return ReportReplay(replay, i, options.Days);
                    BotUtil.Require(session.OpenBusiness(), "OpenBusiness");
                    var business = sim.LastBusiness;
                    BotUtil.Require(session.Continue(), "Continue");   // Business → Settlement
                    bot.Settle(session);
                    if (replay?.First != null) return ReportReplay(replay, i, options.Days);
                    BotUtil.Require(session.Continue(), "Continue");   // Settlement → Night (EndDay)
                    var night = sim.LastNight;

                    gradeCounts[(int)night.Grade]++;
                    if (night.Raided) raids++;
                    maxDanger = Math.Max(maxDanger, night.DangerBefore);
                    minPopulation = Math.Min(minPopulation, sim.Adventurers.Population);
                    maxMarketCash = Math.Max(maxMarketCash, sim.Adventurers.Cash);
                    minPlayerGold = Math.Min(minPlayerGold, sim.Shop.Gold);
                    maxPlayerGold = Math.Max(maxPlayerGold, sim.Shop.Gold);
                    playerRevenueTotal += business.Market.PlayerRevenue;
                    guildRevenueTotal += business.Market.GuildRevenue;

                    string violation = CheckInvariants(sim, night, quoteToday);
                    if (violation != null)
                    {
                        ledgerOk = sim.TotalGold == sim.ExpectedTotalGold;
                        csv?.Flush();
                        Console.WriteLine($"INVARIANT VIOLATION on day {night.Day}: {violation}");
                        Console.WriteLine($"days={night.Day} bot={bot.Name} seed={options.Seed} ledger={(ledgerOk ? "OK" : "FAIL")}");
                        recorder?.WriteEnd("violation");
                        return ExitViolation;
                    }

                    metrics.Record(night.Day, sim, night, business, adventurersBeforeBusiness);
                    int eventsStarted = 0, eventsActive = 0;
                    if (director != null)
                    {
                        // 밤이 지난 뒤(=다음 날 아침) 값: 그 아침에 발생한 사건 수와 효과 적용 중인 사건 수. 다른 상태 열과 같은 시점이다.
                        eventsStarted = director.TodayEventIds.Count;
                        eventsActive = director.ActiveEvents.Count;
                        eventsStartedTotal += eventsStarted;
                        if (eventsStarted > 0) daysWithNewEvent++;
                        if (eventsActive > 0) daysWithActiveEvent++;
                        maxActiveEvents = Math.Max(maxActiveEvents, eventsActive);
                    }
                    csv?.WriteLine(Row(sim, night, business, quoteToday) + (director != null ? "," + eventsStarted + "," + eventsActive : ""));
                    // 게임 오버(마을 멸망·수리비 패배)면 모든 명령이 거절되므로 더 돌리지 않는다.
                    if (sim.IsGameOver)
                    {
                        Console.WriteLine($"GAME OVER on day {night.Day}: {sim.Defeat}");
                        break;
                    }
                }
                recorder?.WriteEnd("completed");
                if (replay != null) return ReportReplay(replay, options.Days, options.Days);
            }
            finally
            {
                csv?.Dispose();
                recorder?.Dispose();
                logSink?.Dispose();
            }

            var inv = CultureInfo.InvariantCulture;
            Console.WriteLine(string.Format(inv,
                "days={0} bot={1} seed={2} playerGold={3} danger={4} population={5} grades=Fail:{6}/Success:{7}/Great:{8} raids={9} ledger={10}",
                options.Days, bot.Name, options.Seed, sim.Shop.Gold, sim.Dungeon.Danger, sim.Adventurers.Population,
                gradeCounts[(int)OutcomeGrade.Fail], gradeCounts[(int)OutcomeGrade.Success], gradeCounts[(int)OutcomeGrade.GreatSuccess],
                raids, ledgerOk ? "OK" : "FAIL"));
            Console.WriteLine(string.Format(inv,
                "  extra: maxDanger={0:0.##} minPopulation={1:0.##} maxMarketCash={2} playerGold[min={3},max={4}] guildGold={5} marketCash={6} " +
                "revenue[player={7},guild={8}] magicIssuedTotal={9} maintPaidTotal={10} repairSpent={11}",
                maxDanger, minPopulation, maxMarketCash, minPlayerGold, maxPlayerGold, sim.Guild.Gold, sim.Adventurers.Cash,
                playerRevenueTotal, guildRevenueTotal, sim.MagicIssuedTotal, sim.MaintPaidTotal, sim.RepairSpentTotal));
            Console.WriteLine("  overrides: " + (overrides.Count == 0 ? "none" : string.Join(" ", overrides)));
            Console.WriteLine(metrics.Format(sim));
            if (director != null)
                Console.WriteLine(string.Format(inv,
                    "  events: perDay={0:0.00} daysWithNew={1} activeFrac={2:0.00} maxActive={3} (events={4} rumours={5})",
                    (double)eventsStartedTotal / options.Days, daysWithNewEvent, (double)daysWithActiveEvent / options.Days, maxActiveEvents,
                    content.Events.Length, content.Rumours.Length));
            return ExitOk;
        }

        // 재생 결과 한 줄. checked = 끝까지 맞은 날 수.
        static int ReportReplay(ReplayBot replay, int checkedDays, int totalDays)
        {
            var d = replay.First;
            if (d == null)
            {
                Console.WriteLine($"replay: days={checkedDays}/{totalDays} result=MATCH");
                return ExitOk;
            }
            Console.WriteLine($"replay: result=DIVERGED day={d.Day} phase={d.Phase} field={d.Field} expected={d.Expected} actual={d.Actual}");
            return ExitViolation;
        }

        // 하루가 끝난 뒤의 불변식. 위반이면 사유 문자열, 정상이면 null.
        static string CheckInvariants(EconomySimulation sim, NightResult night, DailyQuote quoteToday)
        {
            if (sim.TotalGold != sim.ExpectedTotalGold)
                return $"gold not conserved: total={sim.TotalGold} expected={sim.ExpectedTotalGold} (diff {sim.TotalGold - sim.ExpectedTotalGold})";

            if (double.IsNaN(night.Progress) || double.IsInfinity(night.Progress)) return $"progress is {night.Progress}";
            if (double.IsNaN(night.Depth) || double.IsInfinity(night.Depth)) return $"depth is {night.Depth}";
            if (double.IsNaN(sim.Dungeon.Danger) || double.IsInfinity(sim.Dungeon.Danger)) return "danger is NaN/Infinity";
            if (double.IsNaN(sim.Adventurers.Population) || double.IsInfinity(sim.Adventurers.Population)) return "population is NaN/Infinity";

            if (sim.Dungeon.Danger < 1) return $"danger below 1 ({sim.Dungeon.Danger})";
            if (sim.Adventurers.Population < 1) return "population below 1";
            if (sim.Adventurers.EquippedWeapons < 0 || sim.Adventurers.EquippedArmors < 0 || sim.Adventurers.HeldPotion < 0) return "equipment/potion negative";
            if (sim.Adventurers.Cash < 0) return "market cash negative";
            if (sim.Guild.Gold < 0) return "guild gold negative";
            if (sim.Shop.Gold < 0) return "player gold negative";

            foreach (var item in AllItems)
            {
                if (quoteToday[item].Price < 1) return $"price of {item} < 1 today";
                if (sim.CurrentQuote[item].Price < 1) return $"price of {item} < 1 tomorrow";
            }
            return null;
        }

        static string Header(bool withEvents)
        {
            var sb = new StringBuilder("day,grade,progress,depth,turns,danger,dangerAfter,hpBefore,hpAfter,dungeon,dayInDungeon,cleared,population,populationDelta,marketCash,weapons,armors,potions,potionsUsed,weaponsBroken,armorsBroken," +
                                       "playerGold,guildGold,totalGold,expectedTotalGold,magicIssuedTotal,raid,warehouseDamaged");
            foreach (var item in AllItems) sb.Append(",price_").Append(item);
            foreach (var product in ItemIds.Products) sb.Append(",playerSold_").Append(product);
            foreach (var product in ItemIds.Products) sb.Append(",guildSold_").Append(product);
            foreach (var product in ItemIds.Products) sb.Append(",guildStock_").Append(product);
            foreach (var raw in ItemIds.Materials) sb.Append(",guildRaw_").Append(raw);
            foreach (var raw in ItemIds.Materials) sb.Append(",guildBacklog_").Append(raw);
            sb.Append(",playerRevenue,guildRevenue,maintPaid");
            if (withEvents) sb.Append(",eventsStarted,eventsActive");
            return sb.ToString();
        }

        // day = 방금 끝난 날. danger는 그날 원정에 쓰인 값(갱신 전), 나머지 상태는 밤이 지난 뒤(=다음 날 아침) 값이다.
        // 시세는 그날 영업에 쓰인 시세(quoteToday)다.
        static string Row(EconomySimulation sim, NightResult night, BusinessResult business, DailyQuote quoteToday)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append(night.Day).Append(',')
              .Append(night.Grade).Append(',')
              .Append(night.Progress.ToString("0.####", inv)).Append(',')
              .Append(night.Depth.ToString("0.##", inv)).Append(',')
              .Append(night.Turns).Append(',')
              .Append(night.DangerBefore.ToString("0.##", inv)).Append(',')
              .Append(night.DangerAfter.ToString("0.##", inv)).Append(',')
              .Append(night.HpBefore.ToString("0.#", inv)).Append(',')
              .Append(night.HpAfter.ToString("0.#", inv)).Append(',')
              .Append(night.DungeonNumber).Append(',')
              .Append(night.DayInDungeon).Append(',')
              .Append(night.Cleared ? 1 : 0).Append(',')
              .Append(sim.Adventurers.Population.ToString("0.#", inv)).Append(',')
              .Append(night.PopulationDelta.ToString("0.#", inv)).Append(',')
              .Append(sim.Adventurers.Cash).Append(',')
              .Append(sim.Adventurers.EquippedWeapons).Append(',')
              .Append(sim.Adventurers.EquippedArmors).Append(',')
              .Append(sim.Adventurers.HeldPotion).Append(',')
              .Append(night.PotionsUsed).Append(',')
              .Append(night.WeaponsBroken).Append(',')
              .Append(night.ArmorsBroken).Append(',')
              .Append(sim.Shop.Gold).Append(',')
              .Append(sim.Guild.Gold).Append(',')
              .Append(sim.TotalGold).Append(',')
              .Append(sim.ExpectedTotalGold).Append(',')
              .Append(sim.MagicIssuedTotal).Append(',')
              .Append(night.Raided ? 1 : 0).Append(',')
              .Append(sim.Shop.WarehouseDamaged ? 1 : 0);
            foreach (var item in AllItems) sb.Append(',').Append(quoteToday[item].Price);
            foreach (var product in ItemIds.Products) sb.Append(',').Append(business.Market.SoldPlayer[(int)product]);
            foreach (var product in ItemIds.Products) sb.Append(',').Append(business.Market.SoldGuild[(int)product]);
            foreach (var product in ItemIds.Products) sb.Append(',').Append(sim.Guild.ProductStockOf(product));
            foreach (var raw in ItemIds.Materials) sb.Append(',').Append(sim.Guild.RawStockOf(raw));
            foreach (var raw in ItemIds.Materials) sb.Append(',').Append(sim.Guild.BacklogOf(raw));
            sb.Append(',').Append(business.Market.PlayerRevenue)
              .Append(',').Append(business.Market.GuildRevenue)
              .Append(',').Append(business.MaintPaid);
            return sb.ToString();
        }
    }
}
