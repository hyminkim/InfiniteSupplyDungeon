using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 첫 실행 튜토리얼 24칸(기획서 §2.2의 18단계; 12단계는 창고 표 설명 12a와 연구소 탭 안내 12b로 나눴고, 2단계 뒤에 길드 게시판 안내 2b를, 5·9단계 뒤에 슬라이더 직접 조작 5b·9b와 가공 확정 9c를, 14단계 앞에 진열 슬라이더 조작 10b를 더했다. 7단계 매입 확정과 9c 가공 확정은 플레이어가 실제로 확정해야 넘어간다). 순수 C#이다.
    /// 화자·대사·하이라이트 대상·진행 방식이 모두 여기 한 곳의 데이터다.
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
            // 1 소문 팝업(1일차)
            new TutorialStep(Adv, "어서 오세요, 새내기 상인님! 저는 모험가 길드장이에요. 이 소문 팝업은 그날 생긴 소문을 보여 줘요. 오늘 나온 첫 소문도 한번 읽어 보세요.",
                TutorialTarget.RumourPopup),
            // 2 시세(정보 탭의 오늘의 시세)
            new TutorialStep(Mer, "물건 가격은 상인 길드가 정해요. 여기서 오늘 가격을 확인할 수 있어요.",
                TutorialTarget.InfoQuotePanel),
            // 2b 길드 게시판(정보 탭의 게시판 하위 탭)
            new TutorialStep(Mer, "여기는 길드 게시판이에요. 지금까지 나온 소문이 날짜별로 쌓여요. 화면을 드래그하면 아래로 내려 볼 수 있어요.",
                TutorialTarget.InfoBoard),
            // 3~7 원재료 매입
            new TutorialStep(Mer, "소문과 시세는 언제든 여기 '정보' 탭에서 다시 볼 수 있어요.",
                TutorialTarget.NavInfo),
            new TutorialStep(Mer, "오늘 매입할 수 있는 원재료 품목이에요.",
                TutorialTarget.TradeCardList),
            new TutorialStep(Mer, "슬라이더로 수량을 정해요. [-] [+] 버튼을 누르거나 숫자를 직접 입력해도 돼요.",
                TutorialTarget.TradeQuantity),
            // 5b 매입 슬라이더 직접 조작
            new TutorialStep(Mer, TrySlider,
                TutorialTarget.TradeCardList),
            new TutorialStep(Mer, "지금 가진 돈과 전체 매입 비용은 여기서 확인하세요.",
                TutorialTarget.TradeSummaryLeft),
            new TutorialStep(Mer, "[매입 확정]을 눌러 원재료를 매입해 보세요.",
                TutorialTarget.TradeConfirm, Tap),
            // 8~9 공방
            new TutorialStep(Mer, "원재료는 공방에서 모험가들이 쓰는 물건으로 가공해야 해요. 가공한 물건은 다음 날 판매할 수 있어요.",
                TutorialTarget.WorkshopCardList),
            new TutorialStep(Mer, "공방에는 수용량 제한이 있어요. 사용량을 잘 확인하세요.",
                TutorialTarget.WorkshopUsage),
            // 9b 가공 슬라이더 직접 조작
            new TutorialStep(Mer, TrySlider,
                TutorialTarget.WorkshopCardList),
            // 9c 가공 확정
            new TutorialStep(Mer, "[가공 확정]을 눌러 가공해 보세요.",
                TutorialTarget.WorkshopConfirm, Tap),
            // 10~11 매대
            new TutorialStep(Mer, "물건은 매대에 진열해야 팔려요. 진열하지 않은 물건은 창고로 들어가요.",
                TutorialTarget.CounterCardList),
            new TutorialStep(Mer, "영업을 시작하기 전에 창고를 확인해 볼까요? 아래의 '창고' 탭을 눌러 보세요.",
                TutorialTarget.NavWarehouse, Tap),
            // 12a~12b 창고
            new TutorialStep(Mer, "창고에서는 내가 가진 물건을 한눈에 확인할 수 있어요.",
                TutorialTarget.WarehouseTable),
            new TutorialStep(Mer, "이어서 연구소로 가 볼까요? '연구소' 탭을 눌러 보세요.",
                TutorialTarget.NavLab, Tap),
            // 13 연구소
            new TutorialStep(Lab, "여기는 연구소예요. 시설 확장, 물건 품질 향상, 선물 거래를 연구할 수 있어요. 연구에는 마석이 필요하답니다.",
                TutorialTarget.LabCardList),
            // 10b 진열 슬라이더 직접 조작(영업 개시 직전)
            new TutorialStep(Mer, TrySlider,
                TutorialTarget.CounterCardList),
            // 14 영업 개시
            new TutorialStep(Mer, "준비가 끝났다면 [영업 개시]를 눌러 보세요. 영업을 시작하면 모험가들이 와서 물건을 사 가요.",
                TutorialTarget.CounterOpen, Tap),
            // 15 결산
            new TutorialStep(Mer, "여기서 오늘의 영업 결과를 확인할 수 있어요. 내용이 길면 화면을 드래그해서 아래로 내려 볼 수 있어요.",
                TutorialTarget.SettlementFrame),
            // 16~17 전투
            new TutorialStep(Adv, "모험가들은 여러분에게서 산 물건을 가지고 던전을 공략하러 가요.",
                TutorialTarget.NightScreen),
            new TutorialStep(Adv, "이 두 게이지는 모험가와 던전의 체력이에요. 던전 체력을 0으로 만들면 대성공, 모험가 체력이 먼저 떨어지면 실패, 그 외에는 성공이에요. 남은 던전 체력은 다음 날로 이어지고, 7일 안에 못 깨면 마을이 멸망해요.",
                TutorialTarget.NightGauges),
            // 18 다음 날 아침
            new TutorialStep(Adv, "아침이 오면 또 하루가 시작돼요. 이렇게 하루가 반복돼요. 이제 튜토리얼은 끝이에요, 행운을 빌어요!",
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
                    return ShopTab.Info;
                case TutorialTarget.NavInfo:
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
                case TutorialTarget.NavWarehouse:
                case TutorialTarget.CounterOpen: // 영업 개시 CTA는 매대 탭에 있다(창고 탭 요약 줄에는 CTA가 없다).
                    return ShopTab.Counter;
                case TutorialTarget.WarehouseTable:
                case TutorialTarget.NavLab:
                    return ShopTab.Warehouse;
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
                case TutorialTarget.NavWarehouse: return ShopTab.Warehouse;
                case TutorialTarget.NavLab: return ShopTab.Lab;
                case TutorialTarget.TradeConfirm: return ShopTab.Workshop; // 매입 확정이 끝나면 거래 탭이 공방으로 보낸다
                case TutorialTarget.WorkshopConfirm: return ShopTab.Counter; // 가공 확정이 끝나면 공방 탭이 매대로 보낸다
                default: return null;
            }
        }
    }
}
