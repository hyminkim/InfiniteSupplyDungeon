using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace Sim.Runner
{
    /// <summary>매입 한 줄의 재생 단계: 그 순간 살 수 있는 최대치(공급·창고 빈 자리·골드 중 최소)의 몇 할을 샀는가.</summary>
    public struct BuyStep
    {
        public ItemId Material;
        public double Fill;
    }

    /// <summary>플레이어-하루 하나를 비율로 굳힌 "일 템플릿". 비모수 — 상관관계를 보존하려고 하루를 통째로 저장한다.</summary>
    public sealed class DayTemplate
    {
        public int DayBucket;
        public double GoldUpkeep;
        public bool Damaged;
        /// <summary>아침 골드 ÷ 수리비. 수리 결정은 이 값만 보고 고른다(수리할지는 "수리비를 감당할 여유"에 달렸다).</summary>
        public double GoldRepair;
        public bool Repaired;
        public bool Discarded;
        public long DecisionMs;
        public readonly Dictionary<ItemId, double> BuyShare = new Dictionary<ItemId, double>();
        public readonly Dictionary<ItemId, double> CraftShare = new Dictionary<ItemId, double>();
        public readonly Dictionary<ItemId, double> DisplayShare = new Dictionary<ItemId, double>();
        public readonly List<string> Research = new List<string>();
        /// <summary>일어난 순서대로의 매입 단계.</summary>
        public readonly List<BuyStep> Buys = new List<BuyStep>();
        /// <summary>그 아침 시세로 본 재료별 가공 마진(완제품 가격 × 산출 ÷ (투입 × 재료 가격)).</summary>
        public readonly Dictionary<ItemId, double> Margin = new Dictionary<ItemId, double>();

        public double Buy(ItemId m) => BuyShare.TryGetValue(m, out var v) ? v : 0;
        public double Craft(ItemId m) => CraftShare.TryGetValue(m, out var v) ? v : 0;
        public double Display(ItemId p) => DisplayShare.TryGetValue(p, out var v) ? v : 0;
    }

    /// <summary>profile.json의 내용(템플릿 목록).</summary>
    public sealed class Profile
    {
        public readonly List<DayTemplate> Templates = new List<DayTemplate>();

        public static Profile Load(string path)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
            int version = doc.RootElement.TryGetProperty("version", out var ver) ? ver.GetInt32() : 0;
            if (version != ProfileBuilder.ProfileVersion)
                throw new InvalidOperationException($"profile version {version} is not supported (need {ProfileBuilder.ProfileVersion}); re-run --analyze");
            var profile = new Profile();
            foreach (var t in doc.RootElement.GetProperty("templates").EnumerateArray())
            {
                var d = new DayTemplate
                {
                    DayBucket = t.GetProperty("dayBucket").GetInt32(),
                    GoldUpkeep = t.GetProperty("goldUpkeep").GetDouble(),
                    Damaged = t.TryGetProperty("damaged", out var dm) && dm.GetBoolean(),
                    GoldRepair = t.TryGetProperty("goldRepair", out var gr) ? gr.GetDouble() : 0,
                    Repaired = t.GetProperty("repaired").GetBoolean(),
                    Discarded = t.GetProperty("discarded").GetBoolean(),
                    DecisionMs = t.TryGetProperty("decisionMs", out var ms) ? ms.GetInt64() : 0,
                };
                Fill(t.GetProperty("buyShare"), d.BuyShare);
                Fill(t.GetProperty("craftShare"), d.CraftShare);
                Fill(t.GetProperty("displayShare"), d.DisplayShare);
                Fill(t.GetProperty("margin"), d.Margin);
                foreach (var step in t.GetProperty("buys").EnumerateArray())
                    if (Enum.TryParse(step.GetProperty("m").GetString(), out ItemId bm))
                        d.Buys.Add(new BuyStep { Material = bm, Fill = step.GetProperty("fill").GetDouble() });
                foreach (var r in t.GetProperty("research").EnumerateArray()) d.Research.Add(r.GetString());
                profile.Templates.Add(d);
            }
            return profile;
        }

        static void Fill(JsonElement obj, Dictionary<ItemId, double> target)
        {
            foreach (var p in obj.EnumerateObject())
                if (Enum.TryParse(p.Name, out ItemId item)) target[item] = p.Value.GetDouble();
        }
    }

    /// <summary>플레이 기록 → 일 템플릿 + 요약. `--analyze`가 쓴다.</summary>
    public static class ProfileBuilder
    {
        const long DefaultUpkeep = 100;
        public const int ProfileVersion = 2;

        public static int DayBucketOf(int day) => day <= 10 ? 0 : day <= 50 ? 1 : 2;

        public static DayTemplate BuildTemplate(PlaySessionLog session, PlayerDay day)
        {
            var m = day.Morning;
            long upkeep = DefaultUpkeep;
            var prev = session.Days.FirstOrDefault(d => d.Day == day.Day - 1);
            if (prev?.Result != null && prev.Result.UpkeepPaid + prev.Result.UpkeepUnpaid > 0)
                upkeep = prev.Result.UpkeepPaid + prev.Result.UpkeepUnpaid;

            var t = new DayTemplate
            {
                DayBucket = DayBucketOf(day.Day),
                GoldUpkeep = (double)m.Gold / upkeep,
                Damaged = m.Damaged,
                GoldRepair = (double)m.Gold / Math.Max(1, m.RepairCost),
            };

            var acts = day.ShopOpsActs.ToList();

            // 마진: 그 아침 시세로 본 가공 이익률(완제품 가격 × 산출 ÷ (투입 × 재료 가격)). 플레이어는 시세를 보고 움직이므로 템플릿 선택에 쓴다.
            foreach (var material in ShopCatalog.CraftMaterials)
            {
                var recipe = RecipeBook.Default.OfMaterial(material);
                double cost = (double)recipe.InputCount * m.Price(material);
                t.Margin[material] = cost > 0 ? m.Price(recipe.Product) * (double)recipe.OutputCount / cost : 0;
            }

            // 그날의 상태를 명령 순서대로 재생하면서 각 결정을 "그 순간의 비율"로 굳힌다.
            long gold = m.Gold;
            int whUsed = m.WhUsed, whCap = m.WhCap;
            var wh = new Dictionary<ItemId, int>();
            var counter = new Dictionary<ItemId, int>();
            var avail = new Dictionary<ItemId, int>();
            foreach (ItemId item in Enum.GetValues(typeof(ItemId)))
            {
                wh[item] = m.InWarehouse(item);
                counter[item] = m.OnCounter(item);
                avail[item] = m.Quote.TryGetValue(item, out var qq) ? qq.Available : 0;
            }

            var spentOn = new Dictionary<ItemId, double>();
            var craftUsed = new Dictionary<ItemId, int>();
            var craftBase = new Dictionary<ItemId, int>();
            var shown = new Dictionary<ItemId, double>(); // 마지막 진열 결정의 비율
            foreach (var a in acts)
            {
                switch (a.Kind)
                {
                    case "Display":
                    case "CounterNow":
                        foreach (var kv in a.Items)
                        {
                            int stock = wh[kv.Key] + counter[kv.Key];
                            shown[kv.Key] = stock > 0 ? Clamp01((double)kv.Value / stock) : 0;
                            int delta = kv.Value - counter[kv.Key];
                            counter[kv.Key] = kv.Value;
                            wh[kv.Key] -= delta;
                            whUsed -= delta;
                        }
                        break;
                    case "Buy":
                        foreach (var kv in a.Items)
                        {
                            int price = m.Price(kv.Key);
                            long maxBuyable = Math.Min(Math.Min(avail[kv.Key], Math.Max(0, whCap - whUsed)), price > 0 ? gold / price : 0);
                            if (maxBuyable > 0)
                                t.Buys.Add(new BuyStep { Material = kv.Key, Fill = Clamp01((double)kv.Value / maxBuyable) });
                            wh[kv.Key] += kv.Value;
                            whUsed += kv.Value;
                            gold -= (long)kv.Value * price;
                            avail[kv.Key] -= kv.Value;
                            spentOn[kv.Key] = (spentOn.TryGetValue(kv.Key, out var sp) ? sp : 0) + (double)kv.Value * price;
                        }
                        break;
                    case "Craft":
                        foreach (var kv in a.Items)
                        {
                            if (!craftBase.ContainsKey(kv.Key)) craftBase[kv.Key] = wh[kv.Key];
                            craftUsed[kv.Key] = (craftUsed.TryGetValue(kv.Key, out var cu) ? cu : 0) + kv.Value;
                            wh[kv.Key] -= kv.Value;
                            whUsed -= kv.Value;
                        }
                        break;
                    case "Discard":
                        foreach (var kv in a.Items) { wh[kv.Key] -= kv.Value; whUsed -= kv.Value; }
                        break;
                    case "Repair":
                        gold -= a.Cost;
                        whCap = m.WhBase;
                        break;
                }
            }

            // 요약용: 재료별 지출 / 아침 골드.
            foreach (var material in ShopCatalog.TradeMaterials)
                t.BuyShare[material] = m.Gold > 0 ? Clamp01((spentOn.TryGetValue(material, out var sp2) ? sp2 : 0) / m.Gold) : 0;

            // 제작: 작업장에 넣은 재료 / 첫 제작 순간의 창고 재고.
            foreach (var material in ShopCatalog.CraftMaterials)
            {
                int baseStock = craftBase.TryGetValue(material, out var cb) ? cb : 0;
                int used = craftUsed.TryGetValue(material, out var cu2) ? cu2 : 0;
                t.CraftShare[material] = baseStock > 0 ? Clamp01((double)used / baseStock) : 0;
            }

            // 진열: 진열 결정이 있었으면 그 순간의 비율, 없으면 아침 매대 비율 그대로.
            foreach (var product in ItemIds.Products)
            {
                int stock = m.InWarehouse(product) + m.OnCounter(product);
                t.DisplayShare[product] = shown.TryGetValue(product, out var sh) ? sh : stock > 0 ? Clamp01((double)m.OnCounter(product) / stock) : 0;
            }

            t.Repaired = acts.Any(a => a.Kind == "Repair");
            t.Discarded = acts.Any(a => a.Kind == "Discard");
            foreach (var a in acts.Where(a => a.Kind == "Research" && a.Research != null)) t.Research.Add(a.Research);
            var open = day.Acts.FirstOrDefault(a => a.Kind == "OpenBusiness");
            t.DecisionMs = open?.Ms ?? 0;
            return t;
        }

        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;

        /// <summary>--analyze: 기록을 읽어 profile.json을 쓰고 사람이 읽는 요약을 stdout에 낸다.</summary>
        public static int Analyze(string path, string profileOut, string platform, string player)
        {
            var read = PlayLogReader.Read(path);
            var sessions = read.Sessions
                .Where(s => platform == null || string.Equals(s.Platform, platform, StringComparison.OrdinalIgnoreCase))
                .Where(s => player == null || s.InstallId == player)
                .ToList();

            var templates = new List<DayTemplate>();
            foreach (var s in sessions)
                foreach (var d in s.Days)
                    if (d.Morning != null && d.HasOpenBusiness) // 영업 개시까지 간 날만 — 중간에 앱을 끈 날은 "아무것도 안 한 날"로 오해된다.
                        templates.Add(BuildTemplate(s, d));

            var inv = CultureInfo.InvariantCulture;
            int players = sessions.Select(s => s.InstallId).Distinct().Count();
            var lastDays = sessions.Select(s => s.LastDay).OrderBy(x => x).ToList();
            double Median(List<int> xs) => xs.Count == 0 ? 0 : xs.Count % 2 == 1 ? xs[xs.Count / 2] : (xs[xs.Count / 2 - 1] + xs[xs.Count / 2]) / 2.0;

            var decisionSec = new double[3];
            var decisionN = new int[3];
            foreach (var t in templates)
                { decisionSec[t.DayBucket] += t.DecisionMs / 1000.0; decisionN[t.DayBucket]++; }

            var meanBuy = new Dictionary<ItemId, double>();
            foreach (var material in ShopCatalog.TradeMaterials)
                meanBuy[material] = templates.Count == 0 ? 0 : templates.Average(t => t.Buy(material));

            int damagedDays = templates.Count(t => t.Damaged);
            int repairedDays = templates.Count(t => t.Damaged && t.Repaired);
            var researchCounts = templates.SelectMany(t => t.Research).GroupBy(r => r).OrderBy(g => g.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Count());

            // profile.json
            string dir = Path.GetDirectoryName(Path.GetFullPath(profileOut));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var stream = new FileStream(profileOut, FileMode.Create))
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
            {
                w.WriteStartObject();
                w.WriteNumber("version", ProfileVersion);
                w.WriteNumber("sourceSessions", sessions.Count);
                w.WriteNumber("players", players);
                w.WriteStartArray("templates");
                foreach (var t in templates)
                {
                    w.WriteStartObject();
                    w.WriteNumber("dayBucket", t.DayBucket);
                    w.WriteNumber("goldUpkeep", Math.Round(t.GoldUpkeep, 4));
                    w.WriteBoolean("damaged", t.Damaged);
                    w.WriteNumber("goldRepair", Math.Round(t.GoldRepair, 4));
                    WriteShares(w, "buyShare", t.BuyShare);
                    WriteShares(w, "craftShare", t.CraftShare);
                    WriteShares(w, "displayShare", t.DisplayShare);
                    WriteShares(w, "margin", t.Margin);
                    w.WriteStartArray("buys");
                    foreach (var step in t.Buys)
                    {
                        w.WriteStartObject();
                        w.WriteString("m", step.Material.ToString());
                        w.WriteNumber("fill", Math.Round(step.Fill, 4));
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteBoolean("repaired", t.Repaired);
                    w.WriteStartArray("research");
                    foreach (string r in t.Research) w.WriteStringValue(r);
                    w.WriteEndArray();
                    w.WriteBoolean("discarded", t.Discarded);
                    w.WriteNumber("decisionMs", t.DecisionMs);
                    w.WriteEndObject();
                }
                w.WriteEndArray();

                w.WriteStartObject("summary");
                w.WriteNumber("templates", templates.Count);
                w.WriteNumber("lastDayMin", lastDays.Count == 0 ? 0 : lastDays.First());
                w.WriteNumber("lastDayMedian", Median(lastDays));
                w.WriteNumber("lastDayMax", lastDays.Count == 0 ? 0 : lastDays.Last());
                foreach (int n in new[] { 10, 30, 50, 100 }) w.WriteNumber("sessionsReachingDay" + n, lastDays.Count(x => x >= n));
                w.WriteNumber("damagedDays", damagedDays);
                w.WriteNumber("repairedWhenDamaged", repairedDays);
                w.WriteStartObject("meanBuyShare");
                foreach (var kv in meanBuy) w.WriteNumber(kv.Key.ToString(), Math.Round(kv.Value, 4));
                w.WriteEndObject();
                w.WriteStartObject("researchCounts");
                foreach (var kv in researchCounts) w.WriteNumber(kv.Key, kv.Value);
                w.WriteEndObject();
                w.WriteEndObject();

                w.WriteEndObject();
            }

            // 사람이 읽는 요약
            Console.WriteLine($"analyzed {read.Files} file(s): sessions={sessions.Count} players={players} templates={templates.Count} (skipped warnings={read.Warnings})");
            if (lastDays.Count > 0)
                Console.WriteLine(string.Format(inv, "quit day: min={0} median={1:0.#} max={2}; sessions reaching day10={3} day30={4} day50={5} day100={6}",
                    lastDays.First(), Median(lastDays), lastDays.Last(),
                    lastDays.Count(x => x >= 10), lastDays.Count(x => x >= 30), lastDays.Count(x => x >= 50), lastDays.Count(x => x >= 100)));
            string[] bucketNames = { "day1-10", "day11-50", "day51+" };
            for (int b = 0; b < 3; b++)
                Console.WriteLine(string.Format(inv, "ShopOps decision seconds per day [{0}]: mean={1} (n={2})", bucketNames[b],
                    decisionN[b] == 0 ? "-" : (decisionSec[b] / decisionN[b]).ToString("0.000", inv), decisionN[b]));
            Console.WriteLine("mean buyShare: " + string.Join(" ", meanBuy.Select(kv => kv.Key + "=" + kv.Value.ToString("0.000", inv))));
            Console.WriteLine(damagedDays == 0 ? "repair rate when damaged: n/a (no damaged mornings)"
                : string.Format(inv, "repair rate when damaged: {0:0.00} ({1}/{2})", (double)repairedDays / damagedDays, repairedDays, damagedDays));
            Console.WriteLine("research usage: " + (researchCounts.Count == 0 ? "none" : string.Join(" ", researchCounts.Select(kv => kv.Key + "=" + kv.Value))));
            Console.WriteLine("profile written: " + profileOut);
            return 0;
        }

        static void WriteShares(Utf8JsonWriter w, string name, Dictionary<ItemId, double> shares)
        {
            w.WriteStartObject(name);
            foreach (var kv in shares) w.WriteNumber(kv.Key.ToString(), Math.Round(kv.Value, 4));
            w.WriteEndObject();
        }
    }
}
