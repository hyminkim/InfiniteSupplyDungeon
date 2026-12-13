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
    /// · <b>정보 비대칭</b>: 스냅샷에는 플레이어가 봐도 되는 것만 담는다(위험도·모험가·경쟁 상점·확률·사건 ID는 <see cref="Debug"/>에만 있다).
    ///
    /// 순수 C# — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed partial class GameSession
    {
        readonly EconomySimulation sim;

        GamePhase phase = GamePhase.ShopOps;

        // 이 판의 연출용 난수. ★ 시뮬레이션의 rng와 절대 섞지 않는다 — 연출이 경제 결과를 흔들면 같은 시드가 같은 세계를 낳지 못한다.
        readonly Random presentationRng;

        // 소문 글의 {마을 이름}/{가게 이름}에 들어갈 플레이어 이름(이름 설정 화면이 생기기 전까지는 기본값을 쓴다).
        readonly string villageName;
        readonly string shopName;
        public const string DefaultVillageName = "이름 없는 마을";
        public const string DefaultShopName = "우리 상점";

        // 오늘 확정한 재료 매입비·수량(재료별)과 그 밖의 비용(수리). 결산의 순수익 식이 쓴다(Domain은 따로 세지 않는다).
        readonly long[] purchaseCostByMaterial = new long[ItemIds.Count];
        readonly int[] purchaseQuantityByMaterial = new int[ItemIds.Count];
        long otherCostToday;

        // 결산(UX-015)이 쓰는 하루 장부. 정산일은 24시간 — 어제 결산(Settlement → Night) 직후부터 오늘 결산까지다.
        // dayStartGold는 BeginNight에서 EndDay 직전 소지금으로 갈아 끼운다(1일 차는 시작 소지금). 저장은 명령 재생이라 불러올 때 같은 값으로 다시 쌓인다.
        long dayStartGold;
        long raidRepairToday;                                  // 어젯밤 습격 자동 수리비(밤 결과의 RepairPaid)
        readonly double[] saleAverageCost = new double[ItemIds.Count]; // 영업 개시 때의 평단가(오늘 가공품이 들어오기 전 — 판매 원가 기준)
        int workshopUsedToday, workshopCapacityToday;          // 영업 개시 직전의 공방 사용량(가공 횟수)과 용량
        readonly Dictionary<int, int> reverseHeldAtExpiry = new Dictionary<int, int>(); // 오늘 만기인 리버스 계약의 보유 수량(만기 처리 직전)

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
        FuturesBoard frozenFuturesBoard;
        FuturesContractsBoard frozenFuturesContracts;
        DungeonView frozenDungeon;
        AdventurerSupplyView frozenSupply;

        // 지금 도전 중인 던전의 원정 기록. 오늘 밤 줄은 밤이 끝날 때(EndNight) 붙고, 공략한 밤이면 대신 비운다.
        readonly List<ExpeditionLogRow> expeditionLog = new List<ExpeditionLogRow>();
        ExpeditionLogRow? pendingLogRow;
        bool pendingLogCleared;

        // 끝 화면 통계. 명령 재생으로 다시 쌓이므로 저장하지 않는다.
        long maxGold;
        int endedOnDay; // 게임이 끝난 밤의 날. 0이면 아직 안 끝남.

        /// <summary>성공한 명령·전이마다 정확히 한 번. 거절된 명령에서는 터지지 않는다.</summary>
        public event Action Changed;

        /// <summary>
        /// 성공한 "확정" 명령마다 한 번, <see cref="Changed"/>보다 먼저 터진다(플레이 기록용). 초안(SetBuy 등)과 거절된 명령에서는 터지지 않는다.
        /// <see cref="PlayAction.Day"/>·<see cref="PlayAction.Phase"/>는 명령을 받기 전 값이다.
        /// </summary>
        public event Action<PlayAction> ActionApplied;

        /// <summary>
        /// 새 시뮬레이션을 받아 1일차 <see cref="GamePhase.ShopOps"/>에서 시작한다. 아직 <c>Initialize</c>하지 않았으면 여기서 한다.
        /// <paramref name="presentationSeed"/>는 연출용 난수(손님 수)의 시드다 — 시뮬레이션 난수와는 별개다.
        /// <paramref name="villageName"/>·<paramref name="shopName"/>은 소문 글의 자리표시자를 채울 이름이다(비면 기본값).
        /// </summary>
        public GameSession(EconomySimulation sim, int presentationSeed = 0, string villageName = null, string shopName = null)
        {
            this.sim = sim ?? throw new ArgumentNullException(nameof(sim));
            if (!sim.IsInitialized) sim.Initialize();
            if (sim.Stage != DayStage.Trading)
                throw new ArgumentException("세션은 거래 단계의 시뮬레이션에서만 시작할 수 있다.", nameof(sim));
            presentationRng = new Random(presentationSeed);
            maxGold = sim.Shop.Gold;
            dayStartGold = sim.Shop.Gold;
            this.villageName = string.IsNullOrEmpty(villageName) ? DefaultVillageName : villageName;
            this.shopName = string.IsNullOrEmpty(shopName) ? DefaultShopName : shopName;

            // 1일차 아침에는 환영 소문(RUM-000)이 이미 게시판에 올라 있다(§2.3). 사건 레이어가 없으면 소문 없는 하루치다.
            rumourDays.Add(new RumourDay(sim.Day, BuildTodayRumours(), false));
            quoteHistory.Add(BuildQuote());
            ResetDrafts();
        }

        /// <summary>
        /// 시드 하나로 시뮬레이션까지 만들어 세션을 시작한다. <paramref name="events"/>를 주면 사건·소문 레이어가 붙는다
        /// (효과 배율도 겸하므로 <paramref name="effects"/>와 함께 줄 수 없다). 세션은 사건 ID를 절대 노출하지 않는다.
        /// </summary>
        public static GameSession Create(SimulationParameters parameters, int seed, RecipeBook recipes = null, IEffectModifiers effects = null,
            EventDirector events = null, string villageName = null, string shopName = null)
        {
            var simulation = new EconomySimulation(parameters, new Random(seed), recipes, effects, events);
            return new GameSession(simulation, seed, villageName, shopName);
        }

        public GamePhase Phase => phase;

        // 밤에 만들어 둔 아침 보고(플레이 기록용). 밤 동안에만 있다 — 화면에는 밤이 끝난 뒤 <see cref="Morning"/>으로만 공개한다.
        internal MorningReport PendingMorningForLog => pendingMorning;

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

            int dayBefore = Day;
            var phaseBefore = phase;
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
            Emit(PlayActionKind.Continue, day: dayBefore, from: phaseBefore);
            return Succeed();
        }

        public CommandResult CanOpenBusiness()
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            return FromError(sim.CanOpenBusiness()); // 창고 과적이 남았으면 OverflowNotCleared.
        }

        /// <summary>
        /// 영업 개시(ShopOps → Business). 확정하지 않은 매입·제작·진열 초안은 그냥 버려진다.
        /// <c>OpenBusiness</c>를 부르는 유일한 곳이다.
        /// </summary>
        public CommandResult OpenBusiness()
        {
            var check = CanOpenBusiness();
            if (!check.Ok) return check;

            int dayBefore = Day;

            // ★ 연출용 손님 수. 시뮬레이션 rng가 아니라 presentationRng로 뽑는다.
            // 사용자 승인 하에 일부러 거칠게 노출한다: N = uniform[pop/2, pop]이고 밖으로 나가는 것은 1 + N/100뿐이다(N도 인구도 아니다).
            int pop = sim.Adventurers.Count;
            int n = pop <= 0 ? 0 : presentationRng.Next((pop + 1) / 2, pop + 1);
            int customers = 1 + n / 100;

            var quoteToday = sim.CurrentQuote; // 밤이 지나면 바뀌므로 오늘 것을 잡아 둔다(판매 대금 계산용).

            // 결산용 스냅샷: 오늘 가공품이 창고에 들어와 평단가를 바꾸기 전 값(판매 원가), 공방 사용량, 오늘 만기 리버스 계약의 보유 수량.
            Array.Copy(averageCost, saleAverageCost, averageCost.Length);
            workshopUsedToday = sim.Shop.WorkshopUsed;
            workshopCapacityToday = sim.Shop.CraftCapacity;
            reverseHeldAtExpiry.Clear();
            foreach (var contract in sim.Futures.Contracts)
                if (contract.Type == FuturesType.Reverse && contract.Status == FuturesStatus.Open && contract.MaturityDay == sim.Day)
                    reverseHeldAtExpiry[contract.Id] = sim.Shop.WarehouseOf(contract.ItemId) + sim.Shop.CounterOf(contract.ItemId);

            var result = sim.OpenBusiness();
            UpdateAverageCostAfterCraft(result);
            business = BuildBusinessReport(result, quoteToday, customers);
            ResetDrafts(); // 제작이 끝난 뒤라야 진열 초안이 정산 시작 시점의 매대를 본다.
            phase = GamePhase.Business;
            Emit(PlayActionKind.OpenBusiness, day: dayBefore, from: GamePhase.ShopOps);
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

        // 제작 직후 완제품의 평균 단가를 갱신한다: 단가 = 재료 평균 × 투입 수량 ÷ 산출 수량(1회 가공 = 투입 N개 → 산출 M개). 제작된 만큼을 기존 보유분에 가중 평균한다.
        void UpdateAverageCostAfterCraft(BusinessResult result)
        {
            foreach (var material in ItemIds.Materials)
            {
                if (!sim.Recipes.HasRecipeFor(material)) continue;
                var recipe = sim.Recipes.OfMaterial(material);
                int crafted = result.PlayerCrafted.Crafted[recipe.Product];
                if (crafted <= 0) continue;

                var product = recipe.Product;
                double unitCost = averageCost[(int)material] * recipe.InputCount / recipe.OutputCount;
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
            frozenFuturesBoard = BuildFuturesBoard();
            frozenFuturesContracts = BuildFuturesContractsBoard();
            frozenDungeon = BuildDungeon();
            frozenSupply = BuildAdventurerSupply();

            // 어제 결산이 여기서 끝난다 — 오늘(다음 날)의 정산 24시간은 이 소지금에서 시작한다. 밤의 습격 수리비도 그 안에 든다.
            dayStartGold = sim.Shop.Gold;

            var result = sim.EndDay();
            raidRepairToday = result.RepairPaid;
            night = BuildNightReport(result, frozenSupply);
            float hpDamageRatio = result.MaxHp > 0 ? (float)(result.HpDamage / result.MaxHp) : 0f;
            pendingLogRow = new ExpeditionLogRow(result.Day, result.Grade, frozenSupply, hpDamageRatio);
            pendingLogCleared = result.Cleared;
            if (result.Defeat != DefeatReason.None) endedOnDay = result.Day;
            pendingMorning = BuildMorningReport(result);

            pendingRumourDay = new RumourDay(sim.Day, BuildTodayRumours(), result.Raided);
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
            frozenFuturesBoard = null;
            frozenFuturesContracts = null;
            frozenDungeon = null;
            frozenSupply = null;

            if (pendingLogCleared) expeditionLog.Clear();
            else if (pendingLogRow.HasValue) expeditionLog.Add(pendingLogRow.Value);
            pendingLogRow = null;
            pendingLogCleared = false;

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
            Emit(PlayActionKind.Discard, Lines(new ItemAmount(item, quantity)));
            return Succeed();
        }

        /// <summary>
        /// 창고 수리(ShopOps, Settlement). v1.1은 즉시 반영이다 — 수리비를 내는 순간 손상이 풀린다(§5.9-2).
        /// 손상이 없으면 NothingToRepair, 골드가 모자라면 NotEnoughGold. 수리비는 결산의 OtherCost에 잡힌다.
        /// </summary>
        public CommandResult RepairWarehouse()
        {
            if (phase != GamePhase.ShopOps && phase != GamePhase.Settlement) return CommandResult.Fail(DomainError.WrongStage);

            var error = sim.CanRepair();
            if (error != DomainError.None) return CommandResult.Fail(error);

            long repairCost = sim.Repair();
            otherCostToday += repairCost;
            ClampDrafts();
            Emit(PlayActionKind.Repair, cost: repairCost);
            return Succeed();
        }

#if UNITY_EDITOR
        /// <summary>에디터 전용: 창고 손상 강제. 기록(ActionApplied)에 남지 않는다.</summary>
        public void DevSetWarehouseDamaged(bool damaged) { sim.Shop.DevSetWarehouseDamaged(damaged); ClampDrafts(); Changed?.Invoke(); }
        /// <summary>에디터 전용: 선물 거래 해금 강제. 기록에 남지 않는다.</summary>
        public void DevSetFuturesUnlocked(bool unlocked) { sim.Research.DevSetLevel(ResearchId.FuturesUnlock, unlocked ? 1 : 0); ClampDrafts(); Changed?.Invoke(); }
#endif

        /// <summary>연구 가능 여부(ShopOps 단계에서만; 그 밖에는 WrongStage). 사유는 도메인의 거절 사유 그대로다.</summary>
        public CommandResult CanResearch(ResearchId id)
        {
            if (phase != GamePhase.ShopOps) return CommandResult.Fail(DomainError.WrongStage);
            if (!IsKnownResearch(id)) return CommandResult.Fail(DomainError.InvalidQuantity);
            return FromError(sim.CanResearch(id));
        }

        /// <summary>R&amp;D 연구(ShopOps). 창고 마석을 소멸시키고 효과는 즉시 적용된다(기획서 §2). 성공하면 <see cref="Changed"/>가 한 번 터진다.</summary>
        public CommandResult Research(ResearchId id)
        {
            var check = CanResearch(id);
            if (!check.Ok) return check;

            sim.PerformResearch(id);
            ClampDrafts(); // 창고 용량이 늘었으니 초안 상한이 바뀐다.
            Emit(PlayActionKind.Research, research: id);
            return Succeed();
        }

        // ── 내부 ─────────────────────────────────────────────────

        static bool IsKnownResearch(ResearchId id) => (int)id >= 0 && (int)id < ResearchIds.Count;

        // 확정 명령을 기록용으로 알린다. day/from을 안 주면 지금 값(전이가 없는 명령은 전후가 같다).
        void Emit(PlayActionKind kind, IReadOnlyList<ItemAmount> items = null, ResearchId? research = null, long cost = 0,
            int? day = null, GamePhase? from = null, int leverage10 = 0, int term = 0, int contractId = 0, FuturesShortfallChoice? choice = null)
        {
            if (ActionApplied == null) return;
            ActionApplied(new PlayAction(kind, day ?? Day, from ?? phase, items, research, cost, leverage10, term, contractId, choice));
        }

        static IReadOnlyList<ItemAmount> Lines(params ItemAmount[] lines) => Array.AsReadOnly(lines);

        // 성공한 명령의 마무리: Changed를 정확히 한 번 알리고 성공을 돌려준다.
        CommandResult Succeed()
        {
            long gold = sim.Shop.Gold;
            if (gold > maxGold) maxGold = gold;
            Changed?.Invoke();
            return CommandResult.Success;
        }

        static CommandResult FromError(DomainError error) =>
            error == DomainError.None ? CommandResult.Success : CommandResult.Fail(error);

        // 범위를 벗어난 enum 값을 도메인 배열에 넣으면 IndexOutOfRange다. 플레이어 쪽 실수는 예외가 아니라 거절이어야 한다.
        static bool IsKnownItem(ItemId item) => (int)item >= 0 && (int)item < ItemIds.Count;
    }
}
