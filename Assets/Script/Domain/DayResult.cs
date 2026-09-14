namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 하루(영업 + 저녁 결산 + 밤)가 끝난 뒤의 스냅샷. `EconomySimulation.AdvanceDay`(Stage 3)가
    /// 만들어 내고, 다음날 아침 화면(프로젝트_개요 §8 06번 — 소문 게시판 · 손실 보고 · 시세표 · 결산)이
    /// 이 값만 읽어서 그린다. **필드 구성은 06번 화면을 역산한 것**이다.
    ///
    /// class로 만든 이유: `init` 프로퍼티가 20개 가까이라 위치 인자 생성자보다 객체 초기화 구문
    /// (<c>new DayResult { Day = ..., Revenue = ... }</c>)이 훨씬 읽힌다. struct로 만들면 그 구문이
    /// 그대로 되지만 필드 전부를 복사할 때마다 무거워지고, 이 값은 하루에 한 번만 만들어져
    /// 복사 비용을 걱정할 이유가 없다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public class DayResult
    {
        /// <summary>이 결과가 발생한 날.</summary>
        public int Day { get; init; }

        // ── ③영업 · 판매 ────────────────────────────────────────
        /// <summary>품목별 판매 수량.</summary>
        public ItemTally SoldQuantity { get; init; }
        /// <summary>품목별 판매 금액.</summary>
        public ItemTally SoldRevenue { get; init; }

        // ── ④저녁 결산 (§8 06번 요소 ④) ─────────────────────────
        public int Revenue { get; init; }
        public int BuyCost { get; init; }
        public int Upkeep { get; init; }
        public int Tax { get; init; }
        public int NetProfit { get; init; }

        /// <summary>밤새 가공된 총 개수.</summary>
        public int CraftedQuantity { get; init; }

        /// <summary>⑤밤 전투 판정 결과. ①아침이 그리는 건 성공/실패까지이고, 판정 입력(전투력·위험도·성공률)은 원인 수치이므로 공개하지 않는다(기획서 §4.3).</summary>
        public CombatOutcome Combat { get; init; }

        // ①아침 손실 보고가 정확한 수치로 그리는 유일한 데이터다(확정 3번). 소문처럼 모호하게
        // 만들지 않는다 — 숨기는 건 원인 수치이지 내 물건이 없어진 사실이 아니다.
        public RaidLoss Raid { get; init; }

        /// <summary>습격(약탈 + 자동 폐기)까지 다 끝난 뒤 매대에 실제로 남아 있는 수량. 확정 1번으로 새로 필요해졌다.</summary>
        public ItemTally StallRemaining { get; init; }

        /// <summary>①아침 소문 게시판에 띄울 문구 풀 인덱스. 문구 자체는 Data 계층 테이블이 들고 있다.</summary>
        public int NewsPhraseId { get; init; }

        /// <summary>
        /// 그날 밤 발동한 이벤트의 id(<see cref="EventScheduler.FiredEventId"/>를 그대로 옮긴 값).
        /// 발동한 이벤트가 없으면 <see cref="EventScheduler.NoEvent"/>다.
        ///
        /// ⚠️ §4.3: <see cref="CombatOutcome.PartyPower"/>/<see cref="CombatOutcome.DungeonRisk"/>/
        /// <see cref="CombatOutcome.SuccessChancePercent"/>와 같은 취급이다 — 원인 수치이므로
        /// 로그·테스트 전용이고, **①아침 화면에 절대 그리면 안 된다.** 어느 이벤트가 발동했는지를
        /// 알면 곧 "오늘 문구가 가리키는 게 공급 충격인지 위험도 충격인지"를 바로 알 수 있게 되는데,
        /// 그건 정확히 §7의 정보 격차(한 문구가 여러 사건을 가리켜야 한다)가 막으려는 추론이다.
        ///
        /// 기본값을 <see cref="EventScheduler.NoEvent"/>(-1)로 둔 이유: int 기본값 0은 "이벤트 0번
        /// 발동"이라는 실제로 유효한 값이라, 초기화를 빼먹은 생성 경로가 조용히 "0번 이벤트가
        /// 발동했다"로 읽히면 안 된다. 이 프로퍼티를 설정하지 않고 <c>new DayResult { ... }</c>를
        /// 쓰면 이 기본값이 그대로 남아 "발동 없음"으로 읽힌다.
        /// </summary>
        public int FiredEventId { get; init; } = EventScheduler.NoEvent;

        /// <summary>다음날 ②오전 공시로 그대로 넘어갈 시세표.</summary>
        public DailyQuote TomorrowQuote { get; init; }
    }
}
