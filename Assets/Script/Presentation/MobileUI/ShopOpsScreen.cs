using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// ShopOps 화면. 상단 바·하단 내비·일러스트·탭 호스트를 이어 준다. 현재 탭은 이 컴포넌트가 가지고 있고,
    /// 활성 탭에만 <c>Refresh</c>를 부른다(상단 바는 항상). 일러스트 키는 활성 탭이 정한다(정보 탭은 하위 탭을 따라 바뀐다).
    /// 새 하루가 시작되면(<see cref="GameScreenRouter.DayStarted"/>) 정보 탭으로 돌아가고, 아침 팝업을 차례로 띄운다(던전 → 습격 → 오늘의 소문 → 시세 → 선물; 게임 오버면 던전 → 습격 → 게임 오버에서 끝나고 타이틀로 돌아간다). 전투 결과는 밤 화면에서 이미 보여 주므로 아침에 다시 띄우지 않는다.
    /// 탭이 다른 탭으로 보내 달라고 요청하면(<see cref="ShopTabView.TabRequested"/>) 그 탭으로 옮긴다.
    /// </summary>
    public sealed class ShopOpsScreen : MonoBehaviour
    {
        [SerializeField] TopStatusBar topBar;
        [SerializeField] BottomNav nav;
        [SerializeField] SkinImage illustration;

        [Tooltip("뒤→앞 레이어를 겹쳐 쌓는 일러스트. 레이어 스프라이트가 없으면 꺼지고 단일 illustration을 쓴다.")]
        [SerializeField] LayeredIllustration layered;

        [Tooltip("패널 높이 분할. 거래 탭의 현물|선물 바가 보이면 그 높이만큼 패널을 키운다.")]
        [SerializeField] ShopOpsLayout layout;

        [Tooltip("ShopTab 순서대로: InfoTab, TradeTab, WorkshopTab, CounterTab, WarehouseTab, LabTab")]
        [SerializeField] GameObject[] tabPanels;

        [Tooltip("패널 프레임 오른쪽 위 [?]. 주제는 현재 탭을 따른다.")]
        [SerializeField] HelpButton helpButton;

        ShopTab current = ShopTab.Info;
        GameScreenRouter router;
        ShopTabView[] views;
        GameSession lastSession;
        ItemTable lastItems;
        bool pendingDayStart;
        bool morningChain; // 공략·습격·소문 팝업이 진행 중이면 선택 창을 미룬다(수리로 Changed가 올라와도 순서가 꼬이지 않게)
        bool wired;
        LayerAnimator animator;

        public ShopTab CurrentTab => current;
        public BottomNav Nav => nav;
        public TopStatusBar TopBar => topBar;

        /// <summary>탭이 바뀐 직후에 올라간다(내비 누름·자동 전환 모두). 튜토리얼이 구독한다.</summary>
        public event Action<ShopTab> TabChanged;

        /// <summary>
        /// 아침 팝업 연쇄를 시작하기 직전에 부른다. true를 돌려주면 연쇄를 미루고, 넘겨 준 이어가기 동작을 나중에 부르면 시작한다.
        /// 튜토리얼 18단계가 쓴다. 비어 있으면 곧바로 시작한다.
        /// </summary>
        public Func<Action, bool> BeforeMorningPopups;

        /// <summary>해당 형식의 탭 뷰(없으면 null). 튜토리얼이 하이라이트 대상을 찾을 때 읽는다.</summary>
        public T GetTab<T>() where T : ShopTabView
        {
            Wire();
            if (views == null) return null;
            foreach (var view in views)
                if (view is T typed) return typed;
            return null;
        }

        /// <summary>일러스트 레이어의 RectTransform(없거나 꺼져 있으면 null).</summary>

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;

            views = new ShopTabView[tabPanels != null ? tabPanels.Length : 0];
            for (int i = 0; i < views.Length; i++)
            {
                if (tabPanels[i] == null) continue;
                views[i] = tabPanels[i].GetComponent<ShopTabView>();
                if (views[i] == null) continue;
                views[i].TabRequested += SetTab;
                views[i].IllustrationChanged += ApplyIllustration;
            }

            if (nav != null) nav.TabSelected += SetTab;
            if (topBar != null)
            {
                topBar.WarehouseTapped += () => SetTab(ShopTab.Warehouse);
                topBar.DungeonTapped += OpenDungeonInfo;
            }
            if (helpButton != null) helpButton.Resolve = ResolveHelp;

            // 프레임 애니메이터는 layered와 같은 오브젝트에 있다(없어도 동작한다).
            if (layered != null) animator = layered.GetComponent<LayerAnimator>();

            SetTab(current);
        }

        /// <summary>상단 바 던전 칸을 눌렀을 때: 정보 탭의 던전 하위 탭으로.</summary>
        public void OpenDungeonInfo()
        {
            SetTab(ShopTab.Info);
            var info = GetTab<InfoTab>();
            if (info != null) info.SelectSubTab(InfoSubTab.Dungeon);
        }

        // [?] 내용: 지금 탭의 설명. 정보 탭은 하위 탭 문구가 덧붙는다.
        (string title, string body) ResolveHelp()
        {
            switch (current)
            {
                case ShopTab.Info:
                    var info = GetTab<InfoTab>();
                    return info != null ? HelpText.ForInfo(info.CurrentSubTab) : HelpText.For(HelpTopic.Info);
                case ShopTab.Trade: return HelpText.For(HelpTopic.Trade);
                case ShopTab.Workshop: return HelpText.For(HelpTopic.Workshop);
                case ShopTab.Counter: return HelpText.For(HelpTopic.Counter);
                case ShopTab.Warehouse: return HelpText.For(HelpTopic.Warehouse);
                default: return HelpText.For(HelpTopic.Lab);
            }
        }

        /// <summary>라우터가 바인딩할 때 불러 새 하루 이벤트를 구독한다.</summary>
        public void Attach(GameScreenRouter owner)
        {
            Detach();
            router = owner;
            if (router != null) router.DayStarted += OnDayStarted;
        }

        public void Detach()
        {
            if (router != null) router.DayStarted -= OnDayStarted;
            router = null;
        }

        void OnDestroy() => Detach();

        void OnDayStarted()
        {
            Wire();
            pendingDayStart = true;
            SetTab(ShopTab.Trade); // 하루는 거래 탭에서 시작한다. 시세는 아침 팝업(오늘의 시세)으로 먼저 보여 준다.
        }

        public void Refresh(GameSession session, ItemTable items)
        {
            Wire();
            lastSession = session;
            lastItems = items;

            // 일러스트 포즈는 날짜로 정해진다: 하루 동안 같고 다음 날 바뀐다. 탭 일러스트가 적용되기 전에 날짜를 알려 둔다.
            if (animator != null && session != null) animator.SetDay(session.Day);

            if (topBar != null) topBar.Refresh(session);

            // 새 하루: 정보 탭의 하위 탭은 시세로 맞춰 두고(탭 자체는 바꾸지 않는다), 지난 밤 결과 팝업을 띄운다.
            if (pendingDayStart)
            {
                pendingDayStart = false;
                if (views.Length > 0 && views[(int)ShopTab.Info] is InfoTab info)
                {
                    info.Refresh(session, items);
                    info.SelectSubTab(InfoSubTab.Quote);
                }

                // 오늘 아침 팝업 순서: 습격 → 오늘의 소문 → 오늘의 시세 → 선물 → 선택 대기 계약.
                // 1일차에는 지난 밤이 없으므로 환영 소문(오늘의 소문)만 띄운다. 튜토리얼이 연쇄를 미루게 할 수 있다.
                var capturedSession = session;
                var capturedItems = items;
                Action start = () => StartMorningChain(capturedSession, capturedItems);
                if (BeforeMorningPopups != null && BeforeMorningPopups(start)) morningChain = true; // 미루는 동안 선택 창도 미룬다.
                else start();
            }

            // 불러오기 등으로 선택 대기 계약이 있는 채 영업 준비에 들어온 경우에도 선택 창을 띄운다(고르기 전에는 거래가 막혀 있다).
            if (!morningChain) ShowPendingChoice(session, items);

            RefreshCurrent();
        }

        // ── 아침 팝업 연쇄: 습격 → 소문 ─────────────

        void StartMorningChain(GameSession session, ItemTable items)
        {
            var morning = session != null ? session.Morning : null;
            var popup = ConfirmPopup.Instance;
            if (morning != null && morning.Day == session.Day && popup != null)
            {
                morningChain = true;
                ShowDungeonPopup(session, items, morning);
                return;
            }

            // 1일차: 지난 밤이 없으니 게시판의 1일차 소문(환영 소문)만 보여 준다.
            if (session != null && morning == null && session.Day == 1 && popup != null)
            {
                string body = MorningNotice.RumourBody(RumoursOfDay(session, session.Day));
                if (body != null)
                {
                    morningChain = true;
                    popup.Show(MorningNotice.RumourTitle, body, () => ShowQuotePopup(session, items, null), "확인", false);
                    return;
                }
            }
            ShowQuotePopup(session, items, morning);
        }

        static System.Collections.Generic.IReadOnlyList<RumourView> RumoursOfDay(GameSession session, int day)
        {
            foreach (var entry in session.RumourBoard.Days)
                if (entry.Day == day) return entry.Rumours;
            return null;
        }

        // 던전: 어젯밤 공략했거나 기한이 임박했을 때만(문구가 null이면 건너뛴다).
        void ShowDungeonPopup(GameSession session, ItemTable items, MorningReport morning)
        {
            var popup = ConfirmPopup.Instance;
            string body = MorningNotice.DungeonBody(morning);
            if (popup == null || body == null) { ShowRaidPopup(session, items, morning); return; }
            popup.Show(MorningNotice.DungeonTitle, body, () => ShowRaidPopup(session, items, morning), "확인", false);
        }

        // 게임 오버: 끝 화면(패배/멸망) 덮개를 띄운다. 저장은 App이 이미 지웠다. 소문·시세·선물은 보여 주지 않는다.
        void ShowGameOverPopup(GameSession session, MorningReport morning)
        {
            var screen = GameOverScreen.Instance;
            morningChain = true; // 이후 선택 창이 뜨지 않게 한다.
            if (screen == null) { SceneManager.LoadScene(SceneNames.Title); return; }
            screen.Show(session, morning.Defeat);
        }

        void ShowRaidPopup(GameSession session, ItemTable items, MorningReport morning)
        {
            var popup = ConfirmPopup.Instance;
            bool gameOver = morning.Defeat != DefeatReason.None;
            if (popup == null)
            {
                if (gameOver) ShowGameOverPopup(session, morning); else ShowFuturesMorning(session, items, morning);
                return;
            }

            bool occurred = morning.Raid != null && morning.Raid.Occurred;
            // 습격이 없던 날은 습격 팝업 자체를 띄우지 않는다.
            if (!occurred)
            {
                if (gameOver) ShowGameOverPopup(session, morning); else ShowRumourPopup(session, items, morning);
                return;
            }
            // 게임이 끝났으면 수리 선택 없이 습격 결과만 보여 주고 게임 오버로 넘어간다.
            if (gameOver)
            {
                popup.Show(MorningNotice.RaidTitle, MorningNotice.RaidBody(morning.Raid, 0L, false, id => NameOfItem(items, id)),
                    () => ShowGameOverPopup(session, morning), "확인", false);
                return;
            }
            bool damaged = session.Shop.Warehouse.Damaged;
            string body = MorningNotice.RaidBody(morning.Raid, damaged ? session.Shop.Warehouse.RepairCost : 0L, damaged, id => NameOfItem(items, id));
            if (!damaged)
            {
                popup.Show(MorningNotice.RaidTitle, body, () => ShowRumourPopup(session, items, morning), "확인", false);
                return;
            }

            // 창고가 손상됐으면 [수리하기] / [닫기]. 골드가 모자라면 수리가 거절되고 같은 창을 다시 띄운다(창고 탭에서도 수리할 수 있다).
            popup.Show(MorningNotice.RaidTitle, body,
                () =>
                {
                    var result = session.RepairWarehouse();
                    if (result.Ok)
                    {
                        Toast.Show("창고를 수리했습니다");
                        ShowRumourPopup(session, items, morning);
                    }
                    else
                    {
                        Toast.Show(UiText.ErrorText(result.Error));
                        ShowRaidPopup(session, items, morning);
                    }
                },
                "수리하기", true, Audio.SoundKeys.SfxClick, "닫기",
                () => ShowRumourPopup(session, items, morning));
        }

        void ShowRumourPopup(GameSession session, ItemTable items, MorningReport morning)
        {
            var popup = ConfirmPopup.Instance;
            string body = MorningNotice.RumourBody(morning.Rumours);
            if (popup == null || body == null) { ShowQuotePopup(session, items, morning); return; }
            popup.Show(MorningNotice.RumourTitle, body, () => ShowQuotePopup(session, items, morning), "확인", false);
        }

        // 소문 다음, 선물 앞: 오늘의 시세를 한 장에 보여 준다(시세 행이 없으면 건너뛴다).
        void ShowQuotePopup(GameSession session, ItemTable items, MorningReport morning)
        {
            var popup = ConfirmPopup.Instance;
            // 튜토리얼 중에는 2단계가 정보 탭의 시세 표로 같은 내용을 가르치므로, 두 번 보여 주지 않고 건너뛴다.
            bool skip = TutorialDirector.Running;
            string body = popup != null && session != null && !skip ? MorningNotice.QuoteBody(session.Quote, id => NameOfItem(items, id)) : null;
            if (body == null) { ShowFuturesMorning(session, items, morning); return; }
            popup.Show(MorningNotice.QuoteTitle, body, () => ShowFuturesMorning(session, items, morning), "확인", false);
        }

        // ── 선물 거래: 아침 흐름 ────────────────────────────────

        /// <summary>아침 팝업(공략·습격·소문) 다음: 오늘 만기 알림(있으면) → 물량 부족 선택(있으면).</summary>
        void ShowFuturesMorning(GameSession session, ItemTable items, MorningReport morning)
        {
            morningChain = false;
            var popup = ConfirmPopup.Instance;
            var notice = morning != null ? morning.Futures : null;
            if (popup != null && !popup.IsOpen && FuturesText.HasMorningContent(notice))
            {
                popup.Show(FuturesText.MorningTitle, FuturesText.MorningBody(notice, id => NameOfItem(items, id)),
                    () => ShowPendingChoice(session, items), "확인", false);
                return;
            }
            ShowPendingChoice(session, items);
        }

        /// <summary>
        /// 선택 대기 중인 레버리지 계약이 있으면 첫 번째에 대해 선택 창을 띄운다. 닫을 수 없는 두 선택지 창이고, 고르면 세션이 Changed를 올려
        /// 이 화면이 다시 그려지면서 남은 선택이 있으면 이어서 다음 창을 띄운다.
        /// </summary>
        void ShowPendingChoice(GameSession session, ItemTable items)
        {
            var popup = ConfirmPopup.Instance;
            if (session == null || popup == null || popup.IsOpen) return;
            var pending = session.FuturesPendingChoices;
            if (pending.Count == 0) return;

            var choice = pending[0];
            int id = choice.ContractId;
            popup.Show(FuturesText.ChoiceTitle, FuturesText.ChoiceBody(choice, itemId => NameOfItem(items, itemId)),
                () => ChooseShortfall(session, items, id, Domain.FuturesShortfallChoice.DeliverPartial),
                FuturesText.DeliverPartialText, true, Audio.SoundKeys.SfxClick, FuturesText.ExtendText,
                () => ChooseShortfall(session, items, id, Domain.FuturesShortfallChoice.Extend));
        }

        void ChooseShortfall(GameSession session, ItemTable items, int contractId, Domain.FuturesShortfallChoice choice)
        {
            var result = session.ChooseFuturesShortfall(contractId, choice);
            if (!result.Ok) Toast.Show(UiText.ErrorText(result.Error));
            ShowPendingChoice(session, items); // 실패했거나 아직 남은 선택이 있으면 다시 띄운다(이미 떠 있으면 무시).
        }

        static string NameOfItem(ItemTable items, Domain.ItemId id) => items != null ? items.DisplayNameOf(id) : id.ToString();

        public void SetTab(ShopTab tab)
        {
            Wire();
            current = tab;
            if (nav != null) nav.SetSelected(tab);

            if (tabPanels != null)
                for (int i = 0; i < tabPanels.Length; i++)
                    if (tabPanels[i] != null) tabPanels[i].SetActive(i == (int)tab);

            ApplyIllustration();
            RefreshCurrent();
            TabChanged?.Invoke(tab);
        }

        void RefreshCurrent()
        {
            if (lastSession == null || views == null) return;
            int index = (int)current;
            if (index < views.Length && views[index] != null) views[index].Refresh(lastSession, lastItems);
            UpdatePanelExtra();
        }

        // 거래 탭의 현물|선물 바(해금 뒤 보임)는 카드 영역을 줄이므로 그만큼 패널을 키운다. 다른 탭에서는 0.
        void UpdatePanelExtra()
        {
            if (layout == null) return;
            float extra = 0f;
            int index = (int)ShopTab.Trade;
            if (current == ShopTab.Trade && views != null && index < views.Length && views[index] is TradeTab trade) extra = trade.ExtraPanelHeight;
            layout.SetExtraPanelHeight(extra);
        }

        void ApplyIllustration()
        {
            if (illustration == null || views == null) return;
            int index = (int)current;
            if (index >= views.Length || views[index] == null) return;

            var view = views[index];
            var keys = view.IllustrationLayerKeys;
            if (layered != null) layered.SetAdjust(view.IllustrationLayerAdjust);
            if (layered != null) layered.SetFocusY(view.IllustrationFocusY);
            bool useLayers = layered != null && keys != null && layered.TrySetKeys(keys);
            if (layered != null) layered.gameObject.SetActive(useLayers);
            if (animator != null) animator.SetActors(useLayers ? view.IllustrationActors : null);
            illustration.gameObject.SetActive(!useLayers);
            if (!useLayers) illustration.SetKey(view.IllustrationKey);
        }
    }
}
