using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 첫 실행 튜토리얼 24칸. 순서: 인사·목표(아침 소식 위, 0~1) → 상단 바(2) → 아침 소식(3) → 정보 탭 안내와 시세·게시판·던전(4~7)
    /// → 매입(8~12) → 공방(13~16) → 매대·영업 개시(17~19) → 결산(20) → 밤 전투(21~22) → 마무리(23). 매입·가공 확정과 영업 개시(12·16·19)는 플레이어가 직접 눌러야 넘어간다.
    /// 순수 C#이다. 화자·대사·하이라이트 대상·진행 방식이 모두 여기 한 곳의 데이터다.
    /// </summary>
    public static class TutorialScript
    {
        /// <summary>완료/건너뛰기를 기록하는 PlayerPrefs 키. 있으면 새 게임에서도 튜토리얼을 하지 않는다.</summary>
        public const string DoneKey = "isd.tutorial.done";

        const TutorialSpeaker Adv = TutorialSpeaker.AdventurerGuildMaster;
        const TutorialSpeaker Mer = TutorialSpeaker.MerchantGuildMaster;
        const TutorialSpeaker Lab = TutorialSpeaker.LabChief;
        const TutorialAdvance Tap = TutorialAdvance.TapTarget;
        // 직접 조작 단계: 카드 목록 전체를 구멍으로 열어 모든 슬라이더를 만질 수 있게 하고, 플레이어가 [다음]으로 넘긴다.
        // 확정 단계(7·9c)는 확정 버튼만 열어 두고, 확정이 끝나 다음 탭으로 넘어가면 진행한다. 확정할 게 없으면 [다음]이 보인다.
        const string TrySlider = "직접 슬라이더를 움직여보세요.";

        static readonly TutorialStep[] steps =
        {
            // 0 인사(아침 소식 창이 떠 있다)
            new TutorialStep(Adv, "어서 오세요, 새내기 상인님! 저는 모험가 길드장이에요. 새로 상점을 연 상인님께 상점 운영법을 간단히 알려 드리려고 찾아왔어요.",
                TutorialTarget.MorningIntro),
            // 1 목표 세 줄(UX-022). 기한 일수 7은 SimulationParameters.DungeonDeadlineDays 기본값이다 — 튜토리얼 문구는 정적 문자열이라 서식을 못 넣어 손으로 맞춘다.
            new TutorialStep(Adv, "상인님의 목표는 세 가지예요.\n· 소문과 시세를 읽고 더 많은 이익을 내서 상점을 키우기\n· 모험가들에게 장비를 팔기. 장비 보급률이 낮아 원정에 실패하면 몬스터가 습격해 상점이 부서지고, 수리비를 내지 못하면 패배예요\n· 7일 안에 던전을 공략하기. 공략하지 못하면 던전이 폭주해 패배예요",
                TutorialTarget.MorningIntro),
            // 2 맨 위 상태 바(UX-023)
            new TutorialStep(Adv, "맨 위 줄에는 창고 사용량, 던전 폭주까지 남은 날, 소지금과 수리비가 늘 보여요. 소지금이 수리비보다 적으면 수리비가 빨갛게 바뀌어요.",
                TutorialTarget.TopBar),
            // 3 아침 소식 틀
            new TutorialStep(Adv, "이 아침 소식은 어젯밤 결과와 그날 생긴 소문, 오늘의 시세를 한 장에 보여 줘요. 오늘 나온 첫 소문도 한번 읽어 보세요.",
                TutorialTarget.MorningNews),
            // 4 정보 탭 안내
            new TutorialStep(Mer, "물건 가격, 소문, 던전 상태는 언제든 여기 '정보' 탭에서 다시 확인할 수 있어요.",
                TutorialTarget.NavInfo),
            // 5 시세
            new TutorialStep(Mer, "물건 가격은 상인 길드가 정해요. 여기서 오늘 가격을 확인할 수 있어요.",
                TutorialTarget.InfoQuotePanel),
            // 6 길드 게시판
            new TutorialStep(Mer, "여기는 길드 게시판이에요. 지금까지 나온 소문이 날짜별로 쌓여요. 화면을 드래그하면 아래로 내려 볼 수 있어요.",
                TutorialTarget.InfoBoard),
            // 7 던전 하위 탭(UX-023)
            new TutorialStep(Mer, "던전 탭에서는 모험가들의 보급률과 이번 던전의 원정 기록을 볼 수 있어요. 보급률이 낮으면 원정이 실패하기 쉬워요.",
                TutorialTarget.InfoDungeon),
            // 8~12 원재료 매입
            new TutorialStep(Mer, "오늘 매입할 수 있는 원재료 품목이에요. 그중 마석은 가공하지 않고 연구소에서 써요. 연구소에서는 마석으로 시설 확장, 물건 품질 향상, 선물 거래를 연구할 수 있어요.",
                TutorialTarget.TradeCardList),
            new TutorialStep(Mer, "슬라이더로 수량을 정해요. [-] [+] 버튼을 누르거나 숫자를 직접 입력해도 돼요.",
                TutorialTarget.TradeQuantity),
            new TutorialStep(Mer, TrySlider,
                TutorialTarget.TradeCardList),
            new TutorialStep(Mer, "지금 가진 돈과 전체 매입 비용은 여기서 확인하세요.",
                TutorialTarget.TradeSummaryLeft),
            new TutorialStep(Mer, "[매입 확정]을 눌러 원재료를 매입해 보세요.",
                TutorialTarget.TradeConfirm, Tap),
            // 13~16 공방
            new TutorialStep(Mer, "원재료는 공방에서 모험가들이 쓰는 물건으로 가공해야 해요. 가공한 물건은 다음 날 판매할 수 있어요.",
                TutorialTarget.WorkshopCardList),
            new TutorialStep(Mer, "공방에는 수용량 제한이 있어요. 사용량을 잘 확인하세요.",
                TutorialTarget.WorkshopUsage),
            new TutorialStep(Mer, TrySlider,
                TutorialTarget.WorkshopCardList),
            new TutorialStep(Mer, "[가공 확정]을 눌러 가공해 보세요.",
                TutorialTarget.WorkshopConfirm, Tap),
            // 17~19 매대
            new TutorialStep(Mer, "물건은 매대에 진열해야 팔려요. 진열하지 않은 물건은 창고로 들어가요.",
                TutorialTarget.CounterCardList),
            new TutorialStep(Mer, TrySlider,
                TutorialTarget.CounterCardList),
            new TutorialStep(Mer, "준비가 끝났다면 [영업 개시]를 눌러 보세요. 영업을 시작하면 모험가들이 와서 물건을 사 가요.",
                TutorialTarget.CounterOpen, Tap),
            // 20 결산
            new TutorialStep(Mer, "결산은 여러 쪽이에요. 첫 쪽은 매출과 지출, 순이익이고, 다음 쪽은 공방 가공 결과예요. 선물 거래가 있는 날엔 한 쪽이 더 있어요. [다음 ▶]으로 넘겨 보세요.",
                TutorialTarget.SettlementFrame),
            // 21~22 전투
            new TutorialStep(Adv, "모험가들은 여러분에게서 산 물건을 가지고 던전을 공략하러 가요. 결과가 나오면 오늘 밤 모험가들이 얼마나 보급받았는지 보급률 카드로 보여 줘요.",
                TutorialTarget.NightScreen),
            new TutorialStep(Adv, "이 두 게이지는 모험가와 던전의 체력이에요. 던전 체력을 0으로 만들면 대성공, 모험가 체력이 먼저 떨어지면 실패, 그 외에는 성공이에요. 남은 던전 체력은 다음 날로 이어지고, 7일 안에 못 깨면 던전이 폭주해요.",
                TutorialTarget.NightGauges),
            // 23 마무리
            new TutorialStep(Adv, "이후로는 같은 흐름으로 반복돼요. 이제 튜토리얼은 끝이에요, 행운을 빌어요!",
                TutorialTarget.None),
        };

        public static IReadOnlyList<TutorialStep> Steps => steps;
        public static int Count => steps.Length;

        /// <summary>이 대상을 보여 줄 때 떠 있어야 하는 탭. 탭과 무관한 대상(팝업·결산·밤 화면)은 null.</summary>
        public static ShopTab? TabOf(TutorialTarget target)
        {
            switch (target)
            {
                case TutorialTarget.InfoQuotePanel:
                case TutorialTarget.InfoBoard:
                case TutorialTarget.InfoDungeon:
                case TutorialTarget.NavInfo:
                    return ShopTab.Info;
                case TutorialTarget.TradeCardList:
                case TutorialTarget.TradeQuantity:
                case TutorialTarget.TradeSummaryLeft:
                case TutorialTarget.TradeConfirm:
                    return ShopTab.Trade;
                case TutorialTarget.WorkshopCardList:
                case TutorialTarget.WorkshopUsage:
                case TutorialTarget.WorkshopConfirm:
                    return ShopTab.Workshop;
                case TutorialTarget.CounterCardList:
                case TutorialTarget.CounterOpen: // 영업 개시 CTA는 매대 탭에 있다(창고 탭 요약 줄에는 CTA가 없다).
                    return ShopTab.Counter;
                case TutorialTarget.LabCardList: return ShopTab.Lab;
                default: return null;
            }
        }

        /// <summary>TapTarget 단계에서 누르면 열리는 탭(내비 칸, 또는 확정을 마치면 화면이 넘겨 주는 다음 탭). 탭과 무관하면 null.</summary>
        public static ShopTab? TapTabOf(TutorialTarget target)
        {
            switch (target)
            {
                case TutorialTarget.NavInfo: return ShopTab.Info;
                case TutorialTarget.TradeConfirm: return ShopTab.Workshop; // 매입 확정이 끝나면 거래 탭이 공방으로 보낸다
                case TutorialTarget.WorkshopConfirm: return ShopTab.Counter; // 가공 확정이 끝나면 공방 탭이 매대로 보낸다
                default: return null;
            }
        }
    }
}
