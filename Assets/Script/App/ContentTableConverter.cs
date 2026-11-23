using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>변환 결과 묶음. 우선순위 필터를 통과한 사건과 그 사건에 딸린 효과·소문만 들어 있다.</summary>
    public sealed class ContentSpecs
    {
        public EventSpec[] Events { get; }
        public EffectSpec[] Effects { get; }
        public RumourSpec[] Rumours { get; }

        public ContentSpecs(EventSpec[] events, EffectSpec[] effects, RumourSpec[] rumours)
        {
            Events = events;
            Effects = effects;
            Rumours = rumours;
        }
    }

    /// <summary>
    /// <see cref="ContentTable"/>(Data, SO; 표 원문 문자열) → Domain의 <see cref="EventSpec"/>[] · <see cref="EffectSpec"/>[] · <see cref="RumourSpec"/>[].
    /// 한글 이름(효과 종류/대상/방향/유형)은 명시적 switch 표로 enum에 옮기고, 모르는 이름은 어느 행인지 밝혀 예외를 던진다 —
    /// 표에 새 종류가 생겼는데 조용히 None으로 흘러가는 것을 막는다.
    ///
    /// 우선순위 필터: <see cref="ImplementedPriority"/>인 사건만 통과시키고, 탈락한 사건의 효과와 소문 연결은 함께 버린다.
    /// 연결 사건이 전부 탈락한 소문은 버리고, 일부만 탈락했으면 남은 연결만 유지한다.
    /// 효과 종류 필터: <see cref="ImplementedKinds"/>에 없는 종류의 효과는 버린다(사건은 남는다 — 효과가 없는 사건은 사건 레이어가 풀에서 뺀다).
    ///
    /// App 계층 — Data와 Domain을 모두 보는 얇은 변환기.
    /// </summary>
    public static class ContentTableConverter
    {
        /// <summary>
        /// 이번 빌드가 구현하는 우선순위. 다음 빌드(낮음 사건 추가)에서는 이 상수 하나만 바꾸면 된다
        /// (그때는 '높음 이상' 비교로 바꾸거나 필터를 제거한다).
        /// </summary>
        public const EventPriority ImplementedPriority = EventPriority.High;

        /// <summary>
        /// 이번 빌드가 구현하는 효과 종류(기간형 5종 + 효과 없음). 이 밖의 종류는 변환에서 버린다 —
        /// Domain의 <see cref="EventDirector"/>가 구현 밖 종류를 받으면 예외로 거부하기 때문이다. 다음 빌드에서 종류를 구현하면 여기에 더한다.
        /// </summary>
        public static readonly HashSet<EffectKind> ImplementedKinds = new HashSet<EffectKind>
        {
            EffectKind.None,
            EffectKind.MiningYield,
            EffectKind.GuildOutput,
            EffectKind.EquipmentBreakRate,
            EffectKind.ExpeditionFatigue,
            EffectKind.ProductInflow,
        };

        public static ContentSpecs Convert(ContentTable t)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));

            var keptIds = new HashSet<string>();
            var events = new List<EventSpec>();
            foreach (var row in t.Events)
            {
                var priority = ParsePriority(row);
                if (priority != ImplementedPriority) continue;
                keptIds.Add(row.id);
                events.Add(new EventSpec(row.id, priority, EventConditionParser.Parse(row.condition)));
            }

            var effects = new List<EffectSpec>();
            foreach (var row in t.Effects)
            {
                if (!keptIds.Contains(row.eventId)) continue;
                var effect = ToEffect(row);
                if (!ImplementedKinds.Contains(effect.Kind)) continue;
                effects.Add(effect);
            }

            var rumours = new List<RumourSpec>();
            foreach (var row in t.Rumours)
            {
                var linked = new List<string>();
                foreach (var id in row.linkedEventIds)
                    if (keptIds.Contains(id)) linked.Add(id);
                if (linked.Count == 0) continue;
                rumours.Add(new RumourSpec(row.id, row.text, ParseRumourKind(row), linked));
            }

            return new ContentSpecs(events.ToArray(), effects.ToArray(), rumours.ToArray());
        }

        static EventPriority ParsePriority(ContentEventRow row)
        {
            switch (row.priority)
            {
                case "높음": return EventPriority.High;
                case "낮음": return EventPriority.Low;
                default: throw new ArgumentException($"ContentTable 사건 {row.id}: 알 수 없는 우선순위 '{row.priority}'.");
            }
        }

        static RumourKind ParseRumourKind(ContentRumourRow row)
        {
            switch (row.kind)
            {
                case "고정": return RumourKind.Fixed;
                case "기본": return RumourKind.Basic;
                case "품목 혼동": return RumourKind.ItemConfusion;
                default: throw new ArgumentException($"ContentTable 소문 {row.id}: 알 수 없는 유형 '{row.kind}'.");
            }
        }

        static EffectSpec ToEffect(ContentEffectRow row)
        {
            int duration = row.durationDays < 0 ? 0 : row.durationDays; // -1(해당 없음)은 효과 없음 행뿐이다.
            return new EffectSpec(row.eventId, ParseKind(row), ParseTarget(row), ParseDirection(row),
                duration, row.value, row.special);
        }

        static EffectKind ParseKind(ContentEffectRow row)
        {
            switch (row.kind)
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
                default: throw new ArgumentException($"ContentTable 효과 {row.eventId}: 알 수 없는 효과 종류 '{row.kind}'.");
            }
        }

        static EffectDirection ParseDirection(ContentEffectRow row)
        {
            switch (row.direction)
            {
                case "-": return EffectDirection.None;
                case "증가": return EffectDirection.Increase;
                case "감소": return EffectDirection.Decrease;
                default: throw new ArgumentException($"ContentTable 효과 {row.eventId}: 알 수 없는 방향 '{row.direction}'.");
            }
        }

        static EffectTarget ParseTarget(ContentEffectRow row)
        {
            switch (row.target)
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
                default: throw new ArgumentException($"ContentTable 효과 {row.eventId}: 알 수 없는 대상 '{row.target}'.");
            }
        }
    }
}
