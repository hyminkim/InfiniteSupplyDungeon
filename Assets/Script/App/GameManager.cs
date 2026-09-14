using InfiniteSupplyDungeon.App.Phases;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// 하루 사이클(①아침 → ②오전 공시 → ③영업 → ④결산 → ⑤밤)을 도는 유일한 MonoBehaviour.
    ///
    /// App 계층 — Data · Domain · Presentation을 전부 참조할 수 있는 유일한 조립 지점(composition root).
    /// `GameContext`와 5개 <see cref="IDayPhase"/>는 전부 순수 C# 클래스다 — 인스펙터 배선이
    /// 이 클래스 한 곳에 모이고, 페이즈 자체는 EditMode 테스트가 가능해진다.
    ///
    /// `TradingPhaseDriver`를 대체한다(로드맵 §3 Stage 4-2) — `MakeQuote`/`SimulateNight`는
    /// Stage 2·3에서 이미 `MarketModel`/`EconomySimulation`으로 승격됐으므로 여기서 새로 옮길
    /// 로직은 없다.
    ///
    /// 씬 배치: 빈 GameObject 하나에 붙이고 인스펙터에서 전부 연결한다.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("데이터 테이블")]
        [SerializeField] ItemTable itemTable;
        [SerializeField] RecipeTable recipeTable;
        [SerializeField] BalanceTable balanceTable;
        [SerializeField] EventTable eventTable;
        [SerializeField] CostCurve costCurve;

        [Header("패널")]
        [SerializeField] TradePanel buyPanel;
        [SerializeField] TradePanel sellPanel;
        [SerializeField] TradePanel craftPanel;
        [SerializeField] UIManager uiManager;
        [SerializeField] ExpansionPanel expansionPanel;
        [SerializeField] TradeStatusBoard statusBoard;
        [SerializeField] TradePanelSwitcher panelSwitcher;

        [Header("헤더")]
        [SerializeField] TMP_Text dayText;
        [SerializeField] Button decideButton;

        [Header("임시 초기값 — 기획서 §5.3 샘플 수치")]
        [SerializeField] int startingGold = 145200;
        [SerializeField] int storageCapacity = 100;
        [SerializeField] int stallCapacity = 20;
        [SerializeField] int workshopCapacity = 20;

        [Header("재현성")]
        [Tooltip("밸런싱 재현을 위해 난수는 반드시 시드 고정 (프로젝트_개요 §11-4). UnityEngine.Random을 쓰면 안 된다.")]
        [SerializeField] int randomSeed = 20260911;

        [Header("연출")]
        [Tooltip("연출 페이즈는 클릭해야 넘어간다. 이 값은 클릭을 받기 전 최소 노출 시간(초)이다 — 0이면 들어오자마자 클릭을 받는다.")]
        [SerializeField] float minSecondsBeforeAdvance = 0f;

        /// <summary>한 프레임 안에서 허용하는 최대 전환 횟수. 무한 루프(하루가 한 프레임에 몇 바퀴씩 도는 사고)를 막는다.</summary>
        const int MaxTransitionsPerFrame = 8;

        GameContext ctx;
        IDayPhase[] phases;
        int currentIndex;
        bool pendingAdvance;
        bool advanceInput;

        void Start()
        {
            if (!ValidateReferences()) return;

            var p = balanceTable.ToSimulationParameters();

            if (costCurve == null)
                Debug.LogWarning($"[{name}] CostCurve가 연결되지 않았다 — 확장 기능이 비활성화된다.", this);
            var expansionCosts = costCurve.ToExpansionCostTable();

            var shop = new ShopState(startingGold, storageCapacity, stallCapacity, workshopCapacity,
                                     recipeTable.ToCraftingRecipes());

            // TODO(기획) 임시 초기 재고 — 첫날부터 팔 물건이 있어야 판매 패널을 만져볼 수 있다.
            shop.Buy(ItemId.IronSword, 5, 0);
            shop.Buy(ItemId.Potion, 10, 0);

            var sim = new EconomySimulation(p, shop, new System.Random(randomSeed),
                eventTable != null ? eventTable.ToNewsPhrases() : null,
                eventTable != null ? eventTable.ToEventDefinitions() : null);

            // ★ 패널을 만들기 전에 주문이 매대와 동기화돼 있어야 한다 — 아니면 "모든 완제품
            // 목표 0"이 매대를 비우라는 주문으로 읽힌다(목표 수량 계약).
            var order = new PlayerOrder();
            shop.ResetOrder(order);

            ctx = new GameContext(sim, shop, order);
            ctx.Initialize();

            phases = new IDayPhase[]
            {
                new MorningPhase(() => minSecondsBeforeAdvance, uiManager, AdvanceRequested),      // ①아침
                new PriceFixingPhase(() => minSecondsBeforeAdvance, uiManager, AdvanceRequested),  // ②오전 공시
                new TradingPhase(buyPanel, sellPanel, craftPanel, decideButton, uiManager, expansionPanel, expansionCosts, statusBoard, panelSwitcher), // ③영업
                new SettlementPhase(() => minSecondsBeforeAdvance, uiManager, AdvanceRequested),   // ④결산
                new NightPhase(() => minSecondsBeforeAdvance, uiManager, AdvanceRequested),        // ⑤밤
            };

            ctx.QuoteChanged += RefreshHeader;

            currentIndex = 0;
            EnterCurrentPhase();
        }

        bool ValidateReferences()
        {
            if (recipeTable == null)
            {
                Debug.LogError($"[{name}] RecipeTable이 연결되지 않았다. ShopState를 만들 수 없다.", this);
                enabled = false;
                return false;
            }

            if (balanceTable == null)
            {
                Debug.LogError($"[{name}] BalanceTable이 연결되지 않았다. SimulationParameters를 만들 수 없다.", this);
                enabled = false;
                return false;
            }

            if (itemTable == null)
                Debug.LogWarning($"[{name}] ItemTable이 없다. 품목 이름이 enum 이름으로 표시된다.", this);

            if (eventTable == null)
                Debug.LogWarning($"[{name}] EventTable이 없다. 문구 풀이 빈 배열이 된다.", this);

            return true;
        }

        void Update()
        {
            // 입력은 프레임 맨 앞에서 한 번만 읽는다. 전환 루프 안에서 새로 들어온 페이즈가 같은
            // 프레임의 클릭을 또 집어 연달아 넘어가지 않도록, 루프가 끝나면 반드시 지운다.
            advanceInput = ReadAdvanceInput();

            phases[currentIndex].Tick(Time.deltaTime);

            // ⚠️ Completed는 Enter/Tick 호출 스택 안에서 즉시 올라올 수 있다(minSecondsBeforeAdvance = 0).
            // 전환을 그 호출 스택 안에서 재귀로 처리하면 스택이 깊어지므로, 대신 플래그를 세워
            // 두고 여기 while 루프에서 한꺼번에 푼다. 한 프레임에 5개를 전부 도는 무한 루프가
            // 되지 않도록 전환 횟수에 상한을 둔다.
            int transitions = 0;
            while (pendingAdvance)
            {
                pendingAdvance = false;

                ExitCurrentPhase();
                currentIndex = (currentIndex + 1) % phases.Length;
                EnterCurrentPhase();

                transitions++;
                if (transitions >= MaxTransitionsPerFrame)
                {
                    Debug.LogWarning($"[{name}] 한 프레임에 페이즈 전환이 {MaxTransitionsPerFrame}회를 넘었다 — "
                        + "무한 루프를 의심해 중단한다.", this);
                    break;
                }
            }

            advanceInput = false;
        }

        /// <summary>
        /// 이 프레임에 "다음" 입력이 들어왔는지. 입력을 읽는 곳은 여기 한 곳뿐이고, 페이즈에는
        /// 델리게이트로만 건네준다 — 페이즈가 UnityEngine.InputSystem에 직접 의존하지 않아야
        /// EditMode 테스트에서 그대로 만들 수 있다.
        /// </summary>
        bool AdvanceRequested() => advanceInput;

        /// <summary>마우스 왼쪽 클릭 또는 아무 키. 프로젝트는 새 Input System 전용이라 UnityEngine.Input을 쓸 수 없다.</summary>
        static bool ReadAdvanceInput()
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            return false;
        }

        // ⚠️ Completed 구독은 Enter 직전에 걸고 Exit 직후에 뗀다. 5개를 한꺼번에 구독해 두면
        // 하루가 한 바퀴 돌 때마다(페이즈 인스턴스가 재사용되므로) 구독이 쌓여 Completed 한 번에
        // 여러 핸들러가 겹쳐 불린다.
        void EnterCurrentPhase()
        {
            var phase = phases[currentIndex];
            phase.Completed += OnPhaseCompleted;
            phase.Enter(ctx);
            RefreshHeader();
        }

        void ExitCurrentPhase()
        {
            var phase = phases[currentIndex];
            phase.Exit();
            phase.Completed -= OnPhaseCompleted;
        }

        void OnPhaseCompleted()
        {
            pendingAdvance = true;
        }

        void RefreshHeader()
        {
            if (dayText == null) return;
            dayText.text = $"Day {ctx.Day} · {phases[currentIndex].DisplayName}";
        }

        void OnDestroy()
        {
            if (ctx != null) ctx.QuoteChanged -= RefreshHeader;

            if (phases != null && currentIndex < phases.Length)
                phases[currentIndex].Completed -= OnPhaseCompleted;
        }
    }
}
