using System;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.App.Phases
{
    /// <summary>
    /// ③영업. 유일한 입력 페이즈다 — 슬라이더 조작과 확정 버튼으로만 끝난다.
    ///
    /// 연출이 없으므로 <see cref="StagingPhase"/>를 상속하지 않고 <see cref="IDayPhase"/>를
    /// 직접 구현한다. `Tick`은 하는 일이 없다 — 버튼 입력이 완료 조건이다.
    ///
    /// App 계층 — Presentation(TradePanel)과 UnityEngine.UI(Button)를 조립한다.
    /// </summary>
    public sealed class TradingPhase : IDayPhase
    {
        readonly TradePanel buyPanel;
        readonly TradePanel sellPanel;
        readonly TradePanel craftPanel;
        readonly Button decideButton;
        readonly UIManager ui;
        readonly ExpansionPanel expansionPanel;
        readonly ExpansionCostTable expansionCosts;
        readonly TradeStatusBoard statusBoard;
        readonly TradePanelSwitcher switcher;

        GameContext ctx;

        public TradingPhase(TradePanel buyPanel, TradePanel sellPanel, TradePanel craftPanel, Button decideButton,
            UIManager ui = null, ExpansionPanel expansionPanel = null, ExpansionCostTable expansionCosts = null,
            TradeStatusBoard statusBoard = null, TradePanelSwitcher switcher = null)
        {
            this.buyPanel = buyPanel;
            this.sellPanel = sellPanel;
            this.craftPanel = craftPanel;
            this.decideButton = decideButton;
            this.ui = ui;
            this.expansionPanel = expansionPanel;
            this.expansionCosts = expansionCosts;
            this.statusBoard = statusBoard;
            this.switcher = switcher;
        }

        public string DisplayName => "영업";

        public event Action Completed;

        public void Enter(GameContext context)
        {
            ctx = context;

            // 패널 Initialize 전에 루트를 켠다 — 비활성 오브젝트 상태에서 행을 만들면
            // 레이아웃 계산이 어긋날 수 있으므로 켠 다음 만든다.
            ui?.ShowTrading();

            if (buyPanel != null)
            {
                buyPanel.Initialize(ctx.Shop, ctx.Order);
                buyPanel.SetQuote(ctx.Quote);
                buyPanel.OrderChanged += OnPanelOrderChanged;
            }

            if (sellPanel != null)
            {
                sellPanel.Initialize(ctx.Shop, ctx.Order);
                sellPanel.SetQuote(ctx.Quote);
                sellPanel.OrderChanged += OnPanelOrderChanged;
            }

            if (craftPanel != null)
            {
                craftPanel.Initialize(ctx.Shop, ctx.Order);
                craftPanel.SetQuote(ctx.Quote);
                craftPanel.OrderChanged += OnPanelOrderChanged;
            }

            if (expansionPanel != null)
            {
                expansionPanel.Initialize(ctx.Shop, expansionCosts);
                expansionPanel.ExpandRequested += OnExpandRequested;
            }

            if (decideButton != null) decideButton.onClick.AddListener(OnDecide);

            if (statusBoard != null)
            {
                statusBoard.Initialize(ctx.Shop, ctx.Order);
            }
            if (switcher != null) switcher.Switched += OnPanelSwitched;

            RefreshPanels();
            RefreshDecideButton();
        }

        public void Tick(float deltaTime)
        {
            // 하는 일 없음 — 버튼 입력이 완료 조건이다.
        }

        public void Exit()
        {
            // ⚠️ 구독 해제를 빠뜨리면 씬을 다시 로드하거나 다음 날 Enter가 또 불릴 때 구독이
            // 겹쳐, 확정 버튼을 한 번 눌러도 OnDecide가 두 번 처리된다.
            if (buyPanel != null) buyPanel.OrderChanged -= OnPanelOrderChanged;
            if (sellPanel != null) sellPanel.OrderChanged -= OnPanelOrderChanged;
            if (craftPanel != null) craftPanel.OrderChanged -= OnPanelOrderChanged;
            if (expansionPanel != null) expansionPanel.ExpandRequested -= OnExpandRequested;
            if (decideButton != null) decideButton.onClick.RemoveListener(OnDecide);
            if (switcher != null) switcher.Switched -= OnPanelSwitched;
        }

        void OnPanelOrderChanged()
        {
            RefreshPanels();
            ctx.NotifyOrderChanged();
            RefreshDecideButton();
        }

        // 드롭다운 전환은 주문을 바꾸지 않으므로 OrderChanged가 안 오고, 그래서 별도 신호가 필요하다.
        void OnPanelSwitched(int index) => RefreshStatusBoard();

        void RefreshPanels()
        {
            if (buyPanel != null) buyPanel.Refresh();
            if (sellPanel != null) sellPanel.Refresh();
            if (craftPanel != null) craftPanel.Refresh();

            var preview = ctx.Shop.Preview(ctx.Order, ctx.Quote);
            expansionPanel?.Refresh(preview.GoldAfter);

            RefreshStatusBoard();
        }

        void RefreshStatusBoard()
        {
            if (statusBoard == null) return;

            TradeMode mode;
            if (buyPanel != null && buyPanel.isActiveAndEnabled) mode = buyPanel.Mode;
            else if (sellPanel != null && sellPanel.isActiveAndEnabled) mode = sellPanel.Mode;
            else if (craftPanel != null && craftPanel.isActiveAndEnabled) mode = craftPanel.Mode;
            else mode = TradeMode.Buy;

            statusBoard.SetMode(mode);
            statusBoard.Refresh();
        }

        void RefreshDecideButton()
        {
            if (decideButton == null) return;
            decideButton.interactable = ctx.Shop.Preview(ctx.Order, ctx.Quote).IsValid;
        }

        void OnExpandRequested(ExpansionZone zone)
        {
            if (expansionCosts == null) return;

            int step = expansionCosts.StepOf(zone);
            int cost = expansionCosts.NextCostOf(zone, ctx.Shop.CapacityOf(zone));

            // 확정 전 주문이 쓸 돈까지 계산에 넣어야 확장 후 주문이 막히는 막다른 상태가 안 생긴다.
            var preview = ctx.Shop.Preview(ctx.Order, ctx.Quote);
            if (preview.GoldAfter < cost)
            {
                Debug.LogWarning($"[TradingPhase] 확장 비용 부족 — {zone} {cost} G, 주문 반영 후 잔액 {preview.GoldAfter} G");
                return;
            }

            ctx.Shop.Expand(zone, step, cost);

            // 용량과 소지금이 동시에 바뀌므로 매입 패널 상한과 확정 버튼 둘 다 다시 판정해야 한다.
            RefreshPanels();
            ctx.NotifyOrderChanged();
            RefreshDecideButton();
        }

        void OnDecide()
        {
            var preview = ctx.Shop.Preview(ctx.Order, ctx.Quote);
            if (!preview.IsValid)
            {
                Debug.LogWarning($"[TradingPhase] 적용할 수 없는 주문 — {preview}");
                return; // Completed를 올리지 않는다 — 확정은 실패했다.
            }

            ctx.ResolveDay();
            Completed?.Invoke();
        }
    }
}
