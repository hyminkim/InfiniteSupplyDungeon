using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 사건 1건의 정의(사건.xlsx 한 행). 이름·카테고리·비고는 엔진이 쓰지 않으므로 싣지 않는다.
    /// 효과는 <see cref="EffectSpec"/>이 EventId로 가리키고, 소문은 <see cref="RumourSpec"/>이 가리킨다.
    ///
    /// Domain 계층 — 불변 데이터. ScriptableObject를 모른다(변환은 App의 ContentTableConverter).
    /// </summary>
    public sealed class EventSpec
    {
        public string Id { get; }
        public EventPriority Priority { get; }
        public IReadOnlyList<EventCondition> Conditions { get; }

        public EventSpec(string id, EventPriority priority, IReadOnlyList<EventCondition> conditions)
        {
            Id = id;
            Priority = priority;
            Conditions = conditions ?? Array.Empty<EventCondition>();
        }
    }

    /// <summary>
    /// 사건 효과 1건(사건 효과.xlsx 한 행). <see cref="Value"/>는 부호 있는 비율(-0.10 = -10%).
    /// 즉시형은 <see cref="DurationDays"/> = 0.
    /// </summary>
    public sealed class EffectSpec
    {
        public string EventId { get; }
        public EffectKind Kind { get; }
        public EffectTarget Target { get; }
        public EffectDirection Direction { get; }
        /// <summary>적용 기간(일). 0 = 즉시. 효과 없음(None)도 0.</summary>
        public int DurationDays { get; }
        public float Value { get; }
        public string Special { get; }

        public EffectSpec(string eventId, EffectKind kind, EffectTarget target, EffectDirection direction,
            int durationDays, float value, string special)
        {
            EventId = eventId;
            Kind = kind;
            Target = target;
            Direction = direction;
            DurationDays = durationDays;
            Value = value;
            Special = special ?? "";
        }
    }

    /// <summary>
    /// 소문 1건. <see cref="Text"/>의 {마을 이름}/{가게 이름} 자리표시자는 그대로 둔다(표시 계층이 채운다).
    /// <see cref="LinkedEventIds"/>는 이 소문이 가리킬 수 있는 사건들 — 플레이어에게 노출하면 안 되는 정보다.
    /// </summary>
    public sealed class RumourSpec
    {
        public string Id { get; }
        public string Text { get; }
        public RumourKind Kind { get; }
        public IReadOnlyList<string> LinkedEventIds { get; }

        public RumourSpec(string id, string text, RumourKind kind, IReadOnlyList<string> linkedEventIds)
        {
            Id = id;
            Text = text;
            Kind = kind;
            LinkedEventIds = linkedEventIds ?? Array.Empty<string>();
        }
    }
}
