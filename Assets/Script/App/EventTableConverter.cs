using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// EventTable(Data, SO)의 문구 풀 / 이벤트 정의를 Domain이 받는 순수 struct 배열로 바꾼다.
    ///
    /// App 계층 — Data와 Domain을 둘 다 참조할 수 있는 유일한 지점(스크립트 구조 §④ 규칙).
    /// </summary>
    public static class EventTableConverter
    {
        public static NewsPhraseEntry[] ToNewsPhrases(this EventTable table)
        {
            if (table == null) return System.Array.Empty<NewsPhraseEntry>();

            var phrases = table.Phrases;
            var result = new NewsPhraseEntry[phrases.Count];
            for (int i = 0; i < phrases.Count; i++)
            {
                var phrase = phrases[i];
                // null 항목은 건너뛰되 인덱스는 유지한다 — 리스트 인덱스가 곧 PhraseId이므로,
                // 자리를 그대로 두지 않고 건너뛰면 뒤 항목의 id가 밀려서 Presentation이 엉뚱한
                // 문구를 그리게 된다. null이면 절대 선택되지 않는 NewsTopic.None으로 채워
                // 자리만 채운다.
                result[i] = phrase == null
                    ? new NewsPhraseEntry(i, NewsTopic.None)
                    : new NewsPhraseEntry(i, phrase.topics);
            }
            return result;
        }

        /// <summary>
        /// EventTable.events를 EventScheduler가 받는 순수 struct 배열로 바꾼다. 리스트 인덱스가
        /// 그대로 EventDefinitionData.EventId가 된다(EventScheduler.FiredEventId로 노출되는 값이라
        /// 로그·디버깅에서 "몇 번 이벤트인지"를 가리키는 유일한 단서다).
        /// </summary>
        public static EventDefinitionData[] ToEventDefinitions(this EventTable table)
        {
            if (table == null) return Array.Empty<EventDefinitionData>();

            var events = table.Events;
            var phrases = table.Phrases;
            var result = new EventDefinitionData[events.Count];
            var phraseIdBuffer = new List<int>();

            for (int i = 0; i < events.Count; i++)
            {
                var evt = events[i];

                if (evt == null)
                {
                    // null 항목은 건너뛰되 인덱스는 유지한다 — ToNewsPhrases와 같은 이유다.
                    // 여기서는 "절대 선택되지 않는" 토픽 플래그가 없으므로(EventScheduler는
                    // definitions.Length 전체에서 균등 추첨한다), 대신 아무 효과가 없는 자리표
                    // (IntensityPercent = 0, DurationTurns = 1)로 채운다. 뽑히더라도 공급/수요/위험도
                    // 어디에도 영향을 주지 않는 no-op 발동 1턴으로 끝난다 — 조용히 무해하다.
                    result[i] = new EventDefinitionData(i, ShockVariable.Supply, ItemId.IronOre, 0, 1, null);
                    continue;
                }

                var variable = ToShockVariable(evt.affectedVariable);

                // ★ intensity는 Data에서 float다. Domain은 결정성을 위해 전부 정수 연산이라
                // (1000일 누적하면 float 오차가 실행마다 갈라질 수 있다), 여기서 반올림해 int
                // 퍼센트로 확정한다 — Domain에 들어간 뒤로는 두 번 다시 float를 보지 않는다.
                int intensityPercent = (int)Math.Round(evt.intensity);

                // 데이터 오입력(0 이하)이 그대로 생성자로 가면 ArgumentOutOfRangeException으로
                // 게임이 죽는다. 기획 데이터가 죽음의 원인이 되면 안 되므로 여기서 1로 클램프한다.
                int durationTurns = Math.Max(1, evt.durationTurns);

                phraseIdBuffer.Clear();
                foreach (var phraseId in evt.phraseIds)
                {
                    int index = IndexOfPhrase(phrases, phraseId);
                    // 존재하지 않는 문구 id는 건너뛰고 계속 진행한다 — 데이터 오타 하나 때문에
                    // 이벤트 전체를 못 쓰게 만들 이유가 없다(OnValidate가 이미 편집기에서 경고한다).
                    if (index >= 0) phraseIdBuffer.Add(index);
                }

                result[i] = new EventDefinitionData(
                    i, variable, evt.targetItem, intensityPercent, durationTurns, phraseIdBuffer.ToArray());
            }

            return result;
        }

        // AffectedVariable(Data)과 ShockVariable(Domain)은 나란한 값을 갖는 별개의 enum이다.
        // (int)로 그냥 캐스팅하지 않고 명시적으로 switch하는 이유: 둘 중 한쪽에 항목을 끼워 넣어
        // 순서가 바뀌어도 캐스팅은 컴파일 에러 없이 조용히 다른 값으로 재매핑된다 — switch는
        // 매핑이 깨지면 default에서 즉시 터진다.
        static ShockVariable ToShockVariable(AffectedVariable variable)
        {
            switch (variable)
            {
                case AffectedVariable.Supply: return ShockVariable.Supply;
                case AffectedVariable.Demand: return ShockVariable.Demand;
                case AffectedVariable.Risk: return ShockVariable.Risk;
                default: throw new ArgumentOutOfRangeException(nameof(variable), variable, null);
            }
        }

        static int IndexOfPhrase(IReadOnlyList<NewsPhrase> phrases, string id)
        {
            for (int i = 0; i < phrases.Count; i++)
            {
                var phrase = phrases[i];
                if (phrase != null && phrase.id == id) return i;
            }
            return -1;
        }
    }
}
