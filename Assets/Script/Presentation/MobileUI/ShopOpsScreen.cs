using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// ShopOps 화면. 상단 바·하단 내비·일러스트·탭 호스트를 이어 준다. 현재 탭은 이 컴포넌트가 가지고 있고,
    /// 활성 탭에만 <c>Refresh</c>를 부른다(상단 바는 항상). 일러스트 키는 활성 탭이 정한다(정보 탭은 하위 탭을 따라 바뀐다).
    /// 새 하루가 시작되면(<see cref="GameScreenRouter.DayStarted"/>) 정보 탭으로 돌아가고, 지난 밤 결과가 있으면 팝업으로 알린다.
    /// 탭이 다른 탭으로 보내 달라고 요청하면(<see cref="ShopTabView.TabRequested"/>) 그 탭으로 옮긴다.
    /// </summary>
    public sealed class ShopOpsScreen : MonoBehaviour
    {
        [SerializeField] TopStatusBar topBar;
        [SerializeField] BottomNav nav;
        [SerializeField] SkinImage illustration;

        [Tooltip("뒤→앞 레이어를 겹쳐 쌓는 일러스트. 레이어 스프라이트가 없으면 꺼지고 단일 illustration을 쓴다.")]
        [SerializeField] LayeredIllustration layered;

        [Tooltip("일러스트 영역을 눌렀다는 신호. 누르면 레이어 배우가 다음 포즈로 넘어간다. 없으면 layered 아래에서 찾는다.")]
        [SerializeField] IllustrationTap illustrationTap;

        [Tooltip("패널 높이 분할. 거래 탭의 현물|선물 바가 보이면 그 높이만큼 패널을 키운다.")]
        [SerializeField] ShopOpsLayout layout;

        [Tooltip("ShopTab 순서대로: InfoTab, TradeTab, WorkshopTab, CounterTab, WarehouseTab, LabTab")]
        [SerializeField] GameObject[] tabPanels;

        ShopTab current = ShopTab.Info;
        GameScreenRouter router;
        ShopTabView[] views;
        GameSession lastSession;
        ItemTable lastItems;
        bool pendingDayStart;
        bool wired;
        LayerAnimator animator;

        public ShopTab CurrentTab => current;
        public BottomNav Nav => nav;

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

            // 프레임 애니메이터는 layered와 같은 오브젝트에 있고, 탭 신호는 Illustration 오브젝트에 있다(둘 다 없어도 동작한다).
            if (layered != null) animator = layered.GetComponent<LayerAnimator>();
            if (illustrationTap == null && layered != null) illustrationTap = layered.GetComponentInParent<IllustrationTap>(true);
            if (illustrationTap != null) illustrationTap.Tapped += OnIllustrationTapped;

            SetTab(current);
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

        void OnDestroy()
        {
            Detach();
            if (illustrationTap != null) illustrationTap.Tapped -= OnIllustrationTapped;
        }

        void OnIllustrationTapped()
        {
            if (animator != null) animator.NextPose();
        }

        void OnDayStarted()
        {
            Wire();
            pendingDayStart = true;
            SetTab(ShopTab.Info);
        }

        public void Refresh(GameSession session, ItemTable items)
        {
            Wire();
            lastSession = session;
            lastItems = items;

            if (topBar != null) topBar.Refresh(session);

            // 새 하루: 시장 가격 공시를 열고, 지난 밤 결과 팝업을 띄운다.
            if (pendingDayStart)
            {
                pendingDayStart = false;
                if (views.Length > 0 && views[(int)ShopTab.Info] is InfoTab info)
                {
                    info.Refresh(session, items);
                    info.SelectSubTab(InfoSubTab.Quote);
                }

                // 오늘 아침의 지난 밤 결과는 팝업으로 알린다(1일차에는 지난 밤이 없다).
                var morning = session != null ? session.Morning : null;
                var popup = ConfirmPopup.Instance;
                if (morning != null && morning.Day == session.Day && popup != null)
                    popup.Show(MorningNotice.Title, MorningNotice.Build(morning, items), () => ShowFuturesMorning(session, items, morning), "확인", false);
                else
                    ShowFuturesMorning(session, items, morning);
            }

            // 불러오기 등으로 선택 대기 계약이 있는 채 영업 준비에 들어온 경우에도 선택 창을 띄운다(고르기 전에는 거래가 막혀 있다).
            ShowPendingChoice(session, items);

            RefreshCurrent();
        }

        // ── 선물 거래: 아침 흐름 ────────────────────────────────

        /// <summary>"지난 밤 결과" 다음: 오늘 만기 알림(있으면) → 물량 부족 선택(있으면).</summary>
        void ShowFuturesMorning(GameSession session, ItemTable items, MorningReport morning)
        {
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
