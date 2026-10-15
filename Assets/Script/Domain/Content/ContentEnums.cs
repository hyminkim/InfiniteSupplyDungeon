namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 사건 효과의 종류(콘텐츠 표 '효과 종류.xlsx'의 13종 + 효과 없는 1일 차 사건용 None).
    /// 어떤 변수를 흔드는지만 말한다. 얼마나/얼마 동안/무엇에 대해서는 <see cref="EffectSpec"/>이 들고 있다.
    ///
    /// Domain 계층 — 순서는 안정적으로 유지한다(append-only).
    /// </summary>
    public enum EffectKind
    {
        None = 0,                // 없음 (EVT-000)
        MiningYield,             // 채굴량
        GuildQuotaRatio,         // 길드 쿼터 비율
        EquipmentBreakRate,      // 장비 파손율
        ExpeditionFatigue,       // 원정 피로도
        ProductInflow,           // 완제품 유입량
        DangerRecovery,          // 위험도 회복량
        MagicStoneExchangeRate,  // 마석 환전가
        PopulationGrowth,        // 인구 성장률
        PurchasePriority,        // 구매 우선순위
        DungeonDanger,           // 던전 위험도 (즉시형)
        AdventurerPopulation,    // 모험가 인구 (즉시형)
        AdventurerFunds,         // 모험가 보유 자금 (즉시형)
        GuildGold,               // 길드 보유 골드 (즉시형)
    }

    /// <summary>
    /// 효과 대상의 범주. 품목 대상은 <see cref="Item"/> + <see cref="ItemId"/>로 표현한다(<see cref="EffectTarget"/>).
    /// </summary>
    public enum EffectScope
    {
        None = 0,
        Item,        // 품목 (철광석, 철검, 보급 식량 ...) — ItemId와 함께 쓴다
        Expedition,  // 원정
        Dungeon,     // 던전
        Adventurers, // 모험가
        Guild,       // 길드
        MagicStone,  // 마석 — ItemId에 없는 품목이다(추가하면 재고 배열 크기가 바뀐다). 엔진이 마석을 품목으로 들일 때 ItemId로 옮긴다.
    }

    /// <summary>효과의 방향. 부호는 <see cref="EffectSpec.Value"/>가 이미 들고 있으므로 표와 대조하기 위한 사본이다.</summary>
    public enum EffectDirection
    {
        None = 0,
        Increase,
        Decrease,
    }

    /// <summary>사건 우선순위. 구현 범위를 자르는 기준이다(높음 = 이번 빌드에 구현).</summary>
    public enum EventPriority
    {
        High,
        Low,
    }

    /// <summary>소문의 유형. 고정 = 1일 차 공시, 기본 = 사건 5개 묶음, 품목 혼동 = 두 묶음을 섞은 모호한 소문.</summary>
    public enum RumourKind
    {
        Fixed,
        Basic,
        ItemConfusion,
    }
}
