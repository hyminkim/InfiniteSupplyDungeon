using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 소문 게시판 문구가 걸릴 수 있는 상황. flags인 이유: 효과(사건)와 문구(텍스트)를
    /// 분리한다는 기획서 §7을 타입으로 강제하기 위해서다 — 같은 문구가 서로 다른 사건에
    /// 동시에 걸릴 수 있어야 플레이어가 문구를 암기해서 정답(오늘 무슨 일이 있었는지)을
    /// 맞히지 못한다. 하나의 문구가 단일 상황에만 묶이면 그 자체로 정답표가 된다.
    /// </summary>
    [Flags]
    public enum NewsTopic
    {
        None = 0,
        CombatSuccess = 1 << 0, // 던전 공략 성공
        CombatFailure = 1 << 1, // 공략 실패
        Raid          = 1 << 2, // 상점 습격
    }

    /// <summary>
    /// 문구 풀의 항목 하나. 텍스트 자체는 담지 않는다 — 문구 텍스트는 Data 계층의
    /// EventTable(NewsPhrase)이 들고 있고, Domain은 골라낸 인덱스(PhraseId)만 다룬다.
    /// UnityEngine 무의존 원칙 때문이기도 하지만, 그보다 먼저 "어떤 문구를 고를지"와
    /// "그 문구가 실제로 뭐라고 쓰여 있는지"는 서로 다른 층의 책임이기 때문이다.
    /// </summary>
    public readonly struct NewsPhraseEntry
    {
        /// <summary>Data 계층 문구 풀의 인덱스.</summary>
        public readonly int PhraseId;
        /// <summary>이 문구를 쓸 수 있는 상황들.</summary>
        public readonly NewsTopic Topics;

        public NewsPhraseEntry(int phraseId, NewsTopic topics)
        {
            if (phraseId < 0) throw new ArgumentOutOfRangeException(nameof(phraseId));

            PhraseId = phraseId;
            Topics = topics;
        }
    }

    /// <summary>
    /// 오늘 소문 게시판에 띄울 문구를 고른다(기획서 §7). 효과(사건이 무엇인지)와 문구(무슨
    /// 텍스트인지)를 분리한 것이 이 클래스의 핵심이다 — <see cref="TopicOf"/>가 사건을
    /// 하나의 <see cref="NewsTopic"/>으로 압축하고, <see cref="SelectPhrase"/>가 그 토픽에
    /// 걸린 문구 중 하나를 무작위로 고른다. 문구 텍스트는 여기 없다(<see cref="NewsPhraseEntry"/> 참조).
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class NewsModel
    {
        /// <summary>고를 문구가 없을 때(풀이 비어 있거나 해당 토픽 문구가 없을 때).</summary>
        public const int NoPhrase = -1;

        readonly NewsPhraseEntry[] phrases;

        // 토픽별로 미리 갈라 둔 인덱스 목록. 문구 수는 고정이고 이 계산은 매일 도는 경로(§4-3
        // 성능 감각)이므로, 매일 새 List를 만들어 후보를 모으는 대신 생성자에서 한 번만 분류해 둔다.
        readonly List<int> combatSuccessCandidates = new List<int>();
        readonly List<int> combatFailureCandidates = new List<int>();
        readonly List<int> raidCandidates = new List<int>();

        public NewsModel(NewsPhraseEntry[] phrases)
        {
            // null이면 빈 배열로 취급한다 — EventTable.asset이 아직 준비되지 않았어도
            // NewsModel 자체는 만들 수 있어야 한다(항상 NoPhrase만 돌려주는 형태로).
            this.phrases = phrases ?? Array.Empty<NewsPhraseEntry>();

            for (int i = 0; i < this.phrases.Length; i++)
            {
                var entry = this.phrases[i];
                if ((entry.Topics & NewsTopic.CombatSuccess) != 0) combatSuccessCandidates.Add(i);
                if ((entry.Topics & NewsTopic.CombatFailure) != 0) combatFailureCandidates.Add(i);
                if ((entry.Topics & NewsTopic.Raid) != 0) raidCandidates.Add(i);
            }
        }

        /// <summary>
        /// 오늘 하루의 사건을 단일 토픽으로 압축한다. 문구는 하루에 하나뿐이므로 우선순위를
        /// 정해야 한다: **습격이 실제로 일어났으면(!raid.IsQuiet) Raid, 아니면 실패했으면
        /// CombatFailure, 아니면 CombatSuccess.** 습격이 있었다면 전투 성공 여부와 무관하게
        /// Raid가 이긴다 — 습격이 그날의 가장 눈에 띄는 사건이기 때문이다.
        /// </summary>
        public static NewsTopic TopicOf(CombatOutcome outcome, RaidLoss raid)
        {
            if (!raid.IsQuiet) return NewsTopic.Raid;
            if (!outcome.Succeeded) return NewsTopic.CombatFailure;
            return NewsTopic.CombatSuccess;
        }

        /// <summary>
        /// 오늘 소문 게시판에 띄울 문구를 고른다. Stage 7 5단계(§7)부터 경로가 둘로 나뉜다:
        /// <paramref name="eventPhraseIds"/>가 있으면 그 풀에서, 없으면(또는 비어 있으면) 기존
        /// 전투/습격 토픽 경로에서 고른다.
        ///
        /// <paramref name="eventPhraseIds"/>가 <see cref="EventScheduler"/>가 아니라 "오늘 발동한
        /// 이벤트의 문구 풀"이라는 원시 목록(<c>IReadOnlyList&lt;int&gt;</c>)인 이유: NewsModel의
        /// 책무는 "후보를 주면 그중 하나를 고른다"이지 "옆 모델을 뒤져서 후보를 알아낸다"가 아니다.
        /// EventScheduler를 직접 받으면 NewsModel이 형제 모델의 내부 상태(활성 이벤트 목록)까지
        /// 알아야 하게 되어 책임이 섞인다 — 호출자(EconomySimulation)가 이미
        /// <see cref="EventScheduler.FiredPhraseIds"/>로 뽑아 낸 목록을 넘겨주는 편이 계층을 깔끔히
        /// 지킨다.
        ///
        /// 네 가지 경우로 나뉜다(★ 각 경우의 rng 소비 횟수를 반드시 지킨다):
        ///   (1) eventPhraseIds가 비어 있지 않다 → 그 풀에서 1회 추첨해 그대로 반환한다(오늘
        ///       발동한 이벤트의 문구 — §7이 요구하는 "같은 문구가 공급 충격도, 위험도 충격도
        ///       가리킬 수 있다"는 성질은 이 풀의 내용에서 나온다. NewsModel은 그 풀이 어느
        ///       이벤트에서 왔는지 모르고, 몰라도 된다).
        ///   (2) eventPhraseIds가 null/비어 있고, 오늘 토픽에 맞는 전투/습격 후보가 있다 → 그
        ///       후보에서 1회 추첨한다(Stage 7 이전과 완전히 같은 경로 — 이벤트가 없던 시절의
        ///       동작을 그대로 보존한다).
        ///   (3) eventPhraseIds가 null/비어 있고, 전투/습격 후보도 없다 → 추첨 없이
        ///       <see cref="NoPhrase"/>를 반환한다.
        ///   (4) 이벤트가 발동은 했지만 그 이벤트의 문구 풀이 비어 있다(EventDefinitionData의
        ///       PhraseIds를 아직 authoring하지 않은 경우) → eventPhraseIds.Count == 0이므로
        ///       (1)이 아니라 (2)/(3)으로 그대로 떨어진다. "이벤트가 발동했다"는 사실 자체가
        ///       NoPhrase를 강제하지 않는다 — 문구가 없을 뿐 소문 게시판은 여전히 전투/습격
        ///       사연으로 채워진다.
        ///
        /// ★ 후보가 없으면 rng를 부르지 않는다(위 (3)). 문구 풀이 비어 있는지 여부(=아직 데이터를
        /// 채우지 않았는지)가 이후 난수열을 흔들면 안 된다 — §4-3 결정성 검증(같은 시드 →
        /// 같은 DayResult 수열)이 문구 풀의 내용과 무관하게 성립해야 한다. 이벤트 풀이 있는
        /// 경우도 마찬가지로 정확히 1회만 부른다(그 안에서 더 나뉘지 않는다) — 두 경로(이벤트/전투)
        /// 중 어느 쪽을 타든 rng 호출은 "후보가 있으면 1회, 없으면 0회"로 동일하다.
        /// </summary>
        public int SelectPhrase(CombatOutcome outcome, RaidLoss raid, Random rng, IReadOnlyList<int> eventPhraseIds = null)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            // 경우 (1): 이벤트 문구 풀이 있으면 그쪽을 최우선으로 쓴다.
            if (eventPhraseIds != null && eventPhraseIds.Count > 0)
            {
                int eventPick = rng.Next(eventPhraseIds.Count);
                return eventPhraseIds[eventPick];
            }

            // 경우 (2)/(3)/(4): 이벤트 풀이 없거나 비어 있으면(발동한 이벤트의 문구가 비어 있는
            // 경우 포함) 기존 전투/습격 토픽 경로로 그대로 떨어진다.
            var topic = TopicOf(outcome, raid);
            var candidates = CandidatesOf(topic);

            if (candidates.Count == 0) return NoPhrase;

            int pick = rng.Next(candidates.Count);
            return phrases[candidates[pick]].PhraseId;
        }

        List<int> CandidatesOf(NewsTopic topic)
        {
            switch (topic)
            {
                case NewsTopic.Raid: return raidCandidates;
                case NewsTopic.CombatFailure: return combatFailureCandidates;
                default: return combatSuccessCandidates;
            }
        }
    }
}
