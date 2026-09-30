using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>
    /// 소문 게시판에 뜨는 문구 1건. 여러 EventDefinition이 같은 문구를 공유할 수 있다(기획서 §7 —
    /// "땅이 흔들립니다."가 공급 충격/위험도 충격 양쪽에 다 쓰이는 예시).
    /// 문구 자체는 효과를 특정하지 않는 모호한 텍스트여야 한다.
    /// </summary>
    [Serializable]
    public class NewsPhrase
    {
        [Tooltip("이벤트가 참조하는 문구 이름. Domain이 쓰는 PhraseId는 이 문구의 목록 인덱스다.")]
        public string id;
        public RumourSource source;
        [TextArea] public string text;

        /// <summary>
        /// 이 문구를 쓸 수 있는 상황 태그(NewsTopic). 여러 상황에 동시에 걸 수 있어야 기획서 §7의
        /// "같은 문구가 서로 다른 사건을 가리킨다"가 성립한다. None이면 이벤트 전용 문구다(토픽으로는 뽑히지 않는다).
        /// </summary>
        public NewsTopic topics;
    }

    /// <summary>
    /// 이벤트 정의 = {영향 변수, 대상 품목, 강도(%), 지속 턴} + 사용 가능한 문구 풀(기획서 §7).
    /// 효과(이 클래스)와 문구(NewsPhrase)를 분리해서, 같은 문구가 서로 다른 실제 사건을 가리킬 수 있게 한다.
    /// </summary>
    [Serializable]
    public class EventDefinition
    {
        public string id;
        public string displayName;
        public ShockVariable variable;

        [Tooltip("variable이 Supply/Demand일 때만 사용. Risk는 던전 전체에 적용되므로 무시된다.")]
        public ItemId targetItem;

        [Tooltip("충격 크기(%). 음수면 감소.")]
        public int intensityPercent;
        [Tooltip("지속 턴(1 이상).")]
        public int durationTurns = 1;

        [Tooltip("이 이벤트가 발생했을 때 정보원이 쓸 수 있는 문구 id 목록(NewsPhrase.id 참조)")]
        public List<string> phraseIds = new();
        [Tooltip("같은 사건을 더 모호하게 암시하는 문구 id 목록. 비어 있으면 phraseIds로 대체된다.")]
        public List<string> ambiguousPhraseIds = new();
    }

    /// <summary>
    /// 이벤트/소문 테이블. 효과 목록(events)과 공유 문구 풀(phrases)을 함께 관리한다.
    /// 기본 내용은 문구 25건 + 이벤트 7건이다. Domain이 쓰는 <c>PhraseId</c>는 phrases의 인덱스, <c>EventId</c>는 events의 인덱스다 —
    /// 그래서 목록 중간에 끼워 넣거나 순서를 바꾸면 번호가 밀린다(같은 시드의 소문이 달라진다).
    ///
    /// Data 계층 — Presentation은 문구 텍스트를 읽으러 직접 참조해도 되지만, Domain(NewsModel 등)에는 이 SO 자체를 넘기지 않는다.
    /// App의 <c>EventTableConverter</c>가 순수 struct 배열로 바꿔 주입한다.
    /// </summary>
    [CreateAssetMenu(fileName = "EventTable", menuName = "InfiniteSupplyDungeon/Event Table")]
    public class EventTable : ScriptableObject
    {
        [SerializeField] List<NewsPhrase> phrases = DefaultPhrases();
        [SerializeField] List<EventDefinition> events = DefaultEvents();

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

        /// <summary>Domain의 PhraseId(= phrases 인덱스)로 문구 텍스트를 찾는다. 범위 밖이면 <c>#id</c>.</summary>
        public string PhraseTextOf(int phraseId)
        {
            if (phraseId < 0 || phraseId >= phrases.Count || phrases[phraseId] == null) return $"#{phraseId}";
            return phrases[phraseId].text;
        }

        public IReadOnlyList<NewsPhrase> Phrases => phrases;
        public IReadOnlyList<EventDefinition> Events => events;

        // ── 기본 내용 ────────────────────────────────────────────

        static NewsPhrase Phrase(string id, RumourSource source, NewsTopic topics, string text) =>
            new NewsPhrase { id = id, source = source, topics = topics, text = text };

        static List<NewsPhrase> DefaultPhrases()
        {
            const RumourSource guild = RumourSource.GuildInformant;
            const RumourSource tavern = RumourSource.Tavern;
            const NewsTopic none = NewsTopic.None;

            return new List<NewsPhrase>
            {
                // 0..6: 길드 정보원의 공급 추이 문구
                Phrase("g_carts_up", guild, NewsTopic.SupplyUp, "갱도에서 올라오는 짐수레가 부쩍 늘었습니다."),
                Phrase("g_piles_up", guild, NewsTopic.SupplyUp, "창고 앞에 원자재가 쌓이기 시작했습니다."),
                Phrase("g_carts_down", guild, NewsTopic.SupplyDown, "던전에서 돌아오는 짐이 눈에 띄게 줄었습니다."),
                Phrase("g_counter_idle", guild, NewsTopic.SupplyDown, "매입 창구가 한산합니다."),
                Phrase("g_as_usual", guild, NewsTopic.SupplySteady, "길드 창구는 평소와 다름없습니다."),
                Phrase("g_no_change", guild, NewsTopic.SupplySteady, "원자재 흐름에 특별한 변화는 없어 보입니다."),
                Phrase("g_busy_gate", guild, NewsTopic.SupplyUp | NewsTopic.SupplyDown, "길드 문 앞이 북적입니다."),

                // 7..14: 술집의 위협·현금 문구
                Phrase("t_it_hurts", tavern, NewsTopic.Threat, "요즘 몬스터들이 너무 아프다고 난리야. 장비가 더 좋았으면 좋겠는데."),
                Phrase("t_wounded", tavern, NewsTopic.Threat, "어젯밤에도 부상자가 실려 나왔다더군."),
                Phrase("t_doable", tavern, NewsTopic.Calm, "요즘 던전은 할 만하다는 얘기가 돌아."),
                Phrase("t_laughter", tavern, NewsTopic.Calm, "주점에 웃음소리가 끊이질 않는다."),
                Phrase("t_big_spenders", tavern, NewsTopic.CashRich, "다들 주머니가 두둑한지 술값을 아끼지 않는다."),
                Phrase("t_tab_grows", tavern, NewsTopic.CashPoor, "외상 장부가 점점 두꺼워진다."),
                Phrase("t_too_pricey", tavern, NewsTopic.CashPoor | NewsTopic.Threat, "장비가 너무 비싸서 살 엄두가 안 난다는 푸념이 들린다."),
                Phrase("t_new_faces", tavern, NewsTopic.CashRich | NewsTopic.Calm, "낯선 얼굴들이 마을에 늘었다."),

                // 15..24: 이벤트 전용 문구(topics None — 이벤트가 발동해야만 정보원이 말한다)
                Phrase("e_vein_collapse", guild, none, "던전 1층 광맥이 붕괴되었다는 소문입니다! 당분간 철광석 채취량이 줄어들 것 같습니다."),
                Phrase("e_vein_found", guild, none, "숨겨져 있던 광맥이 발견되었습니다."),
                Phrase("e_hunt_ban", guild, none, "사냥터 일부가 봉쇄되었다고 합니다. 가죽이 귀해질 겁니다."),
                Phrase("e_herb_bloom", guild, none, "약초 군락이 만개했다는 소식입니다."),
                Phrase("e_knighting", guild, none, "기사 서임식이 열린다는 소문에 모험가들이 검을 찾고 있습니다."),
                Phrase("e_quake", guild, none, "지진으로 모험가 여럿이 다쳤다고 합니다."),
                Phrase("e_surge", guild, none, "심층의 몬스터들이 위로 올라오고 있다고 합니다."),
                Phrase("e_tremor", guild, none, "땅이 흔들립니다."),
                Phrase("e_too_quiet", guild, none, "던전 깊은 곳이 이상하리만치 조용합니다."),
                Phrase("e_crowd", guild, none, "마을에 사람이 몰려들고 있습니다."),
            };
        }

        static EventDefinition Event(string id, string displayName, ShockVariable variable, ItemId target,
            int intensityPercent, int durationTurns, string[] phraseIds, params string[] ambiguousPhraseIds) =>
            new EventDefinition
            {
                id = id,
                displayName = displayName,
                variable = variable,
                targetItem = target,
                intensityPercent = intensityPercent,
                durationTurns = durationTurns,
                phraseIds = new List<string>(phraseIds),
                ambiguousPhraseIds = new List<string>(ambiguousPhraseIds),
            };

        static List<EventDefinition> DefaultEvents() => new List<EventDefinition>
        {
            Event("vein_collapse", "광맥 붕괴", ShockVariable.Supply, ItemId.IronOre, -40, 3, new[] { "e_vein_collapse" }, "e_tremor"),
            Event("vein_found", "광맥 발견", ShockVariable.Supply, ItemId.IronOre, 40, 3, new[] { "e_vein_found" }, "e_too_quiet"),
            Event("hunt_ban", "사냥터 봉쇄", ShockVariable.Supply, ItemId.Leather, -40, 3, new[] { "e_hunt_ban" }, "e_too_quiet"),
            Event("herb_bloom", "약초 만개", ShockVariable.Supply, ItemId.Herb, 50, 2, new[] { "e_herb_bloom" }),
            Event("knighting", "기사 서임식", ShockVariable.Demand, ItemId.IronSword, 50, 3, new[] { "e_knighting" }, "e_crowd"),
            // Risk는 던전 전체에 적용되므로 targetItem은 무시된다(자리표로 IronOre).
            Event("earthquake", "지진", ShockVariable.Risk, ItemId.IronOre, 30, 2, new[] { "e_quake" }, "e_tremor"),
            Event("monster_surge", "몬스터 북상", ShockVariable.Risk, ItemId.IronOre, 20, 3, new[] { "e_surge" }, "e_too_quiet"),
        };

#if UNITY_EDITOR
        void OnValidate()
        {
            var phraseIds = new HashSet<string>();
            foreach (var phrase in phrases)
            {
                if (phrase == null || string.IsNullOrEmpty(phrase.id)) continue;
                if (!phraseIds.Add(phrase.id))
                    Debug.LogWarning($"[EventTable] 문구 id '{phrase.id}'가 중복 등록됐다.", this);
            }

            var referenced = new HashSet<string>();
            var eventIds = new HashSet<string>();
            foreach (var evt in events)
            {
                if (evt == null) continue;
                if (!string.IsNullOrEmpty(evt.id) && !eventIds.Add(evt.id))
                    Debug.LogWarning($"[EventTable] 이벤트 id '{evt.id}'가 중복 등록됐다.", this);

                if (evt.durationTurns < 1)
                    Debug.LogWarning($"[EventTable] 이벤트 '{evt.id}'의 durationTurns가 1 미만이다({evt.durationTurns}).", this);

                CheckReferences(evt, evt.phraseIds, "phraseIds", phraseIds, referenced);
                CheckReferences(evt, evt.ambiguousPhraseIds, "ambiguousPhraseIds", phraseIds, referenced);
            }

            foreach (var phrase in phrases)
            {
                if (phrase == null || string.IsNullOrEmpty(phrase.id)) continue;
                if (phrase.topics == NewsTopic.None && !referenced.Contains(phrase.id))
                    Debug.LogWarning($"[EventTable] 문구 '{phrase.id}'는 topics가 None인데 어떤 이벤트도 참조하지 않는다 — 절대 나오지 않는다.", this);
            }

            // 커버리지: 이 토픽에 걸리는 문구가 없으면 그 토픽인 아침에는 해당 출처의 소문이 비어 버린다.
            foreach (var topic in new[] { NewsTopic.SupplyUp, NewsTopic.SupplyDown, NewsTopic.SupplySteady })
                WarnIfUncovered(RumourSource.GuildInformant, topic);
            foreach (var topic in new[] { NewsTopic.Threat, NewsTopic.Calm })
                WarnIfUncovered(RumourSource.Tavern, topic);
        }

        void CheckReferences(EventDefinition evt, List<string> ids, string listName, HashSet<string> known, HashSet<string> referenced)
        {
            if (ids == null) return;
            foreach (var phraseId in ids)
            {
                referenced.Add(phraseId);
                if (!known.Contains(phraseId))
                    Debug.LogWarning($"[EventTable] 이벤트 '{evt.id}'의 {listName}가 존재하지 않는 문구 id '{phraseId}'를 참조한다.", this);
            }
        }

        void WarnIfUncovered(RumourSource source, NewsTopic topic)
        {
            foreach (var phrase in phrases)
                if (phrase != null && phrase.source == source && (phrase.topics & topic) != 0) return;
            Debug.LogWarning($"[EventTable] {source} 문구 중 {topic}에 걸리는 것이 없다 — 그런 날 아침에는 {source}의 소문이 비어 버린다.", this);
        }
#endif
    }
}
