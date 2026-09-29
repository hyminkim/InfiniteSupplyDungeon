using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 이벤트가 충격을 주는 세 변수(기획서 §5.1 폐쇄 순환계의 공급/수요/위험도).
    /// Data 계층의 AffectedVariable과 짝을 이루지만 별도 타입이다 — Domain이 Data를
    /// 참조하지 않기 때문에(스크립트_구조.md §③), App 계층의 EventTableConverter가
    /// switch로 명시 변환한다(캐스팅 금지 — 한쪽 enum 순서가 바뀌어도 다른 쪽이
    /// 조용히 재매핑되지 않게 하려는 것이다).
    /// </summary>
    public enum ShockVariable
    {
        Supply,
        Demand,
        Risk,
    }

    /// <summary>
    /// 이벤트 정의 하나(기획서 §7). "몇 번 이벤트가, 어떤 변수에, 얼마나, 며칠 동안" 충격을
    /// 주는지만 담는다 — 문구 텍스트는 담지 않는다(<see cref="NewsPhraseEntry"/>와 같은 이유로
    /// PhraseIds만 들고, 실제 텍스트는 Data 계층 EventTable(NewsPhrase)의 몫이다).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public readonly struct EventDefinitionData
    {
        /// <summary>Data의 events 리스트 인덱스. EventScheduler.FiredEventId로 그대로 노출된다.</summary>
        public readonly int EventId;
        public readonly ShockVariable Variable;
        /// <summary>Variable == Risk면 의미 없다(위험도는 던전 전체에 적용되므로 대상 품목이 없다).</summary>
        public readonly ItemId TargetItem;
        /// <summary>★ Data의 float intensity를 App 컨버터(EventTableConverter)가 int 퍼센트로 바꾼 값.</summary>
        public readonly int IntensityPercent;
        public readonly int DurationTurns;
        /// <summary>문구 풀 인덱스. 생성자에 null을 넘기면 빈 배열로 취급한다.</summary>
        public readonly int[] PhraseIds;
        /// <summary>
        /// 같은 사건을 더 모호하게 암시하는 문구 풀(도메인_모델.md §5). 정보원이 확률적으로 이쪽을 쓴다.
        /// 비어 있으면 <see cref="PhraseIds"/>로 대체된다. 생성자에 null을 넘기면 빈 배열로 취급한다.
        /// </summary>
        public readonly int[] AmbiguousPhraseIds;

        public EventDefinitionData(int eventId, ShockVariable variable, ItemId targetItem,
            int intensityPercent, int durationTurns, int[] phraseIds, int[] ambiguousPhraseIds = null)
        {
            if (eventId < 0) throw new ArgumentOutOfRangeException(nameof(eventId));
            if (durationTurns < 1) throw new ArgumentOutOfRangeException(nameof(durationTurns));

            EventId = eventId;
            Variable = variable;
            TargetItem = targetItem;
            IntensityPercent = intensityPercent;
            DurationTurns = durationTurns;
            PhraseIds = phraseIds ?? Array.Empty<int>();
            AmbiguousPhraseIds = ambiguousPhraseIds ?? Array.Empty<int>();
        }
    }
}
