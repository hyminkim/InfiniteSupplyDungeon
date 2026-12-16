namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>튜토리얼 화자(기획서 §1: 설명 캐릭터 세 명).</summary>
    public enum TutorialSpeaker
    {
        AdventurerGuildMaster,
        MerchantGuildMaster,
        LabChief,
    }

    /// <summary>하이라이트할 UI 대상 식별자. 실제 RectTransform은 <see cref="TutorialDirector"/>가 해석한다.</summary>
    public enum TutorialTarget
    {
        /// <summary>대상 없음(화면 전체를 어둡게).</summary>
        None,
        /// <summary>아침 소식 창(어젯밤 결과·소문·시세)의 틀.</summary>
        MorningNews,
        /// <summary>아침 소식 창이 떠 있는 동안의 인사·목표 안내. 구멍 없이 전체를 어둡게 한다.</summary>
        MorningIntro,
        /// <summary>정보 탭의 오늘의 시세 표.</summary>
        InfoQuotePanel,
        /// <summary>정보 탭의 길드 게시판(소문 목록) 패널.</summary>
        InfoBoard,
        /// <summary>정보 탭의 던전 하위 탭 패널(보급률·원정 기록).</summary>
        InfoDungeon,
        /// <summary>맨 위 상태 바 전체(창고·폭주 일수·소지금·수리비).</summary>
        TopBar,
        NavInfo,
        TradeCardList,
        /// <summary>거래 탭 첫 카드의 슬라이더 + [-][+] + 값 칸.</summary>
        TradeQuantity,
        /// <summary>거래 탭 요약 줄의 왼쪽(총 매입 비용) + 상단 바의 소지금.</summary>
        TradeSummaryLeft,
        /// <summary>거래 탭 요약 줄의 [매입 확정].</summary>
        TradeConfirm,

        WorkshopCardList,
        /// <summary>공방 요약 줄의 사용량(게이지) 블록.</summary>
        WorkshopUsage,
        /// <summary>공방 요약 줄의 [가공 확정].</summary>
        WorkshopConfirm,
        CounterCardList,
        LabCardList,
        /// <summary>매대 탭 요약 줄의 [영업 개시].</summary>
        CounterOpen,
        SettlementFrame,
        /// <summary>밤 전투 화면 전체(구멍 없이 전체를 어둡게 하되 안내를 아래에 둔다).</summary>
        NightScreen,
        /// <summary>밤 전투 화면의 모험가·몬스터 게이지 두 줄.</summary>
        NightGauges,
    }

    /// <summary>단계가 넘어가는 방법.</summary>
    public enum TutorialAdvance
    {
        /// <summary>대사창의 [다음] 버튼.</summary>
        Next,
        /// <summary>구멍 속 대상(내비 칸·매입/가공 확정·영업 개시)을 직접 눌러야 한다. [다음]은 숨긴다(확정할 게 없을 때만 보인다).</summary>
        TapTarget,
    }

    /// <summary>튜토리얼 한 단계(불변).</summary>
    public sealed class TutorialStep
    {
        public TutorialSpeaker Speaker { get; }
        public string Text { get; }
        public TutorialTarget Target { get; }
        public TutorialAdvance Advance { get; }

        public TutorialStep(TutorialSpeaker speaker, string text, TutorialTarget target, TutorialAdvance advance = TutorialAdvance.Next)
        {
            Speaker = speaker;
            Text = text;
            Target = target;
            Advance = advance;
        }
    }
}
