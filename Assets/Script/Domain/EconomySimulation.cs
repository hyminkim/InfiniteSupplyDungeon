using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>하루의 두 단계. 밤은 <see cref="EconomySimulation.EndDay"/> 안에서 한 번에 지나가므로 단계가 아니다.</summary>
    public enum DayStage
    {
        /// <summary>①~② 아침 시세가 뜨고 플레이어가 사고 진열하는 단계.</summary>
        Trading,
        /// <summary>③ 영업이 끝나고 정산(비우기·확장·수리)하는 단계.</summary>
        Settlement,
    }

    /// <summary>영업 개시 한 번의 결과(도메인_모델.md §4).</summary>
    public sealed class BusinessResult
    {
        /// <summary>모험가 구매(판매 수량·매출).</summary>
        public PurchaseResult Purchase { get; init; }
        /// <summary>낸 유지비(싱크).</summary>
        public long UpkeepPaid { get; init; }
        /// <summary>골드가 모자라 못 낸 유지비. 아직 빚으로 쌓지 않는다.</summary>
        public long UpkeepUnpaid { get; init; }
        /// <summary>플레이어 제작 정산. <see cref="CraftResult.OverflowAfter"/>가 0이 아니면 하루 종료 전에 비워야 한다.</summary>
        public CraftResult Craft { get; init; }
        /// <summary>경쟁 상점이 만든 완제품.</summary>
        public ItemTally CompetitorCrafted { get; init; }
    }

    /// <summary>
    /// 하룻밤의 결과(도메인_모델.md §4). 아침 화면에는 등급만 보여주고(§6.1-1) 나머지는 로그·테스트·밸런싱용이다.
    /// <see cref="FiredEventId"/>도 화면에 노출하지 않는다.
    /// </summary>
    public sealed class NightResult
    {
        /// <summary>방금 끝난 날.</summary>
        public int Day { get; init; }
        public CombatOutcome Combat { get; init; }
        public int WeaponsBroken { get; init; }
        public int ArmorsBroken { get; init; }
        public long ManaGold { get; init; }
        public long LivingCost { get; init; }
        public int PopulationDelta { get; init; }
        /// <summary>습격이 없었으면 default(빈 손실, 새 손상 없음).</summary>
        public RaidLoss Raid { get; init; }
        /// <summary>밤이 시작될 때의 위험도(전투 판정에 쓰인 값, 이벤트 보정 이전).</summary>
        public long DangerBefore { get; init; }
        /// <summary>감소와 회복을 거친 다음 날 아침의 위험도.</summary>
        public long DangerAfter { get; init; }
        /// <summary>이번 밤에 발동한 이벤트. 없으면 <see cref="EventScheduler.NoEvent"/>. 로그·테스트 전용.</summary>
        public int FiredEventId { get; init; }
        /// <summary>다음 날 아침 게시판의 소문(복사본).</summary>
        public IReadOnlyList<Rumour> Rumours { get; init; }
    }

    /// <summary>
    /// 하루 파이프라인 전체(도메인_모델.md §4). 던전·모험가·플레이어 상점·경쟁 상점·연구·시세·이벤트·소문을 소유하고,
    /// 명령의 단계 검사와 밤의 순서를 한곳에서 정한다. 하위 클래스들은 자기 규칙만 지키고 단계·일일 물량 상한은 여기서 본다.
    ///
    /// ★ 골드는 세 주머니(플레이어·경쟁 상점·모험가) 사이를 **이동**만 한다 — 원천은 마석 금화 하나, 싱크는 생활비·유지비·
    /// 확장·연구·수리 다섯이다. 그래서 <see cref="TotalGold"/> == <see cref="ExpectedTotalGold"/>가 늘 성립해야 하고, 테스트가 매일 검사한다.
    ///
    /// ★ rng는 <see cref="Initialize"/>(4회)와 <see cref="EndDay"/>(전투 3 + 이벤트 0/2 + 공급 4 + 소문 0~3)에서만 뽑는다.
    /// 명령과 <see cref="OpenBusiness"/>는 절대 뽑지 않는다 — 플레이어가 무엇을 하든 같은 시드가 같은 세계를 낳는다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class EconomySimulation
    {
        readonly SimulationParameters p;
        readonly Random rng;
        readonly RecipeBook recipes;
        readonly MarketModel marketModel;
        readonly EventScheduler events;
        readonly NewsModel news;

        // 오늘 플레이어가 아직 살 수 있는 길드 할당 잔여, 그리고 오늘 실제로 산 수량(수요 집계용). ItemId가 인덱스다.
        readonly int[] playerQuotaRemaining = new int[ItemIds.Count];
        readonly int[] playerBoughtToday = new int[ItemIds.Count];

        ItemTally competitorQuotaToday;
        ItemTally playerSupplyToday;
        ItemTally competitorBoughtToday;
        long totalSupplyToday;

        DailyQuote quote;
        Rumour[] rumoursToday = Array.Empty<Rumour>();
        bool initialized;

        public EconomySimulation(SimulationParameters parameters, Random rng, RecipeBook recipes = null,
            NewsPhraseEntry[] phrases = null, EventDefinitionData[] events = null)
        {
            p = parameters ?? throw new ArgumentNullException(nameof(parameters));
            p.Validate();
            this.rng = rng ?? throw new ArgumentNullException(nameof(rng));
            this.recipes = recipes ?? RecipeBook.Default;

            Dungeon = new DungeonState(p);
            Adventurers = new AdventurerMarket(p);
            Shop = new PlayerShop(p, this.recipes);
            Competitor = new CompetitorShop(p);
            Research = new ResearchState();
            marketModel = new MarketModel(p);
            this.events = new EventScheduler(p, events);
            news = new NewsModel(phrases, p);

            InitialTotalGold = TotalGold;
        }

        // ── 읽기 전용 노출 ───────────────────────────────────────

        public int Day { get; private set; }
        public DayStage Stage { get; private set; } = DayStage.Trading;
        /// <summary>오늘 시세표. <see cref="Initialize"/> 전에는 default라 읽을 수 없다.</summary>
        public DailyQuote CurrentQuote => quote;
        public PlayerShop Shop { get; }
        public AdventurerMarket Adventurers { get; }
        public DungeonState Dungeon { get; }
        public CompetitorShop Competitor { get; }
        public ResearchState Research { get; }
        public SimulationParameters Parameters => p;
        /// <summary>제작 레시피(Session이 투입 수량·완제품을 알아야 한다).</summary>
        public RecipeBook Recipes => recipes;

        /// <summary>이번 판의 마지막 영업 개시 결과. 첫 <see cref="OpenBusiness"/> 전에는 null.</summary>
        public BusinessResult LastBusiness { get; private set; }
        /// <summary>어젯밤의 결과. 1일차에는 null.</summary>
        public NightResult LastNight { get; private set; }
        /// <summary>오늘 아침 소문의 복사본. 1일차는 비어 있다.</summary>
        public IReadOnlyList<Rumour> TodayRumours => Array.AsReadOnly((Rumour[])rumoursToday.Clone());

        /// <summary>오늘 플레이어가 길드에서 더 살 수 있는 재료 수량(그날 안 사면 밤에 소멸한다, §4.2-3.1).</summary>
        public int RemainingQuotaOf(ItemId material)
        {
            if (!ItemIds.IsMaterial(material)) throw new ArgumentException($"{material}은(는) 재료가 아니다.", nameof(material));
            return playerQuotaRemaining[(int)material];
        }

        /// <summary>
        /// ★ 장비 기준 전투력 = N · CpBasePerCapita. 오늘의 식량·포션을 아직 사기 전이라 식량 배율(굶음 페널티)이 들어가지 않는다.
        /// 영업 개시 구매의 deficit, 시세, 소문이 모두 이 값을 쓴다 — CpTotal을 쓰면 아침마다 식량이 0이라 페널티가 항상 걸린다.
        /// </summary>
        public double EquipmentBaselineCp => Adventurers.Population * Adventurers.CpBasePerCapita(Research, p);

        // ── 골드 장부 ────────────────────────────────────────────

        /// <summary>생성 시점의 세 주머니 합.</summary>
        public long InitialTotalGold { get; }
        /// <summary>지금의 세 주머니 합(플레이어 + 경쟁 상점 + 모험가).</summary>
        public long TotalGold => Shop.Gold + Competitor.Cash + Adventurers.Cash;

        /// <summary>누적 원천: 마석 금화.</summary>
        public long ManaGoldTotal { get; private set; }
        /// <summary>누적 싱크: 모험가 생활비.</summary>
        public long LivingCostTotal { get; private set; }
        public long UpkeepPaidTotal { get; private set; }
        public long ExpansionSpentTotal { get; private set; }
        public long ResearchSpentTotal { get; private set; }
        public long RepairSpentTotal { get; private set; }

        /// <summary>★ Formula: Initial + ManaGold − LivingCost − Upkeep − Expansion − Research − Repair. 항상 <see cref="TotalGold"/>와 같아야 한다.</summary>
        public long ExpectedTotalGold =>
            InitialTotalGold + ManaGoldTotal - LivingCostTotal - UpkeepPaidTotal - ExpansionSpentTotal - ResearchSpentTotal - RepairSpentTotal;

        // ── 시작 ─────────────────────────────────────────────────

        /// <summary>
        /// 1일차 아침을 차린다: 공급(배율 1.0, rng 4회) → 길드 할당 → 기준 시세 → 경쟁 상점 아침 매입. 두 번 부르면 예외.
        /// 1일차에는 어젯밤도 소문도 없다.
        /// </summary>
        public void Initialize()
        {
            if (initialized) throw new InvalidOperationException("Initialize는 한 번만 부를 수 있다.");

            Day = 1;
            var supply = Dungeon.ProduceSupply(1.0, rng, events, p);
            AssignQuota(supply);
            quote = marketModel.Initial(Day, playerSupplyToday, Research);
            CompetitorMorningBuy();

            rumoursToday = Array.Empty<Rumour>();
            Stage = DayStage.Trading;
            initialized = true;
        }

        // ── 명령: 거래 단계 ──────────────────────────────────────

        /// <summary>재료 매입 가능 여부. 단계 → 인자 → 길드 잔여량 → 골드 순으로 본다.</summary>
        public DomainError CanBuy(ItemId material, int quantity)
        {
            var error = CheckStage(allowTrading: true, allowSettlement: false);
            if (error != DomainError.None) return error;

            if (quantity <= 0) return DomainError.InvalidQuantity;
            if (!ItemIds.IsMaterial(material)) return DomainError.NotAMaterial;
            if (quantity > playerQuotaRemaining[(int)material]) return DomainError.QuotaExceeded;
            return Shop.CanBuy(material, quantity, quote[material].Price);
        }

        /// <summary>
        /// 길드에서 재료를 산다(시세표 가격). ★ 낸 돈은 모험가에게 간다 — 폐쇄계라 싱크가 아니라 이동이다
        /// (경쟁 상점의 아침 매입과 같다). 오늘 산 양은 잔여 할당에서 빠지고 재료 수요로 집계된다. 쓴 금액을 돌려준다.
        /// </summary>
        public long Buy(ItemId material, int quantity)
        {
            DomainErrors.ThrowIfError(CanBuy(material, quantity), nameof(Buy));

            long paid = Shop.Buy(material, quantity, quote[material].Price);
            Adventurers.EarnGold(paid);
            playerQuotaRemaining[(int)material] -= quantity;
            playerBoughtToday[(int)material] += quantity;
            return paid;
        }

        public DomainError CanSetCounter(ItemId product, int target)
        {
            var error = CheckStage(allowTrading: true, allowSettlement: true);
            if (error != DomainError.None) return error;
            return Shop.CanSetCounter(product, target);
        }

        public void SetCounter(ItemId product, int target)
        {
            DomainErrors.ThrowIfError(CanSetCounter(product, target), nameof(SetCounter));
            Shop.SetCounter(product, target);
        }

        /// <summary>연구 가능 여부. (프로퍼티 <see cref="Research"/>와 이름이 겹쳐 명령은 ResearchProduct다.)</summary>
        public DomainError CanResearchProduct(ItemId product)
        {
            var error = CheckStage(allowTrading: true, allowSettlement: false);
            if (error != DomainError.None) return error;
            return Research.CanResearch(product, Shop.Gold, p);
        }

        /// <summary>연구 레벨을 올린다. 연구비는 싱크다. 낸 금액을 돌려준다.</summary>
        public long ResearchProduct(ItemId product)
        {
            DomainErrors.ThrowIfError(CanResearchProduct(product), nameof(ResearchProduct));

            long cost = Research.CostOfNext(product, p);
            Shop.Spend(cost);
            Research.Advance(product);
            ResearchSpentTotal += cost;
            return cost;
        }

        /// <summary>창고의 재료를 가공 횟수(batches)만큼 작업장으로 옮길 수 있는지(거래 단계 전용).</summary>
        public DomainError CanLoadWorkshop(ItemId material, int batches)
        {
            var error = CheckStage(allowTrading: true, allowSettlement: false);
            if (error != DomainError.None) return error;
            return Shop.CanLoadWorkshop(material, batches);
        }

        /// <summary>수동 제작의 투입. 영업 개시 때 작업장의 재료가 제작된다. rng를 쓰지 않는다.</summary>
        public void LoadWorkshop(ItemId material, int batches)
        {
            DomainErrors.ThrowIfError(CanLoadWorkshop(material, batches), nameof(LoadWorkshop));
            Shop.LoadWorkshop(material, batches);
        }

        // ── 명령: 어느 단계에서든 ────────────────────────────────

        public DomainError CanDiscard(ItemId item, int quantity)
        {
            var error = CheckStage(allowTrading: true, allowSettlement: true);
            if (error != DomainError.None) return error;
            return Shop.CanDiscard(item, quantity);
        }

        public void Discard(ItemId item, int quantity)
        {
            DomainErrors.ThrowIfError(CanDiscard(item, quantity), nameof(Discard));
            Shop.Discard(item, quantity);
        }

        /// <summary>지금 이 확장에 드는 비용(창고에 과적이 있으면 긴급 배율 포함). 인자가 잘못되면 0이 아니라 예외다.</summary>
        public long QuoteExpansion(ExpansionZone zone, int amount) => Shop.QuoteExpansion(p.ExpansionCosts, zone, amount);

        public DomainError CanExpand(ExpansionZone zone, int amount)
        {
            var error = CheckStage(allowTrading: true, allowSettlement: false);
            if (error != DomainError.None) return error;
            if (amount <= 0) return DomainError.InvalidQuantity;
            return Shop.CanExpand(zone, amount, QuoteExpansion(zone, amount));
        }

        /// <summary>구역 용량을 늘린다. 비용은 싱크다. 낸 금액을 돌려준다.</summary>
        public long Expand(ExpansionZone zone, int amount)
        {
            DomainErrors.ThrowIfError(CanExpand(zone, amount), nameof(Expand));

            long cost = QuoteExpansion(zone, amount);
            Shop.Expand(zone, amount, cost);
            ExpansionSpentTotal += cost;
            return cost;
        }

        public DomainError CanScheduleRepair()
        {
            var error = CheckStage(allowTrading: true, allowSettlement: true);
            if (error != DomainError.None) return error;
            return Shop.CanScheduleRepair();
        }

        /// <summary>수리비를 내고 다음 날 아침 복구를 예약한다. 수리비는 싱크다. 낸 금액을 돌려준다.</summary>
        public long ScheduleRepair()
        {
            DomainErrors.ThrowIfError(CanScheduleRepair(), nameof(ScheduleRepair));

            long cost = Shop.ScheduleRepair();
            RepairSpentTotal += cost;
            return cost;
        }

        // ── 영업 개시 ────────────────────────────────────────────

        public DomainError CanOpenBusiness()
        {
            var error = CheckStage(allowTrading: true, allowSettlement: false);
            if (error != DomainError.None) return error;
            if (Shop.Overflow > 0) return DomainError.OverflowNotCleared;
            return DomainError.None;
        }

        /// <summary>
        /// 영업 개시. 순서: 모험가 구매 → 유지비 → 플레이어 제작 → 경쟁 상점 제작. rng를 쓰지 않는다.
        ///
        /// ★ 구매에 넘기는 cpTotal은 <see cref="EquipmentBaselineCp"/>다 — 오늘의 식량·포션을 아직 사기 전이고,
        /// CpTotal은 식량 0으로 보고 굶음 페널티를 걸어 버린다. 제작은 구매 뒤라 오늘 만든 물건은 오늘 팔리지 않는다(리드타임 1일).
        /// </summary>
        public BusinessResult OpenBusiness()
        {
            DomainErrors.ThrowIfError(CanOpenBusiness(), nameof(OpenBusiness));

            var purchase = AdventurerPurchasing.Run(Adventurers, quote, Shop, Competitor, Research,
                Dungeon.Danger, EquipmentBaselineCp, events, p);

            var (upkeepPaid, upkeepUnpaid) = Shop.PayUpkeep();
            UpkeepPaidTotal += upkeepPaid;

            var craft = Shop.Craft(recipes);
            var competitorCrafted = Competitor.CraftAll(recipes);
            // 밸런싱 손잡이(기본 0.1, 기획서 0): 제작 직후 진열대 감모. rate가 0이면 아무 일도 없다.
            Competitor.DecayShelf(p.CompetitorShelfDecayRate);

            Stage = DayStage.Settlement;
            LastBusiness = new BusinessResult
            {
                Purchase = purchase,
                UpkeepPaid = upkeepPaid,
                UpkeepUnpaid = upkeepUnpaid,
                Craft = craft,
                CompetitorCrafted = competitorCrafted,
            };
            return LastBusiness;
        }

        // ── 하루 종료(밤) ────────────────────────────────────────

        public DomainError CanEndDay()
        {
            var error = CheckStage(allowTrading: false, allowSettlement: true);
            if (error != DomainError.None) return error;
            if (Shop.Overflow > 0) return DomainError.OverflowNotCleared;
            return DomainError.None;
        }

        /// <summary>
        /// 밤을 지나 다음 날 아침을 차린다. ★ 순서(도메인_모델.md §4)를 바꾸면 결과가 달라진다:
        /// 전투 → 소진·파손 → 마석 금화·생활비·성장(감소 전 위험도) → 습격 → 위험도 감소·회복 → 이벤트 진행 →
        /// 날짜·수리·공급·할당·시세 → 경쟁 상점 아침 매입 → 소문. rng는 전투 3 + 이벤트 0/2 + 공급 4 + 소문 0~3.
        /// </summary>
        public NightResult EndDay()
        {
            DomainErrors.ThrowIfError(CanEndDay(), nameof(EndDay));

            int endedDay = Day;
            long dangerBefore = Dungeon.Danger;

            // 1. 전투 — 오늘 산 식량·포션으로.
            var combat = CombatResolver.Resolve(Adventurers, Dungeon, Research, events, rng, p);
            var grade = combat.Grade;

            // 2. 오늘 산 소모품 소진, 장비 파손.
            var (weaponsBroken, armorsBroken) = Adventurers.ConsumeAndBreak(p);

            // 3. 마석 금화(원천) → 생활비(싱크) → 성장. 셋 다 ★ 위험도 감소 이전 값을 쓴다.
            long manaGold = AdventurerMarket.ManaGold(grade, dangerBefore, p);
            Adventurers.EarnGold(manaGold);
            ManaGoldTotal += manaGold;
            long livingCost = Adventurers.PayLivingCost(p);
            LivingCostTotal += livingCost;
            int populationDelta = Adventurers.Grow(grade, dangerBefore, p);

            // 4. 습격 — 실패한 밤 중 굴림에 걸렸을 때만.
            RaidLoss raid = default;
            if (combat.RaidTriggered)
                raid = Shop.Raid();

            // 5. 위험도: 승리 감소 다음에 회복. 회복은 방금 끝난 날 기준(Regen(t)의 t).
            Dungeon.ApplyOutcome(grade, p);
            Dungeon.Regenerate(endedDay, p);

            // 6. 내일의 이벤트 충격.
            events.Advance(rng);

            // 7. 날짜 넘김: 예약 수리 반영 → 오늘 등급의 공급 → 할당 → 시세.
            Day++;
            Shop.ApplyScheduledRepair();

            long previousSupplyTotal = totalSupplyToday;
            var demandYesterday = MaterialDemandOfEndedDay();

            var supply = Dungeon.ProduceSupply(p.SupplyMultOf(grade), rng, events, p);
            AssignQuota(supply); // 플레이어가 어제 못 산 몫은 여기서 그냥 사라진다.

            double baselineCp = EquipmentBaselineCp;
            var inputs = new MarketInputs
            {
                MaterialDemandYesterday = demandYesterday,
                TotalSupplyToday = supply,
                PlayerSupplyToday = playerSupplyToday,
                ShelvedProducts = ShelvedProducts(),
                Population = Adventurers.Population,
                EquippedWeapons = Adventurers.EquippedWeapons,
                EquippedArmors = Adventurers.EquippedArmors,
                CpTotal = baselineCp,
                Danger = Dungeon.Danger,
                Research = Research,
            };
            quote = marketModel.Next(Day, quote, inputs);

            // 8. 경쟁 상점 아침 매입.
            CompetitorMorningBuy();

            // 9. 소문.
            var context = new NewsContext
            {
                TodaySupplyTotal = supply.Total,
                YesterdaySupplyTotal = previousSupplyTotal,
                Cash = Adventurers.Cash,
                Population = Adventurers.Population,
                AvgCost = p.AverageProductValue,
                Deficit = AdventurerMarket.Deficit(baselineCp, Dungeon.Danger, p),
            };
            var rumours = news.SelectRumours(context, rng, events.FiredPhraseIds, events.FiredAmbiguousPhraseIds);
            rumoursToday = new Rumour[rumours.Count];
            for (int i = 0; i < rumoursToday.Length; i++) rumoursToday[i] = rumours[i];

            Stage = DayStage.Trading;
            LastNight = new NightResult
            {
                Day = endedDay,
                Combat = combat,
                WeaponsBroken = weaponsBroken,
                ArmorsBroken = armorsBroken,
                ManaGold = manaGold,
                LivingCost = livingCost,
                PopulationDelta = populationDelta,
                Raid = raid,
                DangerBefore = dangerBefore,
                DangerAfter = Dungeon.Danger,
                FiredEventId = events.FiredEventId,
                Rumours = Array.AsReadOnly((Rumour[])rumoursToday.Clone()),
            };
            return LastNight;
        }

        // ── 내부 ─────────────────────────────────────────────────

        // 초기화 전에는 어떤 명령도 받지 않는다(Stage 기본값이 Trading이라 따로 막아야 한다).
        DomainError CheckStage(bool allowTrading, bool allowSettlement)
        {
            if (!initialized) return DomainError.WrongStage;
            bool allowed = Stage == DayStage.Trading ? allowTrading : allowSettlement;
            return allowed ? DomainError.None : DomainError.WrongStage;
        }

        // 하루 공급을 길드 할당으로 나누고 플레이어 몫과 오늘 매입 집계를 새로 시작한다.
        void AssignQuota(ItemTally supply)
        {
            GuildQuota.Split(supply, p, out competitorQuotaToday, out playerSupplyToday);
            totalSupplyToday = supply.Total;
            foreach (var material in ItemIds.Materials)
            {
                playerQuotaRemaining[(int)material] = playerSupplyToday[material];
                playerBoughtToday[(int)material] = 0;
            }
        }

        // 경쟁 상점이 오늘 아침 산 것. 낸 돈은 모험가에게 돌아간다(이동).
        void CompetitorMorningBuy()
        {
            var (bought, spent) = Competitor.MorningBuy(competitorQuotaToday, quote, p);
            Adventurers.EarnGold(spent);
            competitorBoughtToday = bought;
        }

        // 방금 끝난 날 두 상점이 산 재료 수량 — 재료 가격의 수요 쪽. AssignQuota가 집계를 지우기 전에 읽어야 한다.
        ItemTally MaterialDemandOfEndedDay()
        {
            var builder = new ItemTally.Builder();
            foreach (var material in ItemIds.Materials)
                builder.Add(material, playerBoughtToday[(int)material] + competitorBoughtToday[material]);
            return builder.Build();
        }

        // 시세 시점의 진열 재고: 플레이어 매대 + 경쟁 상점 진열대.
        ItemTally ShelvedProducts()
        {
            var builder = new ItemTally.Builder();
            foreach (var product in ItemIds.Products)
                builder.Add(product, Shop.CounterOf(product) + Competitor.ShelfOf(product));
            return builder.Build();
        }
    }
}
