using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// UI가 게임과 대화하는 유일한 창구. 세 가지만 한다:
    /// ① 불변 스냅샷을 읽는다(<see cref="Quote"/>, <see cref="Shop"/>, …) ② 명령을 부르고 <see cref="CommandResult"/>를 받는다
    /// ③ 성공한 명령·전이마다 한 번 터지는 <see cref="Changed"/>를 듣고 다시 그린다.
    /// UI가 무엇으로 만들어지든(레이아웃이 아직 미정이다) 이 계약만 지키면 갈아 끼울 수 있다 — Session은 Presentation도 UnityEngine도 모른다.
    ///
    /// 세 역할을 더 맡는다:
    /// · <b>단계 관리</b>: Domain은 Trading/Settlement 둘뿐이지만 화면은 네 단계다(<see cref="GamePhase"/>). 단계에 안 맞는 명령은
    ///   <see cref="DomainError.WrongStage"/>로 거절하고 아무것도 바꾸지 않는다. 하루를 넘기는 <c>OpenBusiness</c>/<c>EndDay</c>는
    ///   각각 이 클래스의 한 곳에서만 부르므로 같은 날이 두 번 진행될 수 없다.
    /// · <b>초안(draft)</b>: 매입·진열 슬라이더는 확정 전까지 도메인을 건드리지 않는 초안이고, Confirm이 전부 아니면 전무로 반영한다.
    /// · <b>정보 비대칭</b>: 스냅샷에는 플레이어가 봐도 되는 것만 담는다(위험도·모험가·경쟁 상점·확률·이벤트 ID는 <see cref="Debug"/>에만 있다).
    ///
    /// 순수 C# — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed partial class GameSession
    {
        readonly EconomySimulation sim;

        GamePhase phase = GamePhase.ShopOps;

        // 이 판의 연출용 난수. ★ 시뮬레이션의 rng와 절대 섞지 않는다 — 연출이 경제 결과를 흔들면 같은 시드가 같은 세계를 낳지 못한다.
        readonly Random presentationRng;

        // 오늘 확정한 재료 매입비·수량(재료별)과 그 밖의 비용(연구·확장·수리). 결산의 순수익 식이 쓴다(Domain은 따로 세지 않는다).
        readonly long[] purchaseCostByMaterial = new long[ItemIds.Count];
        readonly int[] purchaseQuantityByMaterial = new int[ItemIds.Count];
        long otherCostToday;

        // 품목별 평균 단가(Session 쪽 장부 — 경제에는 영향 없다). ItemId가 인덱스.
        readonly double[] averageCost = new double[ItemIds.Count];

        // 소문 게시판 기록(공개된 날만, 오래된 순)과 시세표 기록(오늘이 맨 앞, 최대 3일).
        readonly List<RumourDay> rumourDays = new List<RumourDay>();
        readonly List<QuoteBoard> quoteHistory = new List<QuoteBoard>();
        const int QuoteHistoryDays = 3;

        // 스냅샷 중 "그때 값을 붙잡아 둬야 하는" 것들.
        BusinessReport business;
        NightReport night;
        MorningReport morning;        // 지금 공개된 아침 보고(소문 게시판은 다음 아침까지 유지된다).
        MorningReport pendingMorning; // 밤에 만들어 두고 밤이 끝날 때 공개한다.
        RumourDay pendingRumourDay;   // 소문 게시판에 덧붙일 새 하루치. 밤 동안은 게시판에 새어 나가지 않는다.

        // 밤 동안 보여 줄 "밤이 오기 전" 모습. EndDay가 상점·시세를 다음 날 아침 상태로 바꿔 놓으므로 그대로 읽히면 습격 손실이
        // 아침 보고보다 먼저 새어 나간다.
        ShopSnapshot frozenShop;
        QuoteBoard frozenQuote;
        UpgradeBoard frozenUpgrades;

        /// <summary>성공한 명령·전이마다 정확히 한 번. 거절된 명령에서는 터지지 않는다.</summary>
        public event Action Changed;

        /// <summary>
        /// 새 시뮬레이션을 받아 1일차 <see cref="GamePhase.ShopOps"/>에서 시작한다. 아직 <c>Initialize</c>하지 않았으면 여기서 한다.
        /// <paramref name="presentationSeed"/>는 연출용 난수(손님 수)의 시드다 — 시뮬레이션 난수와는 별개다.
        /// </summary>
        public GameSession(EconomySimulation sim, int presentationSeed = 0)
        {
            this.sim = sim ?? throw new ArgumentNullException(nameof(sim));
            if (sim.Day == 0) sim.Initialize();
            if (sim.Stage != DayStage.Trading)
                throw new ArgumentException("세션은 거래 단계의 시뮬레이션에서만 시작할 수 있다.", nameof(sim));
            presentationRng = new Random(presentationSeed);
            quoteHistory.Add(BuildQuote());
            ResetDrafts();
        }

        /// <summary>시드 하나로 시뮬레이션까지 만들어 세션을 시작한다.</summary>
        public static GameSession Create(SimulationParameters parameters, int seed,
            NewsPhraseEntry[] phrases = null, EventDefinitionData[] events = null)
        {
            var simulation = new EconomySimulation(parameters, new Random(seed), null, phrases, events);
            return new GameSession(simulation, seed);
        }

        public GamePhase Phase => phase;

        /// <summary>
        /// 지금 단계가 속한 날. 밤은 방금 끝난 날의 일부로 센다(Domain은 밤 안에서 이미 날짜를 넘겼으므로 여기서 하나 빼 준다).
        /// </summary>
        public int Day => phase == GamePhase.Night ? sim.Day - 1 : sim.Day;

        // ── 전이 ─────────────────────────────────────────────────

        /// <summary>Continue가 지금 성공하는지. ShopOps에서는 Continue가 아니라 <see cref="OpenBusiness"/>로 넘어간다.</summary>
        public CommandResult CanContinue()
        {
            switch (phase)
            {
                case GamePhase.Business:
                case GamePhase.Night:
                    return CommandResult.Success;
                case GamePhase.Settlement:
                    return FromError(sim.CanEndDay()); // 창고 과적이 남았으면 OverflowNotCleared.
                default:
                    return CommandResult.Fail(DomainError.WrongStage);
            }
        }

        /// <summary>
        /// 다음 단계로. Business → Settlement → Night → 다음 날 ShopOps. (ShopOps → Business는 <see cref="OpenBusiness"/>.)
        /// Settlement → Night가 <c>EndDay</c>를 부르는 유일한 곳이다.
        /// </summary>
        public CommandResult Continue()
        {
            var check = CanContinue();
            if (!check.Ok) return check;

            switch (phase)
            {
                case GamePhase.Business:
                    phase = GamePhase.Settlement;
                    break;
                case GamePhase.Settlement:
                    BeginNight();
                    break;
                case GamePhase.Night:
                    EndNight();
                    break;
            }
            return Succeed();
        }

        public CommandResult CanOpenBusiness()
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            // 진열 초안이 지금 매대와 다르면 영업 개시가 그대로 반영한다 — 반영할 수 없는 초안이면 영업도 열지 않는다.
            if (DisplayDraftDiffers())
            {
                var display = ValidateDisplayDraft();
                if (!display.Ok) return display;
            }
            return FromError(sim.CanOpenBusiness()); // 창고 과적이 남았으면 OverflowNotCleared.
        }

        /// <summary>
        /// 영업 개시(ShopOps → Business). 바뀐 진열 초안은 먼저 반영하고, 확정하지 않은 매입·제작 초안은 그냥 버려진다.
        /// <c>OpenBusiness</c>를 부르는 유일한 곳이다.
        /// </summary>
        public CommandResult OpenBusiness()
        {
            var check = CanOpenBusiness();
            if (!check.Ok) return check;

            if (DisplayDraftDiffers())
            {
                var applyError = ApplyDisplayDraft(); // 위에서 검증했으므로 실패하면 버그다.
                if (applyError != DomainError.None)
                    throw new InvalidOperationException($"검증된 진열 초안을 반영하지 못했다: {applyError}");
            }

            // ★ 연출용 손님 수. 시뮬레이션 rng가 아니라 presentationRng로 뽑는다.
            // 사용자 승인 하에 일부러 거칠게 노출한다: N = uniform[pop/2, pop]이고 밖으로 나가는 것은 1 + N/100뿐이다(N도 인구도 아니다).
            int pop = sim.Adventurers.Population;
            int n = pop <= 0 ? 0 : presentationRng.Next((pop + 1) / 2, pop + 1);
            int customers = 1 + n / 100;

            var quoteToday = sim.CurrentQuote; // 밤이 지나면 바뀌므로 오늘 것을 잡아 둔다(판매 대금 계산용).
            var result = sim.OpenBusiness();
            UpdateAverageCostAfterCraft(result);
            business = BuildBusinessReport(result, quoteToday, customers);
            ResetDrafts(); // 제작이 끝난 뒤라야 진열 초안이 정산 시작 시점의 매대를 본다.
            phase = GamePhase.Business;
            return Succeed();
        }

        void EnterShopOps()
        {
            business = null;
            Array.Clear(purchaseCostByMaterial, 0, purchaseCostByMaterial.Length);
            Array.Clear(purchaseQuantityByMaterial, 0, purchaseQuantityByMaterial.Length);
            otherCostToday = 0;
            ResetDrafts();
            phase = GamePhase.ShopOps;
        }

        long PurchaseCostToday
        {
            get
            {
                long total = 0;
                for (int i = 0; i < purchaseCostByMaterial.Length; i++) total += purchaseCostByMaterial[i];
                return total;
            }
        }

        // 제작 직후 완제품의 평균 단가를 갱신한다: 단가 = 재료 평균 × 투입 수량. 제작된 만큼을 기존 보유분에 가중 평균한다.
        void UpdateAverageCostAfterCraft(BusinessResult result)
        {
            foreach (var material in ItemIds.Materials)
            {
                if (!sim.Recipes.HasRecipeFor(material)) continue;
                var recipe = sim.Recipes.OfMaterial(material);
                int crafted = result.Craft.Crafted[recipe.Product];
                if (crafted <= 0) continue;

                var product = recipe.Product;
                double unitCost = averageCost[(int)material] * recipe.InputCount;
                int heldBefore = sim.Shop.WarehouseOf(product) + sim.Shop.CounterOf(product) - crafted;
                averageCost[(int)product] = (averageCost[(int)product] * heldBefore + unitCost * crafted) / (heldBefore + crafted);
            }
        }

        void BeginNight()
        {
            // EndDay 전에 "밤이 오기 전" 모습을 굳혀 둔다.
            frozenShop = BuildShop();
            frozenQuote = BuildQuote();
            frozenUpgrades = BuildUpgrades();

            var result = sim.EndDay();
            night = BuildNightReport(result);
            pendingMorning = BuildMorningReport(result);

            var revealed = new List<RumourView>();
            foreach (var rumour in result.Rumours) revealed.Add(new RumourView(rumour.Source, rumour.PhraseId, true));
            pendingRumourDay = new RumourDay(sim.Day, revealed.AsReadOnly());
            phase = GamePhase.Night;
        }

        void EndNight()
        {
            morning = pendingMorning;
            pendingMorning = null;
            night = null;
            frozenShop = null;
            frozenQuote = null;
            frozenUpgrades = null;

            // 새 아침의 기록: 소문은 하루치를 (비어 있어도) 덧붙이고, 시세표는 오늘 것을 맨 앞에 넣는다(최대 3일).
            rumourDays.Add(pendingRumourDay);
            pendingRumourDay = null;
            quoteHistory.Insert(0, BuildQuote());
            if (quoteHistory.Count > QuoteHistoryDays) quoteHistory.RemoveAt(quoteHistory.Count - 1);

            EnterShopOps();
        }

        // ── 명령: 매입·진열 밖의 것들 ─────────────────────────────

        /// <summary>창고에서 버린다(ShopOps, Settlement). 창고 정리 팝업의 [초과분 폐기].</summary>
        public CommandResult Discard(ItemId item, int quantity)
        {
            if (phase != GamePhase.ShopOps && phase != GamePhase.Settlement) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(item)) return CommandResult.Fail(DomainError.InvalidQuantity);

            var error = sim.CanDiscard(item, quantity);
            if (error != DomainError.None) return CommandResult.Fail(error);

            sim.Discard(item, quantity);
            ClampDrafts();
            return Succeed();
        }

        /// <summary>구역을 한 단계(<see cref="ZoneUpgrade.Step"/>칸) 늘린다(ShopOps 전용 — 정산 중 확장은 막는다).</summary>
        public CommandResult Expand(ExpansionZone zone)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!Enum.IsDefined(typeof(ExpansionZone), zone)) return CommandResult.Fail(DomainError.InvalidQuantity);

            int step = sim.Parameters.ExpansionCosts.StepOf(zone);
            var error = sim.CanExpand(zone, step);
            if (error != DomainError.None) return CommandResult.Fail(error);

            otherCostToday += sim.Expand(zone, step);
            ClampDrafts();
            return Succeed();
        }

        /// <summary>완제품 연구 한 레벨(ShopOps).</summary>
        public CommandResult Research(ItemId product)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownItem(product)) return CommandResult.Fail(DomainError.NotAProduct);

            var error = sim.CanResearchProduct(product);
            if (error != DomainError.None) return CommandResult.Fail(error);

            otherCostToday += sim.ResearchProduct(product);
            ClampDrafts();
            return Succeed();
        }

        /// <summary>창고 수리를 예약한다(ShopOps, Settlement). 복구는 다음 날 아침.</summary>
        public CommandResult RepairWarehouse()
        {
            if (phase != GamePhase.ShopOps && phase != GamePhase.Settlement) return CommandResult.Fail(DomainError.WrongStage);

            var error = sim.CanScheduleRepair();
            if (error != DomainError.None) return CommandResult.Fail(error);

            otherCostToday += sim.ScheduleRepair();
            ClampDrafts();
            return Succeed();
        }

        // ── 내부 ─────────────────────────────────────────────────

        // 성공한 명령의 마무리: Changed를 정확히 한 번 알리고 성공을 돌려준다.
        CommandResult Succeed()
        {
            Changed?.Invoke();
            return CommandResult.Success;
        }

        static CommandResult FromError(DomainError error) =>
            error == DomainError.None ? CommandResult.Success : CommandResult.Fail(error);

        // 범위를 벗어난 enum 값을 도메인 배열에 넣으면 IndexOutOfRange다. 플레이어 쪽 실수는 예외가 아니라 거절이어야 한다.
        static bool IsKnownItem(ItemId item) => (int)item >= 0 && (int)item < ItemIds.Count;
    }
}
