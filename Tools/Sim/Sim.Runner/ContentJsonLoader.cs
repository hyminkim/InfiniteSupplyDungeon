using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using InfiniteSupplyDungeon.Domain;

namespace Sim.Runner
{
    /// <summary>
    /// Docs/콘텐츠테이블/content.json → Domain의 EventSpec/EffectSpec/RumourSpec. Unity 어셈블리를 못 쓰는 헤드리스 도구용 순수 C# 로더다.
    /// Assets/Script/App/ContentTableConverter와 같은 규칙을 그대로 따라야 한다(거울): 우선순위 '높음'(ImplementedPriority) 사건만 통과,
    /// 구현된 효과 종류 5종 + 없음(ImplementedKinds)만 통과, 탈락한 사건의 효과·소문 연결은 버리고 연결이 하나도 안 남은 소문은 버린다,
    /// 모르는 이름은 예외, durationDays -1은 0으로. 변환기의 한글 이름 표나 필터가 바뀌면 여기도 같이 바꾼다 —
    /// 어긋남은 Sim.Tests의 ContentJsonLoaderTests가 출하된 content.json으로 잡는다.
    /// </summary>
    public sealed class ContentJsonLoader
    {
        public EventSpec[] Events { get; }
        public EffectSpec[] Effects { get; }
        public RumourSpec[] Rumours { get; }

        ContentJsonLoader(EventSpec[] events, EffectSpec[] effects, RumourSpec[] rumours)
        {
            Events = events;
            Effects = effects;
            Rumours = rumours;
        }

        const EventPriority ImplementedPriority = EventPriority.High;

        static bool IsImplemented(EffectKind k)
        {
            return k == EffectKind.None || k == EffectKind.MiningYield || k == EffectKind.GuildOutput
                || k == EffectKind.EquipmentBreakRate || k == EffectKind.ExpeditionFatigue || k == EffectKind.ProductInflow;
        }

        public EventDirector CreateDirector(SimulationParameters parameters)
        {
            return new EventDirector(Events, Effects, Rumours, parameters);
        }

        /// <summary>저장소 루트(Assets와 Tools 폴더가 함께 있는 가장 가까운 상위 폴더)를 찾는다. 못 찾으면 null.</summary>
        public static string FindRepoRoot()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    if (Directory.Exists(Path.Combine(dir.FullName, "Assets")) && Directory.Exists(Path.Combine(dir.FullName, "Tools")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        public static string DefaultPath()
        {
            string root = FindRepoRoot();
            return root == null ? null : Path.Combine(root, "Docs", "콘텐츠테이블", "content.json");
        }

        public static ContentJsonLoader LoadFile(string path)
        {
            return Parse(File.ReadAllText(path, Encoding.UTF8));
        }

        public static ContentJsonLoader Parse(string json)
        {
            using (var doc = JsonDocument.Parse(json))
            {
                var root = doc.RootElement;

                var keptIds = new HashSet<string>();
                var events = new List<EventSpec>();
                foreach (var row in root.GetProperty("events").EnumerateArray())
                {
                    string id = Str(row, "id");
                    var priority = ParsePriority(id, Str(row, "priority"));
                    if (priority != ImplementedPriority) continue;
                    keptIds.Add(id);
                    events.Add(new EventSpec(id, priority, EventConditionParser.Parse(Str(row, "condition"))));
                }

                var effects = new List<EffectSpec>();
                foreach (var row in root.GetProperty("effects").EnumerateArray())
                {
                    string eventId = Str(row, "eventId");
                    if (!keptIds.Contains(eventId)) continue;
                    int duration = row.GetProperty("durationDays").GetInt32();
                    if (duration < 0) duration = 0;
                    var effect = new EffectSpec(eventId, ParseKind(eventId, Str(row, "kind")), ParseTarget(eventId, Str(row, "target")),
                        ParseDirection(eventId, Str(row, "direction")), duration, (float)row.GetProperty("value").GetDouble(), Str(row, "special"));
                    if (!IsImplemented(effect.Kind)) continue;
                    effects.Add(effect);
                }

                var rumours = new List<RumourSpec>();
                foreach (var row in root.GetProperty("rumours").EnumerateArray())
                {
                    string id = Str(row, "id");
                    var linked = new List<string>();
                    foreach (var link in row.GetProperty("linkedEventIds").EnumerateArray())
                        if (keptIds.Contains(link.GetString())) linked.Add(link.GetString());
                    if (linked.Count == 0) continue;
                    rumours.Add(new RumourSpec(id, Str(row, "text"), ParseRumourKind(id, Str(row, "kind")), linked));
                }

                return new ContentJsonLoader(events.ToArray(), effects.ToArray(), rumours.ToArray());
            }
        }

        static string Str(JsonElement row, string name)
        {
            var v = row.GetProperty(name);
            return v.ValueKind == JsonValueKind.Null ? "" : v.GetString();
        }

        static EventPriority ParsePriority(string id, string s)
        {
            switch (s)
            {
                case "높음": return EventPriority.High;
                case "낮음": return EventPriority.Low;
                default: throw new ArgumentException($"content.json 사건 {id}: 알 수 없는 우선순위 '{s}'.");
            }
        }

        static RumourKind ParseRumourKind(string id, string s)
        {
            switch (s)
            {
                case "고정": return RumourKind.Fixed;
                case "기본": return RumourKind.Basic;
                case "품목 혼동": return RumourKind.ItemConfusion;
                default: throw new ArgumentException($"content.json 소문 {id}: 알 수 없는 유형 '{s}'.");
            }
        }

        static EffectKind ParseKind(string id, string s)
        {
            switch (s)
            {
                case "없음": return EffectKind.None;
                case "채굴량": return EffectKind.MiningYield;
                case "길드 생산량":
                case "길드 쿼터 비율": return EffectKind.GuildOutput; // 옛 이름도 받는다(구 데이터 호환)
                case "장비 파손율": return EffectKind.EquipmentBreakRate;
                case "원정 피로도": return EffectKind.ExpeditionFatigue;
                case "완제품 유입량": return EffectKind.ProductInflow;
                case "위험도 회복량": return EffectKind.DangerRecovery;
                case "마석 환전가": return EffectKind.MagicStoneExchangeRate;
                case "인구 성장률": return EffectKind.PopulationGrowth;
                case "구매 우선순위": return EffectKind.PurchasePriority;
                case "던전 위험도": return EffectKind.DungeonDanger;
                case "모험가 인구": return EffectKind.AdventurerPopulation;
                case "모험가 보유 자금": return EffectKind.AdventurerFunds;
                case "길드 보유 골드": return EffectKind.GuildGold;
                default: throw new ArgumentException($"content.json 효과 {id}: 알 수 없는 효과 종류 '{s}'.");
            }
        }

        static EffectDirection ParseDirection(string id, string s)
        {
            switch (s)
            {
                case "-": return EffectDirection.None;
                case "증가": return EffectDirection.Increase;
                case "감소": return EffectDirection.Decrease;
                default: throw new ArgumentException($"content.json 효과 {id}: 알 수 없는 방향 '{s}'.");
            }
        }

        static EffectTarget ParseTarget(string id, string s)
        {
            switch (s)
            {
                case "-": return EffectTarget.OfScope(EffectScope.None);
                case "철광석": return EffectTarget.OfItem(ItemId.IronOre);
                case "가죽": return EffectTarget.OfItem(ItemId.Leather);
                case "약초": return EffectTarget.OfItem(ItemId.Herb);
                case "고기": return EffectTarget.OfItem(ItemId.Foodstuff); // 표의 '고기'는 코드의 식재료(Foodstuff)다.
                case "철검": return EffectTarget.OfItem(ItemId.IronSword);
                case "가죽 갑옷": return EffectTarget.OfItem(ItemId.LeatherArmor);
                case "체력 포션": return EffectTarget.OfItem(ItemId.Potion);
                case "보급 식량": return EffectTarget.OfItem(ItemId.Rations);
                case "마석": return EffectTarget.OfItem(ItemId.ManaStone);
                case "원정": return EffectTarget.OfScope(EffectScope.Expedition);
                case "던전": return EffectTarget.OfScope(EffectScope.Dungeon);
                case "모험가": return EffectTarget.OfScope(EffectScope.Adventurers);
                case "길드": return EffectTarget.OfScope(EffectScope.Guild);
                default: throw new ArgumentException($"content.json 효과 {id}: 알 수 없는 대상 '{s}'.");
            }
        }
    }
}
