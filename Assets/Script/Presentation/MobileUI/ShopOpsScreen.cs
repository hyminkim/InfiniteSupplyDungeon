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
    /// 새 하루가 시작되면(<see cref="GameScreenRouter.DayStarted"/>) 정보 탭으로 돌아가고, 아침 소식 한 장(어젯밤 결과 · 소문 · 시세)을 띄우고 이어 선물 알림·선택 창을 띄운다(게임 오버면 습격 팝업 → 끝 화면에서 끝난다). 전투 결과는 밤 화면에서 이미 보여 주므로 아침에 다시 띄우지 않는다.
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
        bool morningChain; // 아침 소식·습격 팝업이 진행 중이면 선택 창을 미룬다(수리로 Changed가 올라와도 순서가 꼬이지 않게)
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

                // 오늘 아침 순서: 아침 소식 → 선물 만기 알림 → 선택 대기 계약. 1일차에는 지난 밤이 없어 어젯밤 줄 없이 환영 소문과 시세만 보인다.
                // 튜토리얼이 연쇄를 미루게 할 수 있다.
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

        // ── 아침 흐름: 아침 소식 한 장 → 선물 만기 알림 → 선택 대기 계약 ─────────────

        void StartMorningChain(GameSession session, ItemTable items)
        {
            var morning = session != null ? session.Morning : null;
            if (morning != null && morning.Day != session.Day) morning = null;

            // 게임 오버: 아침 소식 없이 습격 팝업(있었을 때만) 뒤에 끝 화면으로 간다.
            if (morning != null && morning.Defeat != DefeatReason.None)
            {
                morningChain = true;
                ShowDefeatRaid(session, items, morning);
                return;
            }

            var news = MorningNewsPopup.Instance;
            if (session != null && news != null)
            {
                morningChain = true;
                // 1일차(morning == null)에는 어젯밤 줄 없이 환영 소문과 시세만 보여 준다.
                news.Show(session, items, morning, () => ShowFuturesMorning(session, items, morning), OpenQuoteInfo);
                return;
            }
            ShowFuturesMorning(session, items, morning);
        }

        // [자세히]: 정보 탭의 시세 하위 탭으로.
        void OpenQuoteInfo()
        {
            SetTab(ShopTab.Info);
            var info = GetTab<InfoTab>();
            if (info != null) info.SelectSubTab(InfoSubTab.Quote);
        }

        // 게임 오버: 끝 화면(패배/멸망) 덮개를 띄운다. 저장은 App이 이미 지웠다. 소문·시세·선물은 보여 주지 않는다.
        void ShowGameOverPopup(GameSession session, MorningReport morning)
        {
            var screen = GameOverScreen.Instance;
            morningChain = true; // 이후 선택 창이 뜨지 않게 한다.
            if (screen == null) { SceneManager.LoadScene(SceneNames.Title); return; }
            screen.Show(session, morning.Defeat);
        }

        // 게임이 끝난 아침: 습격이 있었으면 결과만 보여 주고(수리 선택 없음) 끝 화면으로 넘어간다.
        void ShowDefeatRaid(GameSession session, ItemTable items, MorningReport morning)
        {
            var popup = ConfirmPopup.Instance;
            bool occurred = morning.Raid != null && morning.Raid.Occurred;
            if (popup == null || !occurred) { ShowGameOverPopup(session, morning); return; }
            popup.Show(MorningNotice.RaidTitle, MorningNotice.RaidBody(morning.Raid, id => NameOfItem(items, id)),
                () => ShowGameOverPopup(session, morning), "확인", false);
        }

        // ── 선물 거래: 아침 흐름 ────────────────────────────────

        /// <summary>아침 소식 다음: 오늘 만기 알림(있으면) → 물량 부족 선택(있으면).</summary>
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
