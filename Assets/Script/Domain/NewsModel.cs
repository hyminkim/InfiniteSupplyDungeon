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
        /// 오늘의 토픽에 해당하는 문구 중 하나를 rng로 균등 추첨한다. 후보가 없으면
        /// <see cref="NoPhrase"/>를 반환한다.
        ///
        /// ★ 후보가 없으면 rng를 부르지 않는다. 문구 풀이 비어 있는지 여부(=아직 데이터를
        /// 채우지 않았는지)가 이후 난수열을 흔들면 안 된다 — §4-3 결정성 검증(같은 시드 →
        /// 같은 DayResult 수열)이 문구 풀의 내용과 무관하게 성립해야 한다.
        /// </summary>
        public int SelectPhrase(CombatOutcome outcome, RaidLoss raid, Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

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
