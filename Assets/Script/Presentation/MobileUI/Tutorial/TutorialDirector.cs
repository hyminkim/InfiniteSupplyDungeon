using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 첫 실행 튜토리얼의 상태 머신(<see cref="TutorialScript"/>의 24칸을 차례로 진행). 새 게임 1일차의 첫 ShopOps 바인딩에서
    /// 새 게임을 시작할 때마다 나온다(이전에 끝냈거나 건너뛰었어도). 끝나거나 건너뛰면 키를 기록하고 모든 보류를 푼다(키는 기록만 하고 시작 조건으로 쓰지 않는다).
    ///
    /// 화면이 알아서 하는 일(탭 전환·팝업·단계 전이)을 관찰해 단계를 넘긴다: 탭은 <see cref="ShopOpsScreen.TabChanged"/>,
    /// 확인 창은 <see cref="ConfirmPopup.IsOpen"/>, 단계는 세션 Phase를 매 프레임 읽는다.
    /// 보류 훅(<see cref="ShopOpsScreen.BeforeMorningPopups"/>, <see cref="NightScreen.BeforeStart"/>)으로 밤 연출 시작과 다음 날 아침 팝업 연쇄를 미룬다.
    /// 확인 창이 떠 있는 동안에는 오버레이를 숨겨 창이 눌리게 한다(0~3단계의 아침 소식 창은 하이라이트 대상이라 숨기지 않는다).
    /// </summary>
    public sealed class TutorialDirector : MonoBehaviour
    {
        [SerializeField] TutorialOverlay overlay;
        [SerializeField] GameScreenRouter router;
        [SerializeField] ShopOpsScreen shopOps;
        [SerializeField] NightScreen night;
        [SerializeField] SettlementPopup settlement;

        enum Wait
        {
            None,
            PopupClosed,
            Settlement,
            Night,
            NextDay,
        }

        bool decided;       // 첫 ShopOps 바인딩에서 시작 여부를 정했는지
        bool active;
        bool awaitingFirst; // 1단계: 아침 소식이 뜨길 기다린다(최대 몇 프레임)
        int firstFrames;
        int index;
        Wait wait;
        int waitTarget;
        bool switching;
        Action nightStart;
        Action morningStart;
        readonly List<RectTransform> targets = new List<RectTransform>();
        readonly List<RectTransform> avoid = new List<RectTransform>();

        /// <summary>지금 진행 중인 단계 번호(0부터). 튜토리얼이 꺼져 있으면 -1.</summary>
        public int CurrentIndex => active ? index : -1;
        public bool IsActive => active;
        /// <summary>튜토리얼이 진행 중인지(도움말 [?] 버튼이 숨는 조건).</summary>
        public static bool Running { get; private set; }
        /// <summary>오버레이가 보이는 중인지(숨은 대기 중이면 false).</summary>
        public bool IsOverlayVisible => overlay != null && overlay.IsVisible;
        public TutorialOverlay Overlay => overlay;

        void Awake()
        {
            if (overlay != null)
            {
                overlay.NextClicked += Next;
                overlay.SkipClicked += Skip;
            }
            if (router != null) router.DayStarted += OnDayStarted;
            if (shopOps != null)
            {
                shopOps.TabChanged += OnTabChanged;
                shopOps.BeforeMorningPopups = HoldMorning;
            }
            if (night != null) night.BeforeStart = HoldNight;
            if (overlay != null) overlay.SetVisible(false);
        }

        void OnDestroy()
        {
            Running = false;
            if (overlay != null)
            {
                overlay.NextClicked -= Next;
                overlay.SkipClicked -= Skip;
            }
            if (router != null) router.DayStarted -= OnDayStarted;
            if (shopOps != null)
            {
                shopOps.TabChanged -= OnTabChanged;
                shopOps.BeforeMorningPopups = null;
            }
            if (night != null) night.BeforeStart = null;
        }

        // ── 시작 ────────────────────────────────────────────────

        void OnDayStarted()
        {
            if (decided) return; // 첫 ShopOps 바인딩만 본다. 이어하기(Day ≥ 2)는 시작하지 않는다.
            decided = true;
            var session = router != null ? router.Session : null;
            if (session == null || session.Day != 1) return;

            active = true;
            Running = true;
            awaitingFirst = true;
            firstFrames = 0;
            index = 0;
            wait = Wait.None;
        }

        // ── 보류 훅 ─────────────────────────────────────────────

        bool HoldNight(Action continuation)
        {
            if (!active) return false;
            nightStart = continuation;
            return true;
        }

        bool HoldMorning(Action continuation)
        {
            // 1일차의 아침 소식(0~3단계)은 보류하지 않는다. 밤 전투 단계 이후(= 다음 날 아침)부터 18단계가 끝날 때까지 미룬다.
            if (!active || index < IndexOf(TutorialTarget.NightScreen)) return false;
            morningStart = continuation;
            return true;
        }

        static int IndexOf(TutorialTarget target)
        {
            var steps = TutorialScript.Steps;
            for (int i = 0; i < steps.Count; i++)
                if (steps[i].Target == target) return i;
            return -1;
        }

        // ── 매 프레임 ───────────────────────────────────────────

        void Update()
        {
            if (!active) return;
            var session = router != null ? router.Session : null;
            if (session == null) return;

            var popup = ConfirmPopup.Instance;
            bool confirmOpen = popup != null && popup.IsOpen;
            bool newsOpen = MorningNewsPopup.Instance != null && MorningNewsPopup.Instance.IsOpen;
            bool popupOpen = confirmOpen || newsOpen; // 아침 소식 창이나 확인 창이 떠 있다

            if (awaitingFirst)
            {
                if (popupOpen || ++firstFrames > 3)
                {
                    awaitingFirst = false;
                    GoTo(0);
                }
                return;
            }

            CatchUp(session);
            if (!active) return;

            // 숨은 대기
            if (wait != Wait.None)
            {
                if (WaitSatisfied(session, popupOpen))
                {
                    wait = Wait.None;
                    GoTo(waitTarget);
                }
                else
                {
                    overlay.SetVisible(false);
                    return;
                }
            }

            var step = TutorialScript.Steps[index];

            // 0~3단계: 플레이어가 [다음] 전에 아침 소식의 [확인]을 눌러 닫았으면 그대로 다음 단계로 간다.
            if ((step.Target == TutorialTarget.MorningNews || step.Target == TutorialTarget.MorningIntro) && !newsOpen)
            {
                GoTo(index + 1);
                return;
            }

            // [영업 개시] 단계: 확인 창을 거쳐 영업이 시작되면(Phase가 ShopOps를 떠나면) 다음으로, 결산 창이 뜰 때까지 숨는다.
            if (step.Target == TutorialTarget.CounterOpen && session.Phase != GamePhase.ShopOps)
            {
                BeginWait(Wait.Settlement, index + 1);
                return;
            }

            // 확인 창이 떠 있으면 오버레이를 숨겨 창 버튼이 눌리게 한다(아침 소식 단계는 소식 창이 구멍이라 그대로 둔다). 창이 닫히면 같은 단계가 다시 보인다.
            bool suspended = (IsMorningPhase(step.Target) ? confirmOpen : popupOpen);
            overlay.SetVisible(!suspended);
            if (!suspended) PushTargets(step);
        }

        // 플레이어가 구멍으로 먼저 진행해 버린 경우(예: 결산 창의 [확인])에 단계를 현재 화면에 맞춘다.
        void CatchUp(GameSession session)
        {
            int nightIdx = IndexOf(TutorialTarget.NightScreen);
            int settleIdx = IndexOf(TutorialTarget.SettlementFrame);
            if (session.Phase == GamePhase.Night && index < nightIdx)
            {
                wait = Wait.None;
                GoTo(nightIdx);
            }
            else if (session.Phase == GamePhase.Settlement && index < settleIdx)
            {
                wait = Wait.None;
                GoTo(settleIdx);
            }
        }

        bool WaitSatisfied(GameSession session, bool popupOpen)
        {
            switch (wait)
            {
                case Wait.PopupClosed: return !popupOpen;
                case Wait.Settlement: return session.Phase == GamePhase.Settlement;
                case Wait.Night: return session.Phase == GamePhase.Night;
                case Wait.NextDay: return session.Phase == GamePhase.ShopOps;
                default: return true;
            }
        }

        void BeginWait(Wait kind, int nextIndex)
        {
            wait = kind;
            waitTarget = nextIndex;
            overlay.SetVisible(false);
        }

        // ── 진행 ────────────────────────────────────────────────

        /// <summary>[다음]을 누른 것과 같다(검증·자동화용). 내비 칸을 눌러야 하는 단계에서는 그 탭으로 옮긴 것과 같다.</summary>
        public void Next()
        {
            if (!active || awaitingFirst || wait != Wait.None) return;
            var step = TutorialScript.Steps[index];
            var popup = ConfirmPopup.Instance;
            bool popupOpen = (popup != null && popup.IsOpen) || (MorningNewsPopup.Instance != null && MorningNewsPopup.Instance.IsOpen);

            if (step.Advance == TutorialAdvance.TapTarget)
            {
                var tap = TutorialScript.TapTabOf(step.Target);
                if (tap.HasValue && shopOps != null) shopOps.SetTab(tap.Value); // TabChanged가 단계를 넘긴다.
                else if (!HasUiHole()) GoTo(index + 1); // 대상이 없어 누를 수 없는 경우의 탈출구(영업 개시는 직접 눌러야 한다)
                return;
            }

            switch (step.Target)
            {
                case TutorialTarget.SettlementFrame:
                    BeginWait(Wait.Night, index + 1);
                    break;
                case TutorialTarget.NightGauges:
                    ReleaseNight();
                    BeginWait(Wait.NextDay, index + 1);
                    break;
                case TutorialTarget.None:
                    Finish();
                    break;
                case TutorialTarget.MorningIntro:
                    GoTo(index + 1); // 인사 → 목표 → 상단 바 안내: 창은 그대로 열어 둔다.
                    break;
                case TutorialTarget.TopBar:
                    GoTo(index + 1);
                    break;
                default:
                    // 아침 소식(1단계)·경고가 달린 매입 확인: 창이 떠 있으면 닫힐 때까지 기다렸다가 다음 단계로 넘어간다.
                    if (popupOpen) BeginWait(Wait.PopupClosed, index + 1);
                    else GoTo(index + 1);
                    break;
            }
        }

        static bool IsMorningPhase(TutorialTarget target) =>
            target == TutorialTarget.MorningIntro || target == TutorialTarget.MorningNews || target == TutorialTarget.TopBar;

        // 상단 바 안내 동안에만 아침 소식의 어두운 막을 숨겨 바가 구멍 속에서 밝게 보이게 한다.
        static void SetNewsBackdrop(bool visible) { var news = MorningNewsPopup.Instance; if (news != null) news.SetBackdropVisible(visible); }

        bool HasUiHole() => targets.Count > 0;

        // 매입/가공 확정 단계에서 확정 버튼이 꺼져 있으면(살 것·가공할 것이 없으면) true. [다음]은 확정 없이 다음 탭으로 넘긴다.
        bool NothingToConfirm(TutorialTarget target)
        {
            SummaryBar summary = null;
            if (target == TutorialTarget.TradeConfirm) summary = Tab<TradeTab>()?.Summary;
            else if (target == TutorialTarget.WorkshopConfirm) summary = Tab<WorkshopTab>()?.Summary;
            else return false;
            return summary == null || !summary.CtaInteractable;
        }

        /// <summary>[건너뛰기]: 확인 후 튜토리얼을 끝내고 일반 진행으로 돌아간다. 확인 창은 오버레이 뒤에 깔리므로 묻는 동안 오버레이를 잠시 숨긴다.</summary>
        public void Skip()
        {
            if (!active) return;
            var popup = ConfirmPopup.Instance;
            if (popup == null) { Finish(); return; }
            bool wasVisible = overlay != null && overlay.IsVisible;
            if (wasVisible) overlay.SetVisible(false);
            popup.Show(TutorialText.SkipConfirmTitle, TutorialText.SkipConfirmBody, Finish, "건너뛰기", true,
                onCancelAction: () => { if (active && wasVisible && overlay != null) overlay.SetVisible(true); });
        }

        void Finish()
        {
            if (!active) return;
            active = false;
            Running = false;
            awaitingFirst = false;
            wait = Wait.None;
            PlayerPrefs.SetInt(TutorialScript.DoneKey, 1);
            PlayerPrefs.Save();
            if (overlay != null) overlay.SetVisible(false);
            SetNewsBackdrop(true);
            ReleaseNight();
            var morning = morningStart;
            morningStart = null;
            morning?.Invoke();
        }

        void ReleaseNight()
        {
            var start = nightStart;
            nightStart = null;
            start?.Invoke();
        }

        // 단계에 들어간다: 필요한 탭으로 옮기고, 대사·대상을 오버레이에 알린다.
        void GoTo(int next)
        {
            if (next >= TutorialScript.Count)
            {
                Finish();
                return;
            }
            index = Mathf.Max(0, next);
            wait = Wait.None;
            var step = TutorialScript.Steps[index];
            SetNewsBackdrop(step.Target != TutorialTarget.TopBar);
            var session = router != null ? router.Session : null;

            var tab = TutorialScript.TabOf(step.Target);
            if (tab.HasValue && shopOps != null && session != null && session.Phase == GamePhase.ShopOps && shopOps.CurrentTab != tab.Value)
                SwitchTab(tab.Value);
            SelectInfoSubTab(step.Target);

            bool showNext = step.Advance == TutorialAdvance.Next;
            overlay.SetStep(step, true);
            PushTargets(step);
            // 눌러야 하는 대상이 없으면(구멍이 없으면), 또는 확정 버튼이 꺼져 확정할 게 없으면 [다음]을 보여 막히지 않게 한다.
            overlay.SetStep(step, showNext || targets.Count == 0 || NothingToConfirm(step.Target));
            overlay.SetVisible(true);
        }

        // 시세 단계는 시세, 게시판 단계는 게시판 하위 탭을 띄운다. 게시판 다음 단계(정보 탭 안내)에서 시세로 되돌려 둔다.
        void SelectInfoSubTab(TutorialTarget target)
        {
            var info = Tab<InfoTab>();
            if (info == null) return;
            if (target == TutorialTarget.InfoBoard) info.SelectSubTab(InfoSubTab.Board);
            else if (target == TutorialTarget.InfoDungeon) info.SelectSubTab(InfoSubTab.Dungeon);
            else if (target == TutorialTarget.InfoQuotePanel || target == TutorialTarget.NavInfo) info.SelectSubTab(InfoSubTab.Quote);
        }

        void SwitchTab(ShopTab tab)
        {
            switching = true;
            try { shopOps.SetTab(tab); }
            finally { switching = false; }
        }

        void OnTabChanged(ShopTab tab)
        {
            if (!active || switching || awaitingFirst || wait != Wait.None) return;
            var step = TutorialScript.Steps[index];

            if (step.Advance == TutorialAdvance.TapTarget)
            {
                var tap = TutorialScript.TapTabOf(step.Target);
                if (tap.HasValue && tab == tap.Value)
                {
                    GoTo(index + 1);
                    return;
                }
            }

            // 그 밖의 탭 이동은 되돌려 단계가 어긋나지 않게 한다.
            var shown = TutorialScript.TabOf(step.Target);
            if (shown.HasValue && tab != shown.Value && shopOps != null) SwitchTab(shown.Value);
        }

        // ── 대상 해석 ───────────────────────────────────────────

        void PushTargets(TutorialStep step)
        {
            targets.Clear();
            CollectTargets(step.Target, targets);
            avoid.Clear();
            if (step.Target == TutorialTarget.InfoQuotePanel || step.Target == TutorialTarget.InfoBoard || step.Target == TutorialTarget.InfoDungeon)
            {
                var buttons = Tab<InfoTab>()?.SubTabButtons;
                if (buttons != null)
                    foreach (var button in buttons)
                        if (button != null) Add(avoid, button.transform as RectTransform);
            }
            overlay.SetTargets(targets, avoid);
        }

        void CollectTargets(TutorialTarget target, List<RectTransform> list)
        {
            if (shopOps == null) return;
            switch (target)
            {
                case TutorialTarget.MorningNews:
                    Add(list, MorningNewsPopup.Instance != null ? MorningNewsPopup.Instance.HighlightRect : null);
                    break;
                case TutorialTarget.InfoQuotePanel:
                    Add(list, Tab<InfoTab>()?.QuoteTableRect);
                    break;
                case TutorialTarget.InfoBoard:
                    Add(list, Tab<InfoTab>()?.BoardRect);
                    break;
                case TutorialTarget.InfoDungeon:
                    Add(list, Tab<InfoTab>()?.DungeonRect);
                    break;
                case TutorialTarget.TopBar:
                    Add(list, shopOps.TopBar != null ? shopOps.TopBar.Rect : null);
                    break;
                case TutorialTarget.NavInfo:
                    Add(list, shopOps.Nav != null ? shopOps.Nav.CellRect(ShopTab.Info) : null);
                    break;
                case TutorialTarget.TradeCardList:
                    Add(list, Tab<TradeTab>()?.CardListRect);
                    break;
                case TutorialTarget.TradeQuantity:
                    var card = Tab<TradeTab>()?.FirstCard;
                    Add(list, card != null ? card.ControlsRect : null);
                    break;
                case TutorialTarget.TradeSummaryLeft:
                    var tradeSummary = Tab<TradeTab>()?.Summary;
                    Add(list, tradeSummary != null ? tradeSummary.LeftRect : null);
                    Add(list, shopOps.TopBar != null ? shopOps.TopBar.GoldRect : null);
                    break;
                case TutorialTarget.TradeConfirm:
                    var confirm = Tab<TradeTab>()?.Summary;
                    Add(list, confirm != null ? confirm.CtaRect : null);
                    break;
                case TutorialTarget.WorkshopConfirm:
                    var craftConfirm = Tab<WorkshopTab>()?.Summary;
                    Add(list, craftConfirm != null ? craftConfirm.CtaRect : null);
                    break;
                case TutorialTarget.WorkshopCardList:
                    Add(list, Tab<WorkshopTab>()?.CardListRect);
                    break;
                case TutorialTarget.WorkshopUsage:
                    var workshopSummary = Tab<WorkshopTab>()?.Summary;
                    Add(list, workshopSummary != null ? workshopSummary.MiddleRect : null);
                    break;
                case TutorialTarget.CounterCardList:
                    Add(list, Tab<CounterTab>()?.CardListRect);
                    break;
                case TutorialTarget.LabCardList:
                    Add(list, Tab<LabTab>()?.CardListRect);
                    break;
                case TutorialTarget.CounterOpen:
                    var open = Tab<CounterTab>()?.Summary;
                    Add(list, open != null ? open.CtaRect : null);
                    break;
                case TutorialTarget.SettlementFrame:
                    Add(list, settlement != null ? settlement.Frame : null);
                    break;
                case TutorialTarget.NightGauges:
                    if (night != null)
                    {
                        Add(list, night.AdventurerGaugeRect);
                        Add(list, night.MonsterGaugeRect);
                    }
                    break;
            }
        }

        T Tab<T>() where T : ShopTabView => shopOps != null ? shopOps.GetTab<T>() : null;

        // 꺼진 대상은 넣지 않는다: 넣으면 구멍도 [다음]도 없는 화면에 갇힌다(대상 없음 → [다음] 표시 폴백이 살아 있어야 한다).
        static void Add(List<RectTransform> list, RectTransform rect)
        {
            if (rect != null && rect.gameObject.activeInHierarchy) list.Add(rect);
        }
    }
}
