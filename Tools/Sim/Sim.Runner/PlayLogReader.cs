using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using InfiniteSupplyDungeon.Domain;

namespace Sim.Runner
{
    /// <summary>아침 보고 줄(morning)의 값.</summary>
    public sealed class MorningLine
    {
        public long Gold;
        public int WhUsed, WhCap, WhBase;
        public bool Damaged;
        public long RepairCost;
        public int CounterCap, WorkshopUsed, WorkshopCap;
        public int Mana;
        /// <summary>품목별 [창고, 매대, 작업장].</summary>
        public readonly Dictionary<ItemId, int[]> Items = new Dictionary<ItemId, int[]>();
        /// <summary>품목별 (가격, 오늘 더 살 수 있는 수량).</summary>
        public readonly Dictionary<ItemId, (int Price, int Available)> Quote = new Dictionary<ItemId, (int, int)>();

        public int InWarehouse(ItemId item) => Items.TryGetValue(item, out var v) ? v[0] : 0;
        public int OnCounter(ItemId item) => Items.TryGetValue(item, out var v) ? v[1] : 0;
        public int Price(ItemId item) => Quote.TryGetValue(item, out var q) ? q.Price : 0;
    }

    /// <summary>확정 명령 줄(act).</summary>
    public sealed class ActLine
    {
        public string Kind, Phase, Research, Choice;
        public long Cost, Ms;
        /// <summary>FuturesOpen: 배율 × 10, 만기. FuturesChoice: 계약 번호(ContractId).</summary>
        public int Leverage10, Term, ContractId;
        public readonly Dictionary<ItemId, int> Items = new Dictionary<ItemId, int>();
    }

    /// <summary>결산 줄(result).</summary>
    public sealed class ResultLine
    {
        public long Revenue, PurchaseCost, UpkeepPaid, UpkeepUnpaid, OtherCost, Gold;
        /// <summary>완제품별 판매·제작 수량(옛 기록에는 없을 수 있다).</summary>
        public readonly Dictionary<ItemId, int> Sold = new Dictionary<ItemId, int>();
        public readonly Dictionary<ItemId, int> Crafted = new Dictionary<ItemId, int>();
    }

    /// <summary>한 플레이어의 하루: 아침 상태 + 그날의 확정 명령 + 결과.</summary>
    public sealed class PlayerDay
    {
        public int Day;
        public MorningLine Morning;
        public readonly List<ActLine> Acts = new List<ActLine>();
        public ResultLine Result;
        public string Grade;

        public IEnumerable<ActLine> ShopOpsActs => Acts.Where(a => a.Phase == "ShopOps");
        public bool HasOpenBusiness => Acts.Any(a => a.Kind == "OpenBusiness");
    }

    /// <summary>한 판의 기록(header 하나 + 일 목록).</summary>
    public sealed class PlaySessionLog
    {
        public string InstallId, SessionId, Build, Platform, ParamsHash, StartedUtc;
        public int Seed;
        public string Source;
        public readonly List<PlayerDay> Days = new List<PlayerDay>();
        public string EndReason;

        /// <summary>마지막으로 본 날(그만둔 날).</summary>
        public int LastDay => Days.Count == 0 ? 0 : Days.Max(d => d.Day);
    }

    /// <summary>JSONL 플레이 기록을 읽는다. 잘린 마지막 줄·모르는 줄 종류는 건너뛰고 경고 수만 센다.</summary>
    public static class PlayLogReader
    {
        public sealed class Result
        {
            public readonly List<PlaySessionLog> Sessions = new List<PlaySessionLog>();
            public int Warnings;
            public int Files;
        }

        public static Result Read(string path)
        {
            var result = new Result();
            IEnumerable<string> files;
            if (Directory.Exists(path)) files = Directory.GetFiles(path, "*.jsonl", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal);
            else if (File.Exists(path)) files = new[] { path };
            else throw new FileNotFoundException("log path not found: " + path);

            foreach (string file in files)
            {
                result.Files++;
                ReadFile(file, result);
            }
            return result;
        }

        static void ReadFile(string file, Result result)
        {
            PlaySessionLog current = null;
            PlayerDay day = null;
            var days = new Dictionary<int, PlayerDay>();

            foreach (string raw in File.ReadLines(file))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                JsonDocument doc;
                try { doc = JsonDocument.Parse(line); }
                catch (JsonException) { result.Warnings++; continue; } // 잘린 줄

                using (doc)
                {
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("t", out var tEl)) { result.Warnings++; continue; }
                    string t = tEl.GetString();
                    try
                    {
                        if (t == "header")
                        {
                            current = new PlaySessionLog
                            {
                                InstallId = Str(root, "installId"), SessionId = Str(root, "sessionId"), Build = Str(root, "build"),
                                Platform = Str(root, "platform"), ParamsHash = Str(root, "paramsHash"), StartedUtc = Str(root, "startedUtc"),
                                Seed = (int)Int(root, "seed"), Source = file,
                            };
                            result.Sessions.Add(current);
                            days.Clear();
                            day = null;
                            continue;
                        }
                        if (current == null) { result.Warnings++; continue; }

                        switch (t)
                        {
                            case "morning":
                                day = new PlayerDay { Day = (int)Int(root, "day"), Morning = ParseMorning(root) };
                                days[day.Day] = day;
                                current.Days.Add(day);
                                break;
                            case "act":
                                if (days.TryGetValue((int)Int(root, "day"), out var actDay)) actDay.Acts.Add(ParseAct(root));
                                else result.Warnings++;
                                break;
                            case "result":
                                if (days.TryGetValue((int)Int(root, "day"), out var resDay))
                                {
                                    var res = new ResultLine
                                    {
                                        Revenue = Int(root, "revenue"), PurchaseCost = Int(root, "purchaseCost"), UpkeepPaid = Int(root, "upkeepPaid"),
                                        UpkeepUnpaid = Int(root, "upkeepUnpaid"), OtherCost = Int(root, "otherCost"), Gold = Int(root, "gold"),
                                    };
                                    ReadCounts(root, "sold", res.Sold);
                                    ReadCounts(root, "crafted", res.Crafted);
                                    resDay.Result = res;
                                }
                                else result.Warnings++;
                                break;
                            case "night":
                                if (days.TryGetValue((int)Int(root, "day"), out var nightDay)) nightDay.Grade = Str(root, "grade");
                                else result.Warnings++;
                                break;
                            case "end":
                                current.EndReason = Str(root, "reason");
                                break;
                            default:
                                result.Warnings++; // 모르는 종류
                                break;
                        }
                    }
                    catch (Exception e) when (e is KeyNotFoundException || e is InvalidOperationException || e is FormatException || e is ArgumentException)
                    {
                        result.Warnings++; // 필드가 빠졌거나 형식이 다른 줄
                    }
                }
            }
        }

        static MorningLine ParseMorning(JsonElement root)
        {
            var m = new MorningLine
            {
                Gold = Int(root, "gold"),
                WhUsed = (int)Int(root.GetProperty("wh"), "used"),
                WhCap = (int)Int(root.GetProperty("wh"), "cap"),
                WhBase = (int)Int(root.GetProperty("wh"), "base"),
                Damaged = root.GetProperty("wh").GetProperty("damaged").GetBoolean(),
                RepairCost = Int(root.GetProperty("wh"), "repairCost"),
                CounterCap = (int)Int(root.GetProperty("counter"), "cap"),
                WorkshopUsed = (int)Int(root.GetProperty("workshop"), "used"),
                WorkshopCap = (int)Int(root.GetProperty("workshop"), "cap"),
                Mana = root.TryGetProperty("mana", out var mana) ? mana.GetInt32() : 0,
            };
            foreach (var p in root.GetProperty("items").EnumerateObject())
                if (Enum.TryParse(p.Name, out ItemId item))
                    m.Items[item] = p.Value.EnumerateArray().Select(e => e.GetInt32()).ToArray();
            foreach (var p in root.GetProperty("quote").EnumerateObject())
                if (Enum.TryParse(p.Name, out ItemId item))
                {
                    var a = p.Value.EnumerateArray().ToArray();
                    m.Quote[item] = (a[0].GetInt32(), a[1].GetInt32());
                }
            return m;
        }

        static ActLine ParseAct(JsonElement root)
        {
            var a = new ActLine
            {
                Kind = Str(root, "k"), Phase = Str(root, "phase"), Cost = Int(root, "cost"), Ms = Int(root, "ms"),
                Research = root.TryGetProperty("research", out var r) ? r.GetString() : null,
            };
            if (root.TryGetProperty("items", out var items))
                foreach (var p in items.EnumerateObject())
                    if (Enum.TryParse(p.Name, out ItemId item)) a.Items[item] = p.Value.GetInt32();
            if (root.TryGetProperty("lev", out var lev)) a.Leverage10 = lev.GetInt32();
            if (root.TryGetProperty("term", out var term)) a.Term = term.GetInt32();
            if (root.TryGetProperty("cid", out var cid)) a.ContractId = cid.GetInt32();
            a.Choice = Str(root, "choice");
            return a;
        }

        static void ReadCounts(JsonElement root, string name, Dictionary<ItemId, int> into)
        {
            if (!root.TryGetProperty(name, out var obj) || obj.ValueKind != JsonValueKind.Object) return;
            foreach (var p in obj.EnumerateObject())
                if (Enum.TryParse(p.Name, out ItemId item)) into[item] = p.Value.GetInt32();
        }

        static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        static long Int(JsonElement e, string name) => e.GetProperty(name).GetInt64();
    }
}
