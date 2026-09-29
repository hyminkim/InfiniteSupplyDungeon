using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>소문의 출처(기획서 §3.1). 길드 정보원은 공급 쪽, 술집은 수요 쪽 이야기를 한다.</summary>
    public enum RumourSource
    {
        GuildInformant,
        Tavern,
    }

    /// <summary>
    /// 소문 문구가 걸릴 수 있는 상황. flags인 이유: 같은 문구가 서로 다른 상황에 동시에 걸릴 수 있어야
    /// 플레이어가 문구를 암기해 정답을 맞히지 못한다(효과와 문구의 분리, 기획서 §9.4).
    /// 하루의 상황은 여러 토픽의 조합이다(<see cref="NewsModel.TopicsOf"/>).
    /// </summary>
    [Flags]
    public enum NewsTopic
    {
        None = 0,
        SupplyUp = 1 << 0,     // 오늘 공급이 어제보다 뚜렷이 늘었다
        SupplyDown = 1 << 1,   // 뚜렷이 줄었다
        SupplySteady = 1 << 2, // 큰 변화 없다
        CashRich = 1 << 3,     // 모험가 1인당 현금이 넉넉하다
        CashPoor = 1 << 4,     // 쪼들린다
        Threat = 1 << 5,       // 전투력이 권장치에 한참 못 미친다
        Calm = 1 << 6,         // 그렇지 않다
    }

    /// <summary>
    /// 문구 풀의 항목 하나. 텍스트는 담지 않는다 — Data 계층 EventTable(NewsPhrase)이 들고 있고,
    /// Domain은 골라낸 인덱스(PhraseId)만 다룬다("무엇을 고를지"와 "뭐라고 쓰여 있는지"는 다른 층의 책임).
    /// </summary>
    public readonly struct NewsPhraseEntry
    {
        public readonly int PhraseId;
        public readonly RumourSource Source;
        public readonly NewsTopic Topics;

        public NewsPhraseEntry(int phraseId, RumourSource source, NewsTopic topics)
        {
            if (phraseId < 0) throw new ArgumentOutOfRangeException(nameof(phraseId));

            PhraseId = phraseId;
            Source = source;
            Topics = topics;
        }
    }

    /// <summary>오늘 아침에 게시판에 오른 소문 하나. 텍스트는 Data 계층이 PhraseId로 찾는다.</summary>
    public readonly struct Rumour
    {
        public readonly RumourSource Source;
        public readonly int PhraseId;

        public Rumour(RumourSource source, int phraseId)
        {
            Source = source;
            PhraseId = phraseId;
        }
    }

    /// <summary>토픽 판정에 필요한 관측값. 값만 담는다.</summary>
    public readonly struct NewsContext
    {
        public long TodaySupplyTotal { get; init; }
        public long YesterdaySupplyTotal { get; init; }
        public long Cash { get; init; }
        public int Population { get; init; }
        /// <summary>완제품 기준 가치의 평균(<see cref="SimulationParameters.AverageProductValue"/>).</summary>
        public double AvgCost { get; init; }
        /// <summary><see cref="AdventurerMarket.Deficit"/>.</summary>
        public double Deficit { get; init; }
    }

    /// <summary>
    /// 아침 소문을 고른다(도메인_모델.md §5). 사건의 효과와 문구를 분리한 것이 핵심이다 — 정보원은 발동한 이벤트의
    /// 문구 풀(모호한 풀을 확률적으로)에서, 술집은 오늘의 수요 토픽에서 고른다. 문구 텍스트는 여기 없다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class NewsModel
    {
        readonly NewsPhraseEntry[] phrases;
        readonly SimulationParameters p;

        public NewsModel(NewsPhraseEntry[] phrases, SimulationParameters parameters)
        {
            // null이면 빈 배열로 취급한다 — EventTable이 아직 준비되지 않았어도 NewsModel 자체는 만들 수 있어야 한다.
            this.phrases = phrases ?? Array.Empty<NewsPhraseEntry>();
            p = parameters ?? throw new ArgumentNullException(nameof(parameters));
        }

        /// <summary>
        /// ★ Formula: 오늘의 토픽 집합.
        /// 공급 추이: 오늘/어제 총공급이 ±SupplyTrendBand(15%) 밖이면 Up/Down, 안이면 Steady(둘 다 0이면 Steady).
        /// 현금: 1인당 현금이 AvgCost·CashRichMultiple(×3) 이상이면 CashRich, AvgCost·CashPoorMultiple(×1) 미만이면 CashPoor(사이는 없음).
        /// 위협: deficit &gt; ThreatDeficit(0.2)이면 Threat, 아니면 Calm.
        /// </summary>
        public static NewsTopic TopicsOf(in NewsContext c, SimulationParameters p)
        {
            var topics = NewsTopic.None;

            double today = c.TodaySupplyTotal;
            double yesterday = c.YesterdaySupplyTotal;
            if (today > yesterday * (1.0 + p.SupplyTrendBand)) topics |= NewsTopic.SupplyUp;
            else if (today < yesterday * (1.0 - p.SupplyTrendBand)) topics |= NewsTopic.SupplyDown;
            else topics |= NewsTopic.SupplySteady;

            double cashPerCapita = c.Population > 0 ? (double)c.Cash / c.Population : 0.0;
            if (cashPerCapita >= c.AvgCost * p.CashRichMultiple) topics |= NewsTopic.CashRich;
            else if (cashPerCapita < c.AvgCost * p.CashPoorMultiple) topics |= NewsTopic.CashPoor;

            topics |= c.Deficit > p.ThreatDeficit ? NewsTopic.Threat : NewsTopic.Calm;
            return topics;
        }

        /// <summary>
        /// 오늘 게시판에 오를 소문을 최대 2개 고른다 — 정보원 → 술집 순서.
        ///
        /// 정보원: 이벤트가 발동했으면(<paramref name="eventPhraseIds"/> 또는 <paramref name="eventAmbiguousPhraseIds"/>가
        /// 비어 있지 않으면) **추가 추첨 1회**로 모호도를 굴려 AmbiguityHighChance 미만이면 모호한 풀(비어 있으면 일반 풀)을,
        /// 아니면 일반 풀(비어 있으면 모호한 풀)을 쓰고 그 안에서 1회 추첨한다. 발동이 없으면 정보원 토픽 후보에서 1회 추첨한다.
        /// 술집: 오늘의 토픽 후보에서 1회 추첨한다.
        ///
        /// ★ rng 소비: 각 추첨은 후보가 있을 때만 부른다(후보 유무가 이후 난수열을 흔들면 안 된다 — 문구 풀을 아직 안 채운
        /// 개발 단계의 시드가 나중에 깨지지 않도록). 그래서 하루 총 소비는 0..3회이고 이벤트가 있으면 정보원 쪽이 항상 2회다.
        /// <paramref name="eventPhraseIds"/>는 <see cref="EventScheduler.FiredPhraseIds"/>의 재사용 버퍼여도 된다(그날 바로 소비).
        /// </summary>
        public IReadOnlyList<Rumour> SelectRumours(in NewsContext context, Random rng,
            IReadOnlyList<int> eventPhraseIds, IReadOnlyList<int> eventAmbiguousPhraseIds)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var rumours = new List<Rumour>(2);
            var topics = TopicsOf(context, p);

            // ── 정보원 ──
            int ordinaryCount = eventPhraseIds == null ? 0 : eventPhraseIds.Count;
            int ambiguousCount = eventAmbiguousPhraseIds == null ? 0 : eventAmbiguousPhraseIds.Count;
            if (ordinaryCount > 0 || ambiguousCount > 0)
            {
                bool wantsAmbiguous = rng.NextDouble() < p.AmbiguityHighChance;
                bool useAmbiguous = ambiguousCount > 0 && (wantsAmbiguous || ordinaryCount == 0);
                var pool = useAmbiguous ? eventAmbiguousPhraseIds : eventPhraseIds;
                int pick = rng.Next(pool.Count);
                rumours.Add(new Rumour(RumourSource.GuildInformant, pool[pick]));
            }
            else if (TryPickByTopic(RumourSource.GuildInformant, topics, rng, out int phraseId))
            {
                rumours.Add(new Rumour(RumourSource.GuildInformant, phraseId));
            }

            // ── 술집 ──
            if (TryPickByTopic(RumourSource.Tavern, topics, rng, out int tavernPhraseId))
                rumours.Add(new Rumour(RumourSource.Tavern, tavernPhraseId));

            return rumours;
        }

        // 출처가 맞고 오늘 토픽과 하나라도 겹치는 문구에서 균등 추첨. 후보가 없으면 rng를 부르지 않는다.
        // 후보 목록을 따로 만들지 않고 개수를 센 뒤 n번째를 찾는다(매일 도는 경로라 할당을 피한다).
        bool TryPickByTopic(RumourSource source, NewsTopic topics, Random rng, out int phraseId)
        {
            int count = 0;
            for (int i = 0; i < phrases.Length; i++)
                if (Matches(phrases[i], source, topics)) count++;

            if (count == 0)
            {
                phraseId = -1;
                return false;
            }

            int nth = rng.Next(count);
            for (int i = 0; i < phrases.Length; i++)
            {
                if (!Matches(phrases[i], source, topics)) continue;
                if (nth-- == 0)
                {
                    phraseId = phrases[i].PhraseId;
                    return true;
                }
            }

            throw new InvalidOperationException("unreachable"); // count > 0이므로 위 루프에서 반드시 반환한다
        }

        static bool Matches(NewsPhraseEntry entry, RumourSource source, NewsTopic topics)
            => entry.Source == source && (entry.Topics & topics) != 0;
    }
}
