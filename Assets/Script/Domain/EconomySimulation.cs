using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>하루의 단계. 영업 준비(매입·가공·진열)와 결산(정리·하루 종료) 두 단계만 플레이어가 만진다.</summary>
    public enum DayStage
    {
        /// <summary>영업 준비 — 순서 ⑥. 매입·가공 등록·진열.</summary>
        Trading,
        /// <summary>결산 — 영업 개시(⑦~⑨) 이후. 창고 정리 후 하루를 끝낸다.</summary>
        Settlement,
    }

    /// <summary>
    /// 일일 순환의 오케스트레이터(명세 v1.1 §2.2 순서표 ①~⑪). **하루 순서의 유일한 소유자**다 — 계산 모델(Engine/*)은 서로를 모르고,
    /// 상태 클래스(<see cref="PlayerShop"/>, <see cref="AdventurerMarket"/>, <see cref="GuildState"/>, <see cref="DungeonState"/>)는 공식을 모른다.
    /// 이 클래스가 모델을 정해진 순서로 부르고 결과를 상태에 적는다. 플레이어 명령(CanX/X)도 여기로 들어와 단계(Trading/Settlement)를 검사한다.
    ///
    /// R&amp;D(R&amp;D 기획서 v1.0): 영업 준비(Trading) 중 마석으로 연구하면 즉시 적용된다(<see cref="PerformResearch"/>). 용량은 바로 늘고,
    /// 원정의 ATK/DEF/Heal은 그날 밤 <see cref="EndDay"/>에 현재 레벨로 읽으며, 완제품 기초가(BasePrice)는 **익일 아침** 시세 고시(<see cref="StartNextMorning"/>)부터 반영된다
    /// (오늘의 시세·상한은 아침에 굳힌 <see cref="BaseValueToday"/>를 쓴다). 연구는 난수를 쓰지 않는다.
    ///
    /// 흐름: <see cref="Initialize"/>(1일 차 아침, §2.3) → [매입·가공·진열] → <see cref="OpenBusiness"/>(⑦~⑨) → [창고 정리] →
    /// <see cref="EndDay"/>(⑩~⑪, Day++, 다음 날 아침 ①~④⑤) → ...
    ///
    /// 난수 규율(결정성): 난수는 <see cref="EndDay"/>에서만 뽑는다. 순서는 (0) 전투 노이즈 ε NextDouble 1회(CombatNoise가 0이어도 항상 뽑는다),
    /// (1) 철검 EquippedWeapon개 각각 NextDouble 1회, (2) 갑옷 EquippedArmor개 각각 1회, (3) 원정이 실패이고 0 &lt; P_raid &lt; 1일 때만 습격 판정 NextDouble 1회
    /// — (1)~(3)은 <see cref="PostExpedition.Resolve"/>의 순서 그대로다. 이어서 다음 날 아침 사건 레이어가 [발생 수, 사건·소문 선택, 거짓 소문 판정]을 뽑는다
    /// (<see cref="EventDirector"/> 주석). 플레이어 명령과 <see cref="OpenBusiness"/>와 아침 처리는 난수를 쓰지 않는다. 그래서 같은 시드 + 같은 명령열이면 시세·결과가 항상 같다.
    ///
    /// 통화 원장(§1.2, §5.10): 새 통화가 생기는 곳은 길드의 마석 왕국 납품(<see cref="MagicIssuedTotal"/>) 한 곳, 사라지는 곳은 수리비·유지비뿐이다.
    /// 그 밖의 모든 이동(매입·판매·길드 매입)은 Shop.Gold / Guild.Gold / Adventurers.Cash 사이의 이동이라
    /// <see cref="TotalGold"/> == <see cref="ExpectedTotalGold"/>가 모든 명령 뒤에 성립해야 한다. 사건 즉시형(골드 증감)은 이번 빌드 범위가 아니다.
    ///
    /// 시세(경제 개편: 수요곡선): 아침 ① 채굴과 ③-1 레버리지 만기가 끝난 뒤 ④에서 원재료·완제품 시세를 한꺼번에 고시한다(<see cref="QuotePrices"/>).
    /// 가격 = 기초가 × 구매력 지수 × exp(−k × (공급/필요량 − 1))이고, 구매력 지수는 시세를 매기기 직전의 잔고(모험가 현금 / 길드·플레이어 금고)로 구한다.
    /// 지수의 기준 T0(<see cref="PurchasingPowerBase"/>)는 개시 시점의 1인당 전체 통화다. 소화율 PrevXxxCR은 길드 매입 가중치용 기록으로만 남는다.
    ///
    /// 사건·소문 선정(⑤)은 <see cref="EventDirector"/>(선택 주입)가 맡는다. <see cref="SelectEventsAndRumours"/>가 ④ 바로 뒤에서 부르고, 1일 차는 선정 대신 고정 사건 EVT-000을 공시한다(§2.3).
    /// 효과 시점(경제 개편): ⑤에서 뽑은 기간 L의 효과는 그날에는 적용되지 않고(소문만 돈다), 이튿날 아침 ①부터 L일 동안(t+1 ~ t+L) 아침·영업·야간에 적용된다.
    /// 아침 처리 맨 앞에서 <see cref="EventDirector.BeginMorning"/>이 기간을 차감하고 대기 효과를 켠다. 거짓 소문이면 효과가 등록되지 않는다.
    /// 경제 개편 요약: 길드는 선배정 없이 영업(⑦) 뒤에 플레이어가 사고 남은 원재료 중 목표 재고에 필요한 만큼(마석은 전량)만 사고(<see cref="RunGuildRawPurchase"/>),
    /// 목표 재고까지만 가공하며 남은 원재료는 길드 재고에 보관한다. 습격 뒤 수리는 밤에 자동 결제되며 돈이 모자라면 패배(<see cref="IsDefeated"/>, 기본 설정에서는 게임 오버)다.
    /// 던전 노르마: 던전은 체력과 기한(7일)이 있다. 매일 밤 원정이 간 거리만큼 체력이 줄고(<see cref="DungeonState"/>), 0이 되면 공략 — 위험도는 이때만 갱신되고 새 던전이 열린다(<see cref="DungeonModel"/>).
    /// 기한 마지막 날 밤에도 체력이 남으면 마을 멸망(<see cref="DefeatReason.TownDestroyed"/>)이며 이후 모든 명령은 <see cref="DomainError.GameOver"/>다.
    /// 판단(명세 공백): 결산 단계(Settlement)에서도 창고→매대 이동(SetCounter)을 허용한다 — §5.7-2 창고 정리의 1단계가 "매대 이동"이기 때문이다.
    /// 매입과 작업장 투입은 Trading 전용이다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class EconomySimulation
    {
        readonly Random rng;
        readonly EventDirector events;

        // 시세와 소화율 상태(§4.3.3).
        int[] currentRawPrice;          // CurrentRawPrice
        int[] currentProductPrice;      // CurrentProductPrice
        double[] prevRawCR;             // PrevRawCR
        double[] prevProductCR;         // PrevProductCR
        int[] yesterdayRawPrice;        // 시세표 Delta 계산용(어제의 원재료 시세). 1일 차는 null.
        int[] yesterdayProductPrice;    // 시세표 Delta 계산용(어제의 완제품 시세). 1일 차는 null.

        // 오늘 시세 산출에 쓰는 유효 완제품 기초가(R&D 품질 연구 반영). 아침 처리(①~⑤)에서 굳히므로 낮에 연구해도 오늘 시세는 그대로다.
        int[] baseValueToday;

        // 오늘의 채굴·매입 상태.
        MiningResult mining;
        readonly int[] boughtByPlayer = new int[ItemIds.Count];
        int[] qtyGuildToday = new int[ItemIds.Count];

        bool initialized;
        DailyQuote quote;
        bool quoteDirty = true;
        bool[] eventAffectedToday;

        public SimulationParameters Parameters { get; }
        public RecipeBook Recipes { get; }
        public IEffectModifiers Effects { get; }

        /// <summary><see cref="Initialize"/>(1일 차 아침)를 이미 불렀는가. Session이 "이미 시작한 시뮬레이션인가"를 가리는 데 쓴다.
        public bool IsInitialized => initialized;

        /// <summary>습격을 맞고도 수리비를 못 내 패배했는가(플래그). 한 번 참이 되면 되돌아가지 않는다. 게임 오버는 <see cref="Defeat"/>가 따로 가린다 —
        /// <see cref="SimulationParameters.RepairDefeatEndsGame"/>가 false면 이 플래그만 서고 게임은 계속된다.</summary>
        public bool IsDefeated { get; private set; }

        /// <summary>게임 오버 사유. None이면 진행 중이다. 한 번 정해지면 바뀌지 않는다(같은 밤에 둘 다면 마을 멸망이 우선).</summary>
        public DefeatReason Defeat { get; private set; }

        /// <summary>게임이 끝났는가. 끝나면 모든 CanXxx가 <see cref="DomainError.GameOver"/>를 돌려준다.</summary>
        public bool IsGameOver => Defeat != DefeatReason.None;

        public int Day { get; private set; } = 1;
        public DayStage Stage { get; private set; } = DayStage.Trading;

        public PlayerShop Shop { get; }
        public AdventurerMarket Adventurers { get; }
        public DungeonState Dungeon { get; }
        public GuildState Guild { get; }
        /// <summary>R&amp;D 연구 상태(연구별 완료 레벨).</summary>
        public ResearchState Research { get; }
        /// <summary>선물 거래 상태(계약·증거금·상단 적립/예치/인도품·오늘의 만기 기록). 변경은 이 클래스의 명령으로만 한다.</summary>
        public FuturesBook Futures { get; }

        /// <summary>마지막 영업의 결과. 첫 영업 전에는 null.</summary>
        public BusinessResult LastBusiness { get; private set; }

        /// <summary>마지막 밤의 결과. 첫 밤 전에는 default(Day == 0).</summary>
        public NightResult LastNight { get; private set; }

        /// <summary>사건 레이어. 주입하지 않았으면 null.</summary>
        public EventDirector Events => events;

        /// <summary>오늘 공시된 소문 정의(§5.11-5). 사건 레이어가 없으면 비어 있다. LinkedEventIds는 플레이어에게 내보내면 안 된다.</summary>
        public IReadOnlyList<RumourSpec> TodayRumourSpecs => events != null ? events.TodayRumourSpecs : (IReadOnlyList<RumourSpec>)Array.Empty<RumourSpec>();

        /// <summary>오늘 고른 사건 ID들. 디버그·테스트 전용 — Session은 사건 ID를 절대 노출하지 않는다.</summary>
        public IReadOnlyList<string> TodayEventIds => events != null ? events.TodayEventIds : (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>오늘 아침 ①의 채굴 입고 결과. 개발·테스트 전용 읽기 창구(플레이어 스냅샷으로 내보내지 않는다).</summary>
        public MiningResult TodayMining => mining;

        // ── 통화 원장 ────────────────────────────────────────────

        /// <summary>시작 시점의 전체 통화(플레이어 + 길드 + 모험가).</summary>
        public long InitialTotalGold { get; }
        /// <summary>마석 왕국 납품으로 새로 발행된 누적 통화 — 유일한 발행원(§1.2).</summary>
        public long MagicIssuedTotal { get; private set; }
        /// <summary>창고 수리비로 소멸한 누적 통화.</summary>
        public long RepairSpentTotal { get; private set; }
        /// <summary>창고 유지비로 소멸한 누적 통화.</summary>
        public long MaintPaidTotal { get; private set; }
        /// <summary>R&amp;D 연구로 영구 소멸한 누적 마석 수(통화가 아니라 물량이라 <see cref="ExpectedTotalGold"/>에는 들어가지 않는다).</summary>
        public long ManaStoneResearchTotal { get; private set; }

        // ── 디버그 조회(시뮬레이션·개발용; 플레이어 스냅샷으로는 내보내지 않는다) ──
        /// <summary>전일 원재료 소화율 PrevRawCR(ItemId 인덱스). 개발·시뮬레이션 전용 읽기 창구.</summary>
        public IReadOnlyList<double> PrevRawCR => prevRawCR;
        /// <summary>전일 완제품 소화율 PrevProductCR(ItemId 인덱스). 개발·시뮬레이션 전용 읽기 창구.</summary>
        public IReadOnlyList<double> PrevProductCR => prevProductCR;

        /// <summary>T0 — 구매력 지수의 기준. 개시 시점(시작 재고 지급 직후)의 1인당 전체 통화 = (모험가 현금 + 길드 + 플레이어) / N. 한 번 굳으면 바뀌지 않는다.</summary>
        public double PurchasingPowerBase { get; private set; }

        /// <summary>플레이어 + 길드 + 모험가 + 선물 거래 증거금 보관액(만기 전까지 어느 주머니에도 없는 돈). 예치금은 길드 금고 안에 있어 따로 더하지 않는다.</summary>
        public long TotalGold => Shop.Gold + Guild.Gold + Adventurers.Cash + Futures.MarginHeld;
        public long ExpectedTotalGold => InitialTotalGold + MagicIssuedTotal - RepairSpentTotal - MaintPaidTotal - Futures.FeeTotal;

        /// <summary>
        /// <paramref name="events"/>를 주면 그 사건 레이어가 ⑤ 사건·소문 선정을 맡고 효과 배율(<see cref="Effects"/>)도 겸한다 —
        /// 그래서 <paramref name="effects"/>와 동시에 줄 수 없다(둘 다 주면 ArgumentException).
        /// </summary>
        public EconomySimulation(SimulationParameters parameters, Random rng, RecipeBook recipes = null, IEffectModifiers effects = null,
            EventDirector events = null)
        {
            Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            this.rng = rng ?? throw new ArgumentNullException(nameof(rng));
            if (events != null && effects != null)
                throw new ArgumentException("EventDirector가 효과 배율을 겸하므로 effects와 events를 함께 줄 수 없다.", nameof(effects));
            Recipes = recipes ?? RecipeBook.Default;
            this.events = events;
            Effects = events ?? effects ?? NoEffects.Instance;

            Shop = new PlayerShop(parameters, Recipes);
            Adventurers = new AdventurerMarket(parameters);
            Dungeon = new DungeonState(parameters);
            Guild = new GuildState(parameters);
            Research = new ResearchState();
            Futures = new FuturesBook();
            baseValueToday = ResearchModel.EffectiveBaseValues(Research, parameters);

            InitialTotalGold = TotalGold;
        }

        // ── 조회 ─────────────────────────────────────────────────

        /// <summary>오늘의 공시 시세표. 원재료는 매입가, 완제품은 판매가, 등락은 어제 대비다. MarketStock은 지금 더 살 수 있는 시장 매물이다.</summary>
        public DailyQuote CurrentQuote
        {
            get
            {
                if (!initialized) throw new InvalidOperationException("Initialize를 먼저 불러야 시세표가 있다.");
                if (quoteDirty)
                {
                    quote = BuildQuote();
                    quoteDirty = false;
                }
                return quote;
            }
        }

        /// <summary>오늘 시세 산출에 쓴 완제품 유효 기초가(R&amp;D 품질 연구 반영, 아침에 굳음). 완제품이 아니면 0.</summary>
        public int BaseValueToday(ItemId product) => baseValueToday[(int)product];

        /// <summary>오늘 이 원재료를 시장에서 더 살 수 있는 수량(Qty_market − 오늘 이미 산 수량). 원재료가 아니면 0.</summary>
        public int RemainingMarketSupplyOf(ItemId raw)
        {
            if (!initialized || !ItemIds.IsMaterial(raw)) return 0;
            return Math.Max(0, mining.Market[(int)raw] - boughtByPlayer[(int)raw]);
        }

        // ── 1일 차 아침 (§2.3) ───────────────────────────────────

        /// <summary>
        /// 1일 차 아침: 원정 결과 없이 Supply_value = α × D0(이월 0, 전량 시장 물량), 원재료·완제품 시세는 다른 날과 같은 수요곡선으로 고시(T0 확정 포함),
        /// 플레이어 창고에 시작 재고(InitialPlayerStock) 지급. 길드 매입은 영업 뒤라 1일 차 아침에는 없다.
        /// 사건 선정(⑤)은 생략하고 고정 사건 EVT-000·소문 RUM-000을 공시한다. 한 번만 부를 수 있다.
        /// </summary>
        public void Initialize()
        {
            if (initialized) throw new InvalidOperationException("Initialize는 한 번만 부를 수 있다.");
            var p = Parameters;

            prevRawCR = FilledCR(p.InitialConsumptionRate);
            prevProductCR = FilledCR(p.InitialConsumptionRate);

            // 플레이어 시작 재고: 첫날부터 팔 물건이 있어야 영업이 성립한다.
            foreach (var product in ItemIds.Products)
                if (p.InitialPlayerStock[(int)product] > 0) Shop.AddToWarehouse(product, p.InitialPlayerStock[(int)product]);

            // ① 채굴 입고 — 1일 차 특례: Supply_value = α × D0 (이월 0).
            mining = MiningModel.Compute(MiningModel.Day1SupplyValue(p), p, Guild.BacklogArray, Effects);

            // ② 원재료 시세는 ③-1 뒤 ④에서 한꺼번에 고시한다(QuotePrices).

            // ③ 길드 원재료 매입은 영업(⑦) 뒤로 옮겼다(RunGuildRawPurchase). 여기서는 만기 기록만 비운다.
            Futures.ClearSettlements();

            // ③-1 레버리지 만기 처리 — 1일 차 아침엔 계약이 없어 아무 일도 없다.
            RunLeverageMaturity();

            // ④ 시세 고시 — 1일 차도 같은 수요곡선을 쓴다. T0는 시작 재고를 준 직후의 잔고로 굳힌다.
            baseValueToday = ResearchModel.EffectiveBaseValues(Research, p);
            PurchasingPowerBase = (Adventurers.Cash + Guild.Gold + Shop.Gold) / (double)EngineMath.PopulationFloor(Adventurers.Population);
            QuotePrices();

            // ⑤ 사건·소문 선정 — 1일 차는 생략하고 EVT-000/RUM-000을 고정 공시한다(§2.3).
            events?.StartDay1();

            initialized = true;
            Day = 1;
            Stage = DayStage.Trading;
            quoteDirty = true;
        }

        // ── 명령: 매입 (⑥-1) ────────────────────────────────────

        public DomainError CanBuy(ItemId raw, int quantity)
        {
            var gate = TradingGate();
            if (gate != DomainError.None) return gate;
            if (!ItemIds.IsMaterial(raw)) return DomainError.NotAMaterial;
            if (quantity <= 0) return DomainError.InvalidQuantity;
            if (quantity > RemainingMarketSupplyOf(raw)) return DomainError.MarketSupplyExceeded;
            return Shop.CanBuy(raw, quantity, currentRawPrice[(int)raw]);
        }

        /// <summary>시장에서 원재료를 산다(§5.5-1). 대금은 플레이어 골드에서 모험가 자금으로 옮겨간다. 낸 금액을 돌려준다.</summary>
        public long Buy(ItemId raw, int quantity)
        {
            DomainErrors.ThrowIfError(CanBuy(raw, quantity), nameof(Buy));

            long cost = Shop.Buy(raw, quantity, currentRawPrice[(int)raw]);
            Adventurers.Earn(cost);
            boughtByPlayer[(int)raw] += quantity;
            quoteDirty = true;
            return cost;
        }

        // ── 명령: 진열·가공 등록 (⑥-2, ⑥-3) ─────────────────────

        public DomainError CanSetCounter(ItemId product, int target)
        {
            if (IsGameOver) return DomainError.GameOver;
            if (!initialized) return DomainError.WrongStage;
            return Shop.CanSetCounter(product, target);
        }

        /// <summary>매대 진열 수량을 target으로 맞춘다. Trading은 물론 Settlement의 창고 정리(매대 이동, §5.7-2)에서도 쓴다.</summary>
        public void SetCounter(ItemId product, int target)
        {
            DomainErrors.ThrowIfError(CanSetCounter(product, target), nameof(SetCounter));
            Shop.SetCounter(product, target);
        }

        public DomainError CanLoadWorkshop(ItemId material, int batches)
        {
            var gate = TradingGate();
            if (gate != DomainError.None) return gate;
            return Shop.CanLoadWorkshop(material, batches);
        }

        /// <summary>창고의 원재료를 batches번 가공할 만큼 작업장에 올린다(§5.5-2, 취소 불가). 완제품은 영업 개시 때 입고된다.</summary>
        public void LoadWorkshop(ItemId material, int batches)
        {
            DomainErrors.ThrowIfError(CanLoadWorkshop(material, batches), nameof(LoadWorkshop));
            Shop.LoadWorkshop(material, batches);
        }

        // ── 명령: 창고 정리·수리 (모든 단계) ─────────────────────

        public DomainError CanDiscard(ItemId item, int quantity)
        {
            if (IsGameOver) return DomainError.GameOver;
            if (!initialized) return DomainError.WrongStage;
            return Shop.CanDiscard(item, quantity);
        }

        /// <summary>창고에서 0G로 폐기한다(§5.7-2). 통화는 움직이지 않는다.</summary>
        public void Discard(ItemId item, int quantity)
        {
            DomainErrors.ThrowIfError(CanDiscard(item, quantity), nameof(Discard));
            Shop.Discard(item, quantity);
        }

        public DomainError CanRepair()
        {
            if (IsGameOver) return DomainError.GameOver;
            if (!initialized) return DomainError.WrongStage;
            return Shop.CanRepair();
        }

        /// <summary>창고 수리(§5.9-2): 즉시 반영, 수리비는 시스템으로 소멸한다(<see cref="RepairSpentTotal"/>). 낸 금액을 돌려준다.</summary>
        public long Repair()
        {
            DomainErrors.ThrowIfError(CanRepair(), nameof(Repair));
            long cost = Shop.Repair();
            RepairSpentTotal += cost;
            return cost;
        }

        // ── 명령: R&D 연구 (Trading 전용) ─────────────────────────

        /// <summary>
        /// 연구 가능 여부. 검사 순서: 단계(WrongStage) → 선행 연구(ResearchLocked) → 단발 연구 완료(ResearchCompleted) →
        /// 최대 레벨(ResearchMaxLevel) → 창고 마석 부족(NotEnoughManaStone).
        /// </summary>
        public DomainError CanResearch(ResearchId id)
        {
            var gate = TradingGate();
            if (gate != DomainError.None) return gate;
            var prerequisite = ResearchModel.Prerequisite(id);
            if (prerequisite.HasValue && Research.LevelOf(prerequisite.Value) < 1) return DomainError.ResearchLocked;
            int level = Research.LevelOf(id);
            if (!ResearchModel.IsRepeatable(id) && level >= 1) return DomainError.ResearchCompleted;
            if (level >= ResearchState.MaxLevel) return DomainError.ResearchMaxLevel;
            if (Shop.WarehouseOf(ItemId.ManaStone) < ResearchModel.Cost(id, level, Parameters)) return DomainError.NotEnoughManaStone;
            return DomainError.None;
        }

        /// <summary>
        /// 연구를 실행한다(기획서 §2): 마석을 소멸시키고 레벨을 올린 뒤 용량을 즉시 다시 적용한다. 쓴 마석 수를 돌려준다.
        /// 이름이 <see cref="Research"/> 프로퍼티와 겹치지 않도록 PerformResearch다. 난수를 쓰지 않고 통화도 움직이지 않는다.
        /// </summary>
        public int PerformResearch(ResearchId id)
        {
            DomainErrors.ThrowIfError(CanResearch(id), nameof(PerformResearch));
            var p = Parameters;

            int cost = ResearchModel.Cost(id, Research.LevelOf(id), p);
            Shop.SpendManaStone(cost);
            ManaStoneResearchTotal += cost;
            Research.Advance(id);

            // 파생값(손상 중 유효 용량, 남은 작업장·매대 자리)은 Shop이 읽을 때 계산하므로 용량만 다시 적용하면 당일 바로 맞는다.
            Shop.ApplyResearchCapacities(
                ResearchModel.WarehouseCapacity(Research.LevelOf(ResearchId.Warehouse), p),
                ResearchModel.CounterCapacity(Research.LevelOf(ResearchId.Counter), p),
                ResearchModel.CraftCapacity(Research.LevelOf(ResearchId.Workshop), p),
                Research.LevelOf(ResearchId.Warehouse) + 1);
            return cost;
        }

        // ── 영업 개시 (⑦~⑨) ─────────────────────────────────────

        public DomainError CanOpenBusiness()
        {
            var gate = TradingGate();
            if (gate != DomainError.None) return gate;
            if (Shop.Overflow > 0) return DomainError.OverflowNotCleared;
            return DomainError.None;
        }

        /// <summary>
        /// 영업을 개시하고 결산(⑦~⑨)을 실행한다. Stage는 Settlement가 된다. 이 안에는 난수가 없다.
        /// </summary>
        public BusinessResult OpenBusiness()
        {
            DomainErrors.ThrowIfError(CanOpenBusiness(), nameof(OpenBusiness));
            var p = Parameters;

            // ⑦-0 리버스 만기 처리(선물 거래 §4.3): 모험가 구매 계산 전에 인도한다. 인도품은 Futures.Inbound에 따로 두어 오늘 공급에서 제외한다.
            RunReverseMaturity();

            // ⑦ 모험가 구매 — 플레이어 매대 + 길드 재고가 하나의 시장, 예산은 Adventurers.Cash.
            var playerSupply = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products) playerSupply[(int)product] = Shop.CounterOf(product);

            var market = MarketClearing.Clear(p, Adventurers.Population, Adventurers.EquippedWeapons, Adventurers.EquippedArmors,
                Adventurers.HeldPotion, Adventurers.HeldRations, Adventurers.Cash, currentProductPrice, playerSupply, Guild.ProductStockArray, prevProductCR);

            foreach (var product in ItemIds.Products)
            {
                int j = (int)product;
                if (market.SoldPlayer[j] > 0) Shop.SellFromCounter(product, market.SoldPlayer[j], currentProductPrice[j]);
                if (market.SoldGuild[j] > 0) Guild.SellProduct(product, market.SoldGuild[j]);
            }
            Guild.Earn(market.GuildRevenue);
            Adventurers.Spend(market.TotalRevenue);
            Adventurers.AddEquipment(market.Sold(ItemId.IronSword), market.Sold(ItemId.LeatherArmor));
            Adventurers.AddPotions(market.Sold(ItemId.Potion));
            Adventurers.AddRations(market.Sold(ItemId.Rations)); // 식량은 쌓아 두었다가 밤에 인구만큼 소모된다.

            // 길드 목표 재고: 오늘 수요(식량은 인구) × GuildStockRatio × E^output. 매입 필요량과 가공량이 같은 목표를 본다.
            var targetStock = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products)
            {
                int j = (int)product;
                int baseAmount = product == ItemId.Rations ? EngineMath.PopulationFloor(Adventurers.Population) : market.Demand[j];
                double eOutput = EngineMath.NonNegative(Effects.GuildOutput(Recipes.MaterialOf(product)));
                targetStock[j] = EngineMath.FloorQty(baseAmount * p.GuildStockRatio * eOutput);
            }

            // ⑦-1 길드 원재료 매입: 플레이어가 사고 남은 시장 물량 중 목표 재고에 필요한 만큼(마석은 전량)을, 오늘 판매 수입이 들어온 금고로 산다.
            RunGuildRawPurchase(targetStock);

            // ⑧ 가공품 입고(플레이어·길드) → 창고 유지비. 창고 초과 정리는 Settlement 단계에서 플레이어가 한다(CanEndDay).
            var playerCrafted = Shop.Craft(Recipes);
            var guildCrafting = GuildCrafting.Craft(Recipes, Guild.RawStockArray, Guild.ProductStockArray, targetStock, Effects);
            Guild.ApplyCrafting(guildCrafting.Products, guildCrafting.RawLeftover);
            // 리버스 인도품은 상단 가공품과 함께 ⑧에서 길드 재고로 합쳐진다 — 다음 날 결산부터 공급에 들어간다(선물 거래 §4.3).
            foreach (var product in ItemIds.Products)
            {
                int inbound = Futures.InboundArray[(int)product];
                if (inbound <= 0) continue;
                Guild.ReceiveProduct(product, inbound);
                Futures.InboundArray[(int)product] = 0;
            }
            var guildCraftedBuilder = new ItemTally.Builder();
            foreach (var product in ItemIds.Products) guildCraftedBuilder.Add(product, guildCrafting.Products[(int)product]);

            var upkeep = Shop.PayUpkeep();
            MaintPaidTotal += upkeep.paid;

            // ⑨ 소화율과 완제품 시세를 전일 값으로 저장한다(§2.2 주석, §2.4).
            foreach (var product in ItemIds.Products) prevProductCR[(int)product] = market.ProductCR[(int)product];
            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                prevRawCR[i] = RawPriceModel.RawCR(boughtByPlayer[i], qtyGuildToday[i], mining.Avail[i], prevRawCR[i]);
            }

            Stage = DayStage.Settlement;
            quoteDirty = true;

            LastBusiness = new BusinessResult(Day, market, playerCrafted, guildCraftedBuilder.Build(), upkeep.paid, upkeep.unpaid);
            return LastBusiness;
        }

        // ── 하루 종료 (⑩~⑪ → 다음 날 아침) ──────────────────────

        public DomainError CanEndDay()
        {
            if (IsGameOver) return DomainError.GameOver;
            if (!initialized || Stage != DayStage.Settlement) return DomainError.WrongStage;
            if (Shop.Overflow > 0) return DomainError.OverflowNotCleared;
            return DomainError.None;
        }

        /// <summary>
        /// 야간(⑩~⑪)을 실행하고 Day를 올려 다음 날 아침(①~④, ⑤ 훅)까지 처리한다. 난수는 여기서만 뽑는다. Stage는 Trading으로 돌아온다.
        /// </summary>
        public NightResult EndDay()
        {
            DomainErrors.ThrowIfError(CanEndDay(), nameof(EndDay));
            var p = Parameters;

            int dayDone = Day;
            double dangerBefore = Dungeon.Danger; // D_t — 이 던전의 위험도(§5.1: Supply_value 기준). 던전 안에서는 변하지 않는다.
            double hpBefore = Dungeon.Hp;
            double maxHp = Dungeon.MaxHp;
            int dungeonNumber = Dungeon.DungeonNumber;
            int dayInDungeon = Dungeon.DayInDungeon;
            double populationBefore = Adventurers.Population;

            // ⑩ 원정 진격: 장비·보유 식량·보유 포션으로 시뮬레이션한다. 이 밤의 첫 난수는 전투 노이즈 ε다(CombatNoise가 0이어도 항상 뽑는다).
            double eps = (2 * rng.NextDouble() - 1) * p.CombatNoise;
            // 마지막 턴 탈진 유예는 1일 차(기준선)만, 2일 차부터는 명세 §5.8 원문대로.
            var expedition = ExpeditionSimulator.SimulateFromEquipment(p, hpBefore, populationBefore,
                Adventurers.EquippedWeapons, Adventurers.EquippedArmors, Adventurers.HeldRations, Adventurers.HeldPotion, Effects.Fatigue(),
                ResearchModel.AtkPerSword(Research.LevelOf(ResearchId.Weapon), p),
                ResearchModel.DefPerArmor(Research.LevelOf(ResearchId.Armor), p),
                ResearchModel.PotionHeal(Research.LevelOf(ResearchId.Potion), p),
                eps, lastTurnGrace: dayDone == 1);
            Adventurers.UsePotions(expedition.PotionsUsed);
            // 식량은 인구 1명당 1개씩 소모된다(충족률은 시뮬레이터가 보유량 / N으로 1에서 자른다). 모자라면 있는 만큼만 쓴다.
            Adventurers.UseRations(Math.Min(Adventurers.HeldRations, EngineMath.PopulationFloor(populationBefore)));

            // ⑪ 원정 후처리: 철검 파손 → 갑옷 파손 → 습격 판정(난수는 이 순서로만 소비) → 인구. 실패한 밤은 파손률에 배수가 붙는다.
            var post = PostExpedition.Resolve(p, expedition.Grade, Adventurers.EquippedWeapons,
                Adventurers.EquippedArmors, populationBefore, rng, Effects);
            Adventurers.Break(post.BrokenWeapons, post.BrokenArmors);

            // 습격 직후 수리: 돈이 있으면 즉시 자동 결제(소멸), 모자라면 패배하고 창고는 손상된 채 남는다.
            RaidLoss raidLoss = default;
            long repairPaid = 0;
            bool defeatedTonight = false;
            if (post.Raid)
            {
                raidLoss = Shop.Raid();
                if (Shop.CanRepair() == DomainError.None)
                {
                    repairPaid = Shop.Repair();
                    RepairSpentTotal += repairPaid;
                }
                else
                {
                    IsDefeated = true;
                    defeatedTonight = true;
                    if (p.RepairDefeatEndsGame) Defeat = DefeatReason.RepairUnpaid;
                }
            }

            // 던전 체력: 이동한 거리만큼 줄고(실패한 밤도 포함) 남은 체력은 다음 날로 이어진다. 체력 0이면 공략 → 다음 던전 개시.
            Dungeon.ApplyNight(expedition.Grade, expedition.HpDamage);
            double hpAfter = Dungeon.Hp;
            bool cleared = Dungeon.IsCleared;
            if (cleared)
            {
                // 판단: 다음 위험도 공식의 "남은 일수"는 공략한 날 기준(7일째에 깨면 0). 새 던전은 일반 체력 계수(first: false)를 쓴다.
                double newDanger = DungeonModel.DangerOnClear(p, dangerBefore, Dungeon.FailsThisDungeon, Dungeon.DaysLeft);
                Dungeon.OpenNext(newDanger, DungeonModel.DungeonMaxHp(p, newDanger, first: false));
            }
            else if (Dungeon.DayInDungeon >= p.DungeonDeadlineDays)
            {
                // 기한 마지막 날 밤에도 체력이 남았다 → 던전 폭주, 마을 멸망(같은 밤 수리비 패배와 겹치면 멸망이 우선).
                Defeat = DefeatReason.TownDestroyed;
            }
            else
            {
                Dungeon.AdvanceDay();
            }
            Adventurers.SetPopulation(post.NextPopulation);

            Day++;
            Stage = DayStage.Trading;

            var night = new NightResult(dayDone, expedition.Grade, expedition.Depth, expedition.Progress, expedition.Turns,
                expedition.PotionsUsed, post.BrokenWeapons, post.BrokenArmors, post.Raid, raidLoss,
                post.NextPopulation - populationBefore, dangerBefore, Dungeon.Danger,
                expedition.StartStamina, expedition.MaxStamina, expedition.TargetDepth, expedition.TurnLog,
                repairPaid, defeatedTonight,
                hpBefore, hpAfter, maxHp, expedition.HpDamage, dungeonNumber, dayInDungeon, cleared, Defeat);
            LastNight = night;

            // 판단: 공략 다음 날 아침의 공급 가치도 공략한 던전의 위험도(dangerBefore)로 산출한다(새 던전 위험도가 아니다). 추가 채굴은 clearedTonight일 때만 붙는다.
            // 게임 오버여도 스냅샷이 남도록 아침 처리는 그대로 돈다.
            StartNextMorning(MiningModel.SupplyValue(dangerBefore, p), cleared);
            return night;
        }

        // ── 아침 처리 (2일 차 이후, ①~⑤) ────────────────────────

        void StartNextMorning(double supplyValue, bool clearBonus)
        {
            var p = Parameters;

            // 어제 시세 보관(시세표 Delta용).
            yesterdayRawPrice = currentRawPrice;
            yesterdayProductPrice = currentProductPrice;

            // R&D 품질 연구의 기초가 반영은 익일 아침 고시부터다(기획서 §3.3-3): 새 날의 시세 산출 전에 굳힌다.
            baseValueToday = ResearchModel.EffectiveBaseValues(Research, p);

            // 하루 단위 기록 초기화.
            Array.Clear(boughtByPlayer, 0, boughtByPlayer.Length);

            // ⑤-0 사건 기간 차감·대기 효과 개시: 어제 뽑은 효과가 오늘 ①부터 켜지도록 ①보다 먼저 부른다.
            events?.BeginMorning();

            // ① 채굴 입고: 전날 밤 결과로 산출한 Supply_value(공략한 던전의 D_t 기준; 대성공이면 추가 채굴 포함, 노르마 §4) + 길드가 어제 못 산 원재료 이월분을 전량 시장 물량으로 낸다.
            mining = MiningModel.Compute(supplyValue, p, Guild.BacklogArray, Effects, clearBonus);

            // ② 원재료 시세는 ④에서 완제품 시세와 함께 고시한다(③-1 뒤의 잔고로 지수를 구해야 하므로).

            // ③ 길드 원재료 매입은 영업(⑦) 뒤로 옮겼다. (어제 영수증이 읽은 만기 기록은 여기서 비운다.)
            Futures.ClearSettlements();

            // ③-1 레버리지 만기 처리(선물 거래 §7.1): 인도 / 취소 / 상단 물량 부족 시 선택 대기.
            RunLeverageMaturity();

            // ④ 시세 고시: 오늘 수요·공급과 ③-1 뒤의 잔고로 원재료·완제품·마석 시세를 한꺼번에 매긴다.
            QuotePrices();

            // ⑤ 사건·소문 선정.
            SelectEventsAndRumours();

            quoteDirty = true;
        }

        /// <summary>
        /// ④ 수요곡선 시세 고시. 오늘 완제품 수요(식량 비축 규칙 포함), 상인 재고(길드 + 플레이어 창고 + 매대), 시장 원재료 물량, 현재 잔고로 만든 두 지수를 읽어
        /// currentRawPrice·currentProductPrice를 정한다. 난수를 쓰지 않는다.
        /// </summary>
        void QuotePrices()
        {
            var p = Parameters;
            var need = MarketClearing.Demands(Adventurers.Population, Adventurers.EquippedWeapons, Adventurers.EquippedArmors,
                Adventurers.HeldPotion, Adventurers.HeldRations, p.RationStockDays);

            var merchantStock = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products)
                merchantStock[(int)product] = Guild.ProductStockArray[(int)product] + Shop.WarehouseOf(product) + Shop.CounterOf(product);

            double adventurerIndex = ProductPriceModel.AdventurerIndex(Adventurers.Cash, Adventurers.Population, PurchasingPowerBase, p.AdventurerMoneyShare);
            double merchantIndex = RawPriceModel.MerchantIndex(Guild.Gold + Shop.Gold, Adventurers.Population, PurchasingPowerBase, p.AdventurerMoneyShare);

            currentRawPrice = RawPriceModel.Compute(p, Recipes, mining.Market, need, merchantIndex, Adventurers.Population);
            currentProductPrice = ProductPriceModel.Compute(p, baseValueToday, need, merchantStock, adventurerIndex);

            // 오늘 시세 시점에 켜져 있던(대기 제외) 사건 효과의 대상 품목을 굳힌다. ⑤에서 새로 뽑은 사건은 대기라 들어가지 않는다.
            eventAffectedToday = events != null ? events.ActiveEffectItems() : new bool[ItemIds.Count];
        }

        /// <summary>오늘 시세 고시 시점에 적용 중이던 사건 효과가 이 품목을 대상으로 삼았는가(아침에 굳음). 사건 레이어가 없으면 항상 false.</summary>
        public bool IsEventAffectedToday(ItemId item) => eventAffectedToday != null && (int)item < eventAffectedToday.Length && eventAffectedToday[(int)item];

        /// <summary>
        /// ⑤ 사건·소문 선정 훅(명세 §5.11, §5.12): 발생 수 추첨 → 사건 선택(소문 중복 탈락) → 소문 공시 → 효과 대기 등록(거짓 소문 제외).
        /// 기간 차감은 아침 맨 앞의 <see cref="EventDirector.BeginMorning"/>이 한다.
        /// <see cref="EventDirector.Advance"/>가 맡는다(이 클래스의 EndDay 안에서 불리므로 "난수는 EndDay에서만" 규율은 유지된다).
        /// 사건 레이어가 없으면 아무 일도 하지 않는다. 2일 차 이후 아침에만 불린다(1일 차는 §2.3 특례로 생략). ④ 이후라 Day, 갱신된 D를 쓴다.
        /// </summary>
        void SelectEventsAndRumours()
        {
            events?.Advance(Day, Dungeon.Danger, rng, Parameters.RumourFalseRate);
        }

        // ── 선물 거래 (선물 거래 시스템 v1.0) ─────────────────────

        /// <summary>선택 가능한 최소 배율 × 10(기본 배율). 선물 거래가 해금되지 않았어도 파라미터 값을 돌려준다.</summary>
        public int FuturesMinLeverage10 => FuturesModel.MinLeverage10(Parameters);

        /// <summary>선택 가능한 최대 배율 × 10(현재 연구 반영). 해금 전이면 0.</summary>
        public int FuturesMaxLeverage10 => FuturesModel.MaxLeverage10(Parameters, Research);

        static bool IsFuturesItem(FuturesType type, ItemId item) =>
            type == FuturesType.Leverage ? ItemIds.IsMaterial(item) && item != ItemId.ManaStone : ItemIds.IsProduct(item);

        /// <summary>
        /// 이 품목의 계약가 F(오늘 시세: 레버리지는 원재료 시세, 리버스는 완제품 시세, 최소 1). 계약할 수 없는 품목이거나 시작 전이면 0.
        /// </summary>
        public int FuturesContractPrice(FuturesType type, ItemId item)
        {
            if (!initialized || !IsFuturesItem(type, item)) return 0;
            int price = type == FuturesType.Leverage ? currentRawPrice[(int)item] : currentProductPrice[(int)item];
            return Math.Max(1, price);
        }

        /// <summary>
        /// 지금 맺을 수 있는 최대 수량 Q_max = min(현금 한도, 상단 한도)(선물 거래 §4.4-4). 해금 전·계약할 수 없는 품목·배율이 이상하면 0.
        /// 레버리지 상단 한도는 만기 n에 비례하고 계약 시점의 위험도 D를 쓴다. 리버스는 (GuildGold − Escrow) × 비율 / F다.
        /// </summary>
        public int FuturesQMax(FuturesType type, ItemId item, int leverage10, int term)
        {
            if (!initialized || !Research.IsFuturesUnlocked || !IsFuturesItem(type, item) || leverage10 < 11) return 0;
            var p = Parameters;
            int f = FuturesContractPrice(type, item);
            int playerCap = FuturesModel.PlayerCap(Shop.Gold, f, leverage10, p.FuturesFeeRate);
            int guildCap = type == FuturesType.Leverage
                ? FuturesModel.LevCap(p, item, term, Dungeon.Danger)
                : FuturesModel.RevCap(Guild.Gold, Futures.Escrow, f, p.FuturesRevVaultRatio);
            return FuturesModel.QMax(playerCap, guildCap);
        }

        /// <summary>
        /// 새 계약 가능 여부(영업 준비 ⑥ 전용). 검사 순서: 단계/선택 대기(WrongStage, FuturesChoicePending) → 해금(FuturesLocked) → 품목(FuturesInvalidItem) →
        /// 배율(FuturesLeverageOutOfRange) → 만기(FuturesTermOutOfRange) → 수량 1 이상(InvalidQuantity) → 같은 품목 진행 중 계약(FuturesDuplicateItem) →
        /// 증거금 + 수수료 ≤ 소지금(NotEnoughGold) → 수량 ≤ Q_max(FuturesExceedsLimit).
        /// </summary>
        public DomainError CanOpenFutures(FuturesType type, ItemId item, int leverage10, int term, int quantity)
        {
            var gate = TradingGate();
            if (gate != DomainError.None) return gate;
            var p = Parameters;
            if (!Research.IsFuturesUnlocked) return DomainError.FuturesLocked;
            if (!IsFuturesItem(type, item)) return DomainError.FuturesInvalidItem;
            if (leverage10 < FuturesMinLeverage10 || leverage10 > FuturesMaxLeverage10) return DomainError.FuturesLeverageOutOfRange;
            if (term < p.FuturesMinTerm || term > p.FuturesMaxTerm) return DomainError.FuturesTermOutOfRange;
            if (quantity < 1) return DomainError.InvalidQuantity;
            if (Futures.ActiveOf(item) != null) return DomainError.FuturesDuplicateItem;

            long f = FuturesContractPrice(type, item);
            long outlay = FuturesModel.Margin(f, quantity, leverage10) + FuturesModel.Fee(f, quantity, p.FuturesFeeRate);
            if (outlay > Shop.Gold) return DomainError.NotEnoughGold;
            if (quantity > FuturesQMax(type, item, leverage10, term)) return DomainError.FuturesExceedsLimit;
            return DomainError.None;
        }

        /// <summary>
        /// 계약한다(비가역). 계약가 F는 오늘 시세다. 증거금 + 수수료를 소지금에서 내고(증거금은 <see cref="FuturesBook.MarginHeld"/>로 보관, 수수료는 소멸),
        /// 리버스는 상단 금고 안에 대금 F × Q를 예치로 묶는다(골드는 움직이지 않는다). 만기일은 오늘 + term. 난수를 쓰지 않는다.
        /// </summary>
        public FuturesContract OpenFutures(FuturesType type, ItemId item, int leverage10, int term, int quantity)
        {
            DomainErrors.ThrowIfError(CanOpenFutures(type, item, leverage10, term, quantity), nameof(OpenFutures));

            int f = FuturesContractPrice(type, item);
            long margin = FuturesModel.Margin(f, quantity, leverage10);
            long fee = FuturesModel.Fee(f, quantity, Parameters.FuturesFeeRate);

            Shop.Spend(margin + fee);
            Futures.AddMargin(margin);
            Futures.AddFee(fee);

            var contract = new FuturesContract(Futures.NextId(), type, item, quantity, f, margin, fee, leverage10, Day, Day + term);
            Futures.Add(contract);
            if (type == FuturesType.Reverse) Futures.AddEscrow(contract.Notional);
            return contract;
        }

        /// <summary>레버리지 상단 물량 부족 선택 가능 여부. 선택을 기다리는 계약(AwaitingChoice)만 대상이다.</summary>
        public DomainError CanChooseFuturesShortfall(int contractId, FuturesShortfallChoice choice)
        {
            if (IsGameOver) return DomainError.GameOver;
            if (!InTrading) return DomainError.WrongStage;
            var contract = Futures.Find(contractId);
            if (contract == null) return DomainError.FuturesNoSuchContract;
            if (contract.Status != FuturesStatus.AwaitingChoice) return DomainError.FuturesNotAwaitingChoice;
            return DomainError.None;
        }

        /// <summary>
        /// 레버리지 상단 물량 부족(선물 거래 §6-1)을 푼다. DeliverPartial: 모인 만큼(Q')만 인도하고 지불액 F × Q' − ⌊M × Q' / Q⌋를 내며(못 내면 계약 취소·증거금 몰수),
        /// 증거금 M은 전부 길드로 간다(인도분 비율만 대금에 충당, 나머지는 몰수). Q'가 0이면 증거금만 몰수된다. Extend: 계약을 Extended로 두고 매일 아침 다시 검사한다.
        /// </summary>
        public void ChooseFuturesShortfall(int contractId, FuturesShortfallChoice choice)
        {
            DomainErrors.ThrowIfError(CanChooseFuturesShortfall(contractId, choice), nameof(ChooseFuturesShortfall));
            var c = Futures.Find(contractId);

            if (choice == FuturesShortfallChoice.Extend)
            {
                c.Status = FuturesStatus.Extended;
                RecordFutures(c, FuturesOutcome.Extended, 0, 0, 0, 0, 0);
                return;
            }

            int i = (int)c.ItemId;
            int partial = Futures.ReserveArray[i];
            if (partial <= 0)
            {
                CancelLeverage(c, FuturesOutcome.CancelledShortStock);
                return;
            }

            long pay = FuturesModel.PartialPayment(c.ContractPrice, partial, c.Margin, c.Quantity);
            if (Shop.Gold < pay)
            {
                CancelLeverage(c, FuturesOutcome.CancelledNoCash);
                return;
            }

            long credited = FuturesModel.PartialMarginCredit(c.Margin, partial, c.Quantity);
            Shop.Spend(pay);
            Guild.Earn(pay);
            Futures.ReleaseMargin(c.Margin);
            Guild.Earn(c.Margin);
            Futures.ReserveArray[i] -= partial;
            Shop.AddToWarehouse(c.ItemId, partial);
            c.Status = FuturesStatus.Settled;
            RecordFutures(c, FuturesOutcome.PartialDelivered, partial, pay, 0, 0, c.Margin - credited);
        }

        /// <summary>
        /// 영업 후 길드 매입 직후: 진행 중(Open/Extended)인 레버리지 품목은 오늘 길드 매입분을 가공 대상에서 빼 <see cref="FuturesBook.Reserve"/>에 적립한다.
        /// 적립량은 min(오늘 실제 매입량, Q − 적립량)이고, Q를 넘는 잔량은 길드 원재료 재고에 남아 ⑧에서 가공된다.
        /// 길드 매입이 ⑥ 이후로 옮겨져 계약을 맺은 날부터 적립이 시작된다. 선택 대기 중인 계약은 적립하지 않는다.
        /// </summary>
        void AccumulateLeverageReserve()
        {
            foreach (var c in Futures.Contracts)
            {
                if (c.Type != FuturesType.Leverage) continue;
                if (c.Status != FuturesStatus.Open && c.Status != FuturesStatus.Extended) continue;
                int i = (int)c.ItemId;
                int amount = Math.Min(Math.Min(qtyGuildToday[i], c.Quantity - Futures.ReserveArray[i]), Guild.RawStockOf(c.ItemId));
                if (amount <= 0) continue;
                Guild.TakeRaw(c.ItemId, amount);
                Futures.ReserveArray[i] += amount;
            }
        }

        /// <summary>
        /// ③-1 레버리지 만기 처리(선물 거래 §4.2, §7.1): 만기일의 Open 계약과 매일 아침 재검사하는 Extended 계약.
        /// 적립 ≥ Q이고 잔금을 낼 수 있으면 인도(Delivered), 적립 ≥ Q인데 잔금이 모자라면 취소·증거금 몰수(CancelledNoCash, 적립분은 길드 원재료 재고로 돌아가 ⑧에서 가공),
        /// 적립 &lt; Q이면 Open은 선택 대기(AwaitingChoice), Extended는 계속 연장. 난수를 쓰지 않는다.
        /// </summary>
        void RunLeverageMaturity()
        {
            foreach (var c in Futures.Contracts)
            {
                if (c.Type != FuturesType.Leverage) continue;
                bool due = (c.Status == FuturesStatus.Open && c.MaturityDay == Day) || c.Status == FuturesStatus.Extended;
                if (!due) continue;

                int i = (int)c.ItemId;
                if (Futures.ReserveArray[i] >= c.Quantity)
                {
                    long remainder = c.Remainder;
                    if (Shop.Gold >= remainder)
                    {
                        Shop.Spend(remainder);
                        Guild.Earn(remainder);
                        Futures.ReleaseMargin(c.Margin);
                        Guild.Earn(c.Margin);
                        Futures.ReserveArray[i] -= c.Quantity;
                        Shop.AddToWarehouse(c.ItemId, c.Quantity); // 창고가 넘쳐도 일단 인도한다(§4.2-1). 초과분은 결산 ⑧의 정리 규칙을 따른다.
                        c.Status = FuturesStatus.Settled;
                        RecordFutures(c, FuturesOutcome.Delivered, c.Quantity, remainder, 0, 0, 0);
                    }
                    else
                    {
                        CancelLeverage(c, FuturesOutcome.CancelledNoCash);
                    }
                }
                else if (c.Status == FuturesStatus.Extended)
                {
                    RecordFutures(c, FuturesOutcome.Extended, 0, 0, 0, 0, 0);
                }
                else
                {
                    c.Status = FuturesStatus.AwaitingChoice;
                    RecordFutures(c, FuturesOutcome.AwaitingChoice, 0, 0, 0, 0, 0);
                }
            }
        }

        // 레버리지 계약을 취소한다: 증거금 전액을 길드 금고로 몰수하고, 모아 둔 적립 원재료는 길드 원재료 재고로 돌려보낸다(⑧에서 가공).
        void CancelLeverage(FuturesContract c, FuturesOutcome outcome)
        {
            int i = (int)c.ItemId;
            int returned = Futures.ReserveArray[i];
            Futures.ReleaseMargin(c.Margin);
            Guild.Earn(c.Margin);
            if (returned > 0)
            {
                Futures.ReserveArray[i] = 0;
                Guild.ReceiveRaw(c.ItemId, returned);
            }
            c.Status = FuturesStatus.Cancelled;
            RecordFutures(c, outcome, 0, 0, 0, 0, c.Margin);
        }

        /// <summary>
        /// ⑦-0 리버스 만기 처리(선물 거래 §4.3): 만기일(Open) 계약마다 창고 + 매대의 완제품이 Q개 이상이면 창고에서 먼저, 모자라면 매대에서 빼 인도한다.
        /// 예치금을 풀어 길드가 대금 F × Q를 내고 증거금은 플레이어에게 돌아가며, 인도품은 <see cref="FuturesBook.Inbound"/>에 둔다(⑧까지 시장에 안 나옴).
        /// 1개라도 모자라면 인도 불성립: 예치금 해제, 증거금은 길드로 몰수. 난수를 쓰지 않는다.
        /// </summary>
        void RunReverseMaturity()
        {
            foreach (var c in Futures.Contracts)
            {
                if (c.Type != FuturesType.Reverse || c.Status != FuturesStatus.Open || c.MaturityDay != Day) continue;

                int j = (int)c.ItemId;
                long notional = c.Notional;
                Futures.ReleaseEscrow(notional);

                if (Shop.WarehouseOf(c.ItemId) + Shop.CounterOf(c.ItemId) >= c.Quantity)
                {
                    // 판단(6-5 보류): 상단 금고를 깎는 사건(EffectKind.GuildGold)이 아직 없고 ③ 예산이 Gold − Escrow라서 Guild.Gold ≥ Escrow가 항상 성립하므로
                    // 여기서 상단 현금이 F × Q에 모자랄 수 없다. 사건이 구현되면 §6-5의 선택(일부 인도 / 연장)을 이 자리에 넣는다. 그 전까지는 불변식 위반으로 본다.
                    if (Guild.Gold < notional)
                        throw new InvalidOperationException($"리버스 만기 시 상단 금고 {Guild.Gold}G가 대금 {notional}G보다 적다. 선물 거래 §6-5(상단 현금 부족 선택)는 사건 구현 전까지 보류 상태다.");

                    Shop.RemoveForDelivery(c.ItemId, c.Quantity);
                    Guild.Spend(notional);
                    Shop.Earn(notional);
                    Futures.ReleaseMargin(c.Margin);
                    Shop.Earn(c.Margin);
                    Futures.InboundArray[j] += c.Quantity;
                    c.Status = FuturesStatus.Settled;
                    RecordFutures(c, FuturesOutcome.Delivered, c.Quantity, 0, notional, c.Margin, 0);
                }
                else
                {
                    Futures.ReleaseMargin(c.Margin);
                    Guild.Earn(c.Margin);
                    c.Status = FuturesStatus.Cancelled;
                    RecordFutures(c, FuturesOutcome.CancelledShortStock, 0, 0, 0, 0, c.Margin);
                }
            }
        }

        void RecordFutures(FuturesContract c, FuturesOutcome outcome, int delivered, long paid, long received, long marginReturned, long marginForfeited)
            => Futures.AddSettlement(new FuturesSettlement(c.Id, c.Type, c.ItemId, outcome, delivered, paid, received, marginReturned, marginForfeited, Day));

        // ── 공통 ─────────────────────────────────────────────────

        /// <summary>
        /// ⑦-1 길드 원재료 매입을 실행해 상태에 반영한다: 플레이어가 사고 남은 시장 물량 중 목표 재고에 필요한 만큼(마석은 전량)을 길드 금고 → 모험가 자금(MarketCash)으로 대금을 옮기며 사고,
        /// 마석 납품 대금 발행(길드 금고), 마석 외 원재료는 길드 원재료 재고로 입고, 안 산 잔량은 이월(내일 시장 물량에 다시 합산).
        /// 필요량 need_i = max(0, ⌈max(0, 목표_j − 길드 완제품 재고_j) / OutputCount⌉ × InputCount − 길드 원재료 재고_i).
        /// 예산은 호출 시점의 길드 금고(오늘 완제품 판매 수입 포함)다(<see cref="GuildPurchaseModel"/> 판단). 가중치는 전일 완제품 소화율이다.
        /// </summary>
        void RunGuildRawPurchase(int[] targetStock)
        {
            var leftover = new int[ItemIds.Count];
            foreach (var raw in ItemIds.Materials)
                leftover[(int)raw] = Math.Max(0, mining.Market[(int)raw] - boughtByPlayer[(int)raw]);

            var need = new int[ItemIds.Count];
            foreach (var raw in ItemIds.Materials)
            {
                if (!Recipes.HasRecipeFor(raw)) continue;
                var r = Recipes.OfMaterial(raw);
                int lack = Math.Max(0, targetStock[(int)r.Product] - Guild.ProductStockArray[(int)r.Product]);
                long batches = (long)Math.Ceiling(lack / (double)r.OutputCount);
                need[(int)raw] = (int)Math.Max(0, batches * r.InputCount - Guild.RawStockArray[(int)raw]);
            }

            // 리버스 예치금은 금고 안의 예약액이라 매입 예산에서 뺀다(선물 거래 §6-5: max(0, GuildGold − Escrow)).
            long budget = Math.Max(0, Guild.Gold - Futures.Escrow);
            var purchase = GuildPurchaseModel.Purchase(Parameters, Recipes, leftover, currentRawPrice, budget, need, prevProductCR);

            // 마석은 사는 즉시 같은 값으로 왕국에 납품되므로 납품 수입을 먼저 넣는다(금고가 모자라도 마석 대금은 막히지 않는다).
            Guild.Earn(purchase.MagicDelivery);
            Guild.Spend(purchase.Spend);
            Adventurers.Earn(purchase.Spend);
            MagicIssuedTotal += purchase.MagicDelivery;

            foreach (var raw in ItemIds.Materials)
                if (purchase.GuildRawIntake[(int)raw] > 0) Guild.ReceiveRaw(raw, purchase.GuildRawIntake[(int)raw]);
            Guild.SetBacklog(purchase.Backlog);
            qtyGuildToday = purchase.QtyGuild;

            AccumulateLeverageReserve();
        }

        bool InTrading => initialized && Stage == DayStage.Trading;

        /// <summary>
        /// 영업 준비(⑥) 명령의 공통 관문: 단계가 Trading이 아니면 WrongStage, 레버리지 상단 물량 부족 선택이 끝나지 않았으면 FuturesChoicePending
        /// (선물 거래 §6-1: "고르기 전에는 영업 준비로 넘어가지 않습니다"). 매입·작업장·연구·영업 개시·새 계약이 이 관문을 지난다.
        /// </summary>
        DomainError TradingGate()
        {
            if (IsGameOver) return DomainError.GameOver;
            if (!InTrading) return DomainError.WrongStage;
            if (Futures.HasAwaitingChoice) return DomainError.FuturesChoicePending;
            return DomainError.None;
        }

        double[] FilledCR(double value)
        {
            var a = new double[ItemIds.Count];
            for (int i = 0; i < a.Length; i++) a[i] = value;
            return a;
        }

        DailyQuote BuildQuote()
        {
            var quotes = new ItemQuote[ItemIds.Count];
            foreach (var raw in ItemIds.Materials)
            {
                int i = (int)raw;
                quotes[i] = ItemQuote.WithPrevious(currentRawPrice[i], yesterdayRawPrice == null ? (int?)null : yesterdayRawPrice[i],
                    RemainingMarketSupplyOf(raw));
            }
            foreach (var product in ItemIds.Products)
            {
                int j = (int)product;
                quotes[j] = ItemQuote.WithPrevious(currentProductPrice[j], yesterdayProductPrice == null ? (int?)null : yesterdayProductPrice[j], 0);
            }
            return new DailyQuote(Day, quotes);
        }
    }
}
