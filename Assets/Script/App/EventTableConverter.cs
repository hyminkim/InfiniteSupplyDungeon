using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// <see cref="EventTable"/>(Data, SO) → Domain의 <see cref="NewsPhraseEntry"/>[] · <see cref="EventDefinitionData"/>[] 변환.
    /// Domain이 쓰는 번호는 목록 인덱스다 — PhraseId = phrases의 인덱스, EventId = events의 인덱스. 이벤트가 문자열 id로
    /// 참조한 문구는 여기서 인덱스로 풀린다(모르는 id면 이벤트와 문구 이름을 밝혀 ArgumentException).
    ///
    /// App 계층 — Data와 Domain을 모두 보는 얇은 변환기.
    /// </summary>
    public static class EventTableConverter
    {
        public static NewsPhraseEntry[] ToNewsPhrases(EventTable t)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));

            var result = new NewsPhraseEntry[t.Phrases.Count];
            for (int i = 0; i < result.Length; i++)
            {
                var phrase = t.Phrases[i];
                if (phrase == null) throw new ArgumentException($"EventTable.phrases[{i}]가 비어 있다.");
                result[i] = new NewsPhraseEntry(i, phrase.source, phrase.topics);
            }
            return result;
        }

        public static EventDefinitionData[] ToEventDefinitions(EventTable t)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));

            // 문구 id → 인덱스. 중복 id는 앞의 것이 이긴다(중복은 EventTable.OnValidate가 경고한다).
            var indexOf = new Dictionary<string, int>();
            for (int i = 0; i < t.Phrases.Count; i++)
            {
                var id = t.Phrases[i]?.id;
                if (!string.IsNullOrEmpty(id) && !indexOf.ContainsKey(id)) indexOf.Add(id, i);
            }

            var result = new EventDefinitionData[t.Events.Count];
            for (int i = 0; i < result.Length; i++)
            {
                var evt = t.Events[i];
                if (evt == null) throw new ArgumentException($"EventTable.events[{i}]가 비어 있다.");

                result[i] = new EventDefinitionData(i, evt.variable, evt.targetItem, evt.intensityPercent, evt.durationTurns,
                    Resolve(evt, evt.phraseIds, indexOf), Resolve(evt, evt.ambiguousPhraseIds, indexOf));
            }
            return result;
        }

        static int[] Resolve(EventDefinition evt, List<string> phraseIds, Dictionary<string, int> indexOf)
        {
            if (phraseIds == null) return Array.Empty<int>();

            var resolved = new int[phraseIds.Count];
            for (int i = 0; i < resolved.Length; i++)
            {
                if (!indexOf.TryGetValue(phraseIds[i] ?? "", out resolved[i]))
                    throw new ArgumentException($"이벤트 '{evt.id}'가 존재하지 않는 문구 id '{phraseIds[i]}'를 참조한다.");
            }
            return resolved;
        }
    }
}
