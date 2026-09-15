using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>
    /// 이벤트가 충격을 주는 대상 변수(기획서 §5.1 폐쇄 순환계의 공급/수요/위험도).
    /// Supply·Demand는 EventDefinition.targetItem으로 어떤 품목인지 지정하고, Risk는 던전 전체에 적용되므로
    /// targetItem을 쓰지 않는다.
    /// </summary>
    public enum AffectedVariable
    {
        Supply, // 공급 (원자재 유입량 등)
        Demand, // 수요 (매대 판매량 등)
        Risk,   // 던전 위험도
    }

    /// <summary>
    /// 소문 게시판에 뜨는 문구 1건. 여러 EventDefinition이 같은 문구를 공유할 수 있다(기획서 §7 —
    /// "땅이 흔들립니다."가 공급 충격/위험도 충격 양쪽에 다 쓰이는 예시).
    /// 문구 자체는 효과를 특정하지 않는 모호한 텍스트여야 한다.
    /// </summary>
    [Serializable]
    public class NewsPhrase
    {
        public string id;
        public string source;       // 출처 (예: 길드 정보원, 모험가 주점)
        [TextArea] public string text;

        /// <summary>
        /// 이 문구를 쓸 수 있는 상황 태그(NewsModel.NewsTopic). 여러 상황에 동시에 걸 수 있어야
        /// 기획서 §7의 "같은 문구가 서로 다른 사건을 가리킨다"가 성립한다.
        /// </summary>
        public NewsTopic topics;
    }

    /// <summary>
    /// 이벤트 정의 = {영향 변수, 강도, 지속 턴} + 사용 가능한 문구 풀(기획서 §7).
    /// 효과(이 클래스)와 문구(NewsPhrase)를 분리해서, 같은 문구가 서로 다른 실제 사건을 가리킬 수 있게 한다.
    /// </summary>
    [Serializable]
    public class EventDefinition
    {
        public string id;
        public string displayName;
        public AffectedVariable affectedVariable;

        [Tooltip("affectedVariable이 Supply/Demand일 때만 사용. Risk는 던전 전체에 적용되므로 무시된다.")]
        public ItemId targetItem;

        public float intensity;     // 강도 (변수에 가하는 충격의 크기)
        public int durationTurns;   // 지속 턴

        [Tooltip("이 이벤트가 발생했을 때 소문 게시판에 쓸 수 있는 문구 id 목록 (NewsPhrase.id 참조)")]
        public List<string> phraseIds = new();
    }

    /// <summary>
    /// 이벤트/소문 테이블. 효과 목록(events)과 공유 문구 풀(phrases)을 함께 관리한다.
    ///
    /// Data 계층 — Presentation(NewsBoard 등)이 직접 참조해도 되지만, Domain(NewsModel 등)에는
    /// 이 SO 자체를 넘기지 않는다. 순수 struct로 변환해 주입해야 Domain이 UnityEngine 무의존을 유지한다.
    ///
    /// ✅ 두 목록 모두 소비자가 있다 — `NewsModel`(Domain)이 `EventTableConverter.ToNewsPhrases()`로
    ///    문구 풀을, `EventScheduler`(Domain)가 `ToEventDefinitions()`로 `events` 목록을 받는다
    ///    (Stage 3에서 문구 풀, Stage 7에서 이벤트 충격).
    /// </summary>
    [CreateAssetMenu(fileName = "EventTable", menuName = "InfiniteSupplyDungeon/Event Table")]
    public class EventTable : ScriptableObject
    {
        [SerializeField] List<NewsPhrase> phrases = new();
        [SerializeField] List<EventDefinition> events = new();

        public NewsPhrase GetPhrase(string id)
        {
            foreach (var phrase in phrases)
            {
                if (phrase != null && phrase.id == id) return phrase;
            }
            throw new KeyNotFoundException($"EventTable에 문구 id '{id}'가 없다.");
        }

        public EventDefinition GetEvent(string id)
        {
            foreach (var evt in events)
            {
                if (evt != null && evt.id == id) return evt;
            }
            throw new KeyNotFoundException($"EventTable에 이벤트 id '{id}'가 없다.");
        }

        public IReadOnlyList<NewsPhrase> Phrases => phrases;
        public IReadOnlyList<EventDefinition> Events => events;

#if UNITY_EDITOR
        void OnValidate()
        {
            var phraseIds = new HashSet<string>();
            foreach (var phrase in phrases)
            {
                if (phrase == null || string.IsNullOrEmpty(phrase.id)) continue;
                if (!phraseIds.Add(phrase.id))
                    Debug.LogWarning($"[EventTable] 문구 id '{phrase.id}'가 중복 등록됐다.", this);

                if (phrase.topics == NewsTopic.None)
                    Debug.LogWarning($"[EventTable] 문구 '{phrase.id}'의 topics가 None이다 — 이 문구는 절대 선택되지 않는다.", this);
            }

            var eventIds = new HashSet<string>();
            foreach (var evt in events)
            {
                if (evt == null || string.IsNullOrEmpty(evt.id)) continue;
                if (!eventIds.Add(evt.id))
                    Debug.LogWarning($"[EventTable] 이벤트 id '{evt.id}'가 중복 등록됐다.", this);

                foreach (var phraseId in evt.phraseIds)
                {
                    if (!phraseIds.Contains(phraseId))
                        Debug.LogWarning($"[EventTable] 이벤트 '{evt.id}'가 존재하지 않는 문구 id '{phraseId}'를 참조한다.", this);
                }
            }
        }
#endif
    }
}
