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
    /// · <b>단계 관리</b>: Domain은 Trading/Settlement 둘뿐이지만 화면은 여섯 단계다(<see cref="GamePhase"/>). 단계에 안 맞는 명령은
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

        GamePhase phase = GamePhase.Quote;

        // 오늘 확정한 재료 매입비 합계. 결산의 순수익 식이 쓴다(Domain은 매입비를 따로 세지 않는다).
        long purchaseCostToday;

        // 스냅샷 중 "그때 값을 붙잡아 둬야 하는" 것들.
        BusinessReport business;
        NightReport night;
        MorningReport morning;        // 지금 공개된 아침 보고(소문 게시판은 다음 아침까지 유지된다).
        MorningReport pendingMorning; // 밤에 만들어 두고 Night → Morning 전이 때 공개한다.

        // 밤 동안 보여 줄 "밤이 오기 전" 모습. EndDay가 상점·시세를 다음 날 아침 상태로 바꿔 놓으므로 그대로 읽히면 습격 손실이
        // 아침 보고보다 먼저 새어 나간다.
        ShopSnapshot frozenShop;
        QuoteBoard frozenQuote;
        UpgradeBoard frozenUpgrades;

        /// <summary>성공한 명령·전이마다 정확히 한 번. 거절된 명령에서는 터지지 않는다.</summary>
        public event Action Changed;

        /// <summary>
        /// 새 시뮬레이션을 받아 1일차 <see cref="GamePhase.Quote"/>에서 시작한다. 아직 <c>Initialize</c>하지 않았으면 여기서 한다.
        /// </summary>
        public GameSession(EconomySimulation sim)
        {
            this.sim = sim ?? throw new ArgumentNullException(nameof(sim));
            if (sim.Day == 0) sim.Initialize();
            if (sim.Stage != DayStage.Trading)
                throw new ArgumentException("세션은 거래 단계의 시뮬레이션에서만 시작할 수 있다.", nameof(sim));
            ResetDrafts();
        }

        /// <summary>시드 하나로 시뮬레이션까지 만들어 세션을 시작한다.</summary>
        public static GameSession Create(SimulationParameters parameters, int seed,
            NewsPhraseEntry[] phrases = null, EventDefinitionData[] events = null)
        {
            var simulation = new EconomySimulation(parameters, new Random(seed), null, phrases, events);
            return new GameSession(simulation);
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
                case GamePhase.Morning:
                case GamePhase.Quote:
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
        /// 다음 단계로. Morning → Quote → (ShopOps) / Business → Settlement → Night → 다음 날 Morning.
        /// Settlement → Night가 <c>EndDay</c>를 부르는 유일한 곳이다.
        /// </summary>
        public CommandResult Continue()
        {
            var check = CanContinue();
            if (!check.Ok) return check;

            switch (phase)
            {
                case GamePhase.Morning:
                    phase = GamePhase.Quote;
                    break;
                case GamePhase.Quote:
                    EnterShopOps();
                    break;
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
            return FromError(sim.CanOpenBusiness()); // 창고 과적이 남았으면 OverflowNotCleared.
        }

        /// <summary>
        /// 영업 개시(ShopOps → Business). 확정하지 않은 초안은 그냥 버려진다. <c>OpenBusiness</c>를 부르는 유일한 곳이다.
        /// </summary>
        public CommandResult OpenBusiness()
        {
            var check = CanOpenBusiness();
            if (!check.Ok) return check;

            var quoteToday = sim.CurrentQuote; // 밤이 지나면 바뀌므로 오늘 것을 잡아 둔다(판매 대금 계산용).
            var result = sim.OpenBusiness();
            business = BuildBusinessReport(result, quoteToday);
            ResetDrafts();
            phase = GamePhase.Business;
            return Succeed();
        }

        void EnterShopOps()
        {
            business = null;
            purchaseCostToday = 0;
            ResetDrafts();
            phase = GamePhase.ShopOps;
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
            ResetDrafts();
            phase = GamePhase.Morning;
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

        /// <summary>구역을 한 단계(<see cref="ZoneUpgrade.Step"/>칸) 늘린다(ShopOps, Settlement).</summary>
        public CommandResult Expand(ExpansionZone zone)
        {
            if (phase != GamePhase.ShopOps && phase != GamePhase.Settlement) return CommandResult.Fail(DomainError.WrongStage);
            if (!Enum.IsDefined(typeof(ExpansionZone), zone)) return CommandResult.Fail(DomainError.InvalidQuantity);

            int step = sim.Parameters.ExpansionCosts.StepOf(zone);
            var error = sim.CanExpand(zone, step);
            if (error != DomainError.None) return CommandResult.Fail(error);

            sim.Expand(zone, step);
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

            sim.ResearchProduct(product);
            ClampDrafts();
            return Succeed();
        }

        /// <summary>창고 수리를 예약한다(ShopOps, Settlement). 복구는 다음 날 아침.</summary>
        public CommandResult RepairWarehouse()
        {
            if (phase != GamePhase.ShopOps && phase != GamePhase.Settlement) return CommandResult.Fail(DomainError.WrongStage);

            var error = sim.CanScheduleRepair();
            if (error != DomainError.None) return CommandResult.Fail(error);

            sim.ScheduleRepair();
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
