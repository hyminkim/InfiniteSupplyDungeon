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

        // TODO(기획) Stage 2에서 CombatResolver 출력 타입으로 교체한다 — 지금은 평면 원시 타입이다.
        public bool CombatSucceeded { get; init; }
        public int Casualties { get; init; }
        public int ResourceInflow { get; init; }

        // ①아침 손실 보고가 정확한 수치로 그리는 유일한 데이터다(확정 3번). 소문처럼 모호하게
        // 만들지 않는다 — 숨기는 건 원인 수치이지 내 물건이 없어진 사실이 아니다.
        public RaidLoss Raid { get; init; }

        /// <summary>습격(약탈 + 자동 폐기)까지 다 끝난 뒤 매대에 실제로 남아 있는 수량. 확정 1번으로 새로 필요해졌다.</summary>
        public ItemTally StallRemaining { get; init; }

        /// <summary>①아침 소문 게시판에 띄울 문구 풀 인덱스. 문구 자체는 Data 계층 테이블이 들고 있다.</summary>
        public int NewsPhraseId { get; init; }

        /// <summary>다음날 ②오전 공시로 그대로 넘어갈 시세표.</summary>
        public DailyQuote TomorrowQuote { get; init; }
    }
}
