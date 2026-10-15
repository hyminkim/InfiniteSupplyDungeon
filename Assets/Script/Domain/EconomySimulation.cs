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
    /// 흐름: <see cref="Initialize"/>(1일 차 아침, §2.3) → [매입·가공·진열] → <see cref="OpenBusiness"/>(⑦~⑨) → [창고 정리] →
    /// <see cref="EndDay"/>(⑩~⑪, Day++, 다음 날 아침 ①~④⑤) → ...
    ///
    /// 난수 규율(결정성): 난수는 <see cref="EndDay"/>에서만 뽑는다. 순서는 (1) 철검 EquippedWeapon개 각각 NextDouble 1회,
    /// (2) 갑옷 EquippedArmor개 각각 1회, (3) 원정이 실패이고 0 &lt; P_raid &lt; 1일 때만 습격 판정 NextDouble 1회 — <see cref="PostExpedition.Resolve"/>의 순서 그대로다.
    /// 플레이어 명령과 <see cref="OpenBusiness"/>와 아침 처리는 난수를 쓰지 않는다. 그래서 같은 시드 + 같은 명령열이면 시세·결과가 항상 같다.
    ///
    /// 통화 원장(§1.2, §5.10): 새 통화가 생기는 곳은 길드의 마석 왕국 납품(<see cref="MagicIssuedTotal"/>) 한 곳, 사라지는 곳은 수리비·유지비뿐이다.
    /// 그 밖의 모든 이동(매입·판매·길드 매입)은 Shop.Gold / Guild.Gold / Adventurers.Cash 사이의 이동이라
    /// <see cref="TotalGold"/> == <see cref="ExpectedTotalGold"/>가 모든 명령 뒤에 성립해야 한다. 사건 즉시형(골드 증감)은 이번 빌드 범위가 아니다.
    ///
    /// 시차 체인(§2.4): 원재료 시세(②)는 전일 완제품 시세(PrevProductPrice)와 전일 원재료 소화율을, 완제품 시세(④)는 당일 원재료 시세와 전일 완제품 소화율을 읽는다.
    /// PrevXxx 저장은 ⑨(영업 개시 끝)에서 한다.
    ///
    /// 판단(명세 모호 — "어느 D인가"): 명세 §5.1은 Supply_value의 D를 "원정을 수행한 당일 위험도 D_t(갱신 전 값)"로 못박았다. 그래서 ①의 Supply_value는
    /// 갱신 전 D_t로 구해 ②의 P_min(= Base × Cost_total / Supply_value)에도 그대로 쓰인다. 반면 §5.4의 P_max 위험도 항(1 + (D−100)/200 × 2)과 §5.2의 N은
    /// "오늘의 시장 상태"를 묘사하는 입력이라 갱신 후 D_{t+1}, N_{t+1}(= 새 날의 Dungeon.Danger, Adventurers.Population)을 쓴다.
    /// 이렇게 읽어야 1일 차(D0)에서 2일 차로 넘어갈 때 완제품 시세 상한이 새 날의 위험도를 반영하고, 대성공(D 하락)·실패(D 상승)가 이튿날 시세에 즉시 보인다는
    /// §5.1 설계 의도("익일 장비 시세가 디플레이션")와 맞는다. 되돌리려면 StartNextMorning의 danger 인자만 바꾸면 된다.
    ///
    /// 판단(명세 공백): 사건·소문 선정(⑤)은 단계 3의 몫이라 <see cref="SelectEventsAndRumours"/>가 빈 훅으로 ④ 바로 뒤에 놓여 있다. 1일 차는 호출하지 않는다(§2.3).
    /// 판단(명세 공백): 결산 단계(Settlement)에서도 창고→매대 이동(SetCounter)을 허용한다 — §5.7-2 창고 정리의 1단계가 "매대 이동"이기 때문이다.
    /// 매입과 작업장 투입은 Trading 전용이다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class EconomySimulation
    {
        readonly Random rng;
        readonly List<Rumour> todayRumours = new List<Rumour>();

        // 시세와 시차 체인 상태(§4.3.3).
        int[] currentRawPrice;          // CurrentRawPrice
        int[] currentProductPrice;      // CurrentProductPrice
        int[] prevProductPrice;         // PrevProductPrice (⑨에서 저장)
        double[] prevRawCR;             // PrevRawCR
        double[] prevProductCR;         // PrevProductCR
        int[] yesterdayRawPrice;        // 시세표 Delta 계산용(어제의 원재료 시세). 1일 차는 null.
        int[] yesterdayProductPrice;    // 시세표 Delta 계산용(어제의 완제품 시세). 1일 차는 null.

        // 오늘의 채굴·매입 상태.
        MiningResult mining;
        readonly int[] boughtByPlayer = new int[ItemIds.Count];
        int[] qtyGuildToday = new int[ItemIds.Count];
        int foodBoughtToday;            // ⑦에서 모험가가 산 식량 = 원정 식량 충족의 근거(§5.8)

        bool initialized;
        DailyQuote quote;
        bool quoteDirty = true;

        public SimulationParameters Parameters { get; }
        public RecipeBook Recipes { get; }
        public IEffectModifiers Effects { get; }

        /// <summary><see cref="Initialize"/>(1일 차 아침)를 이미 불렀는가. Session이 "이미 시작한 시뮬레이션인가"를 가리는 데 쓴다.
        public bool IsInitialized => initialized;

        public int Day { get; private set; } = 1;
        public DayStage Stage { get; private set; } = DayStage.Trading;

        public PlayerShop Shop { get; }
        public AdventurerMarket Adventurers { get; }
        public DungeonState Dungeon { get; }
        public GuildState Guild { get; }

        /// <summary>마지막 영업의 결과. 첫 영업 전에는 null.</summary>
        public BusinessResult LastBusiness { get; private set; }

        /// <summary>마지막 밤의 결과. 첫 밤 전에는 default(Day == 0).</summary>
        public NightResult LastNight { get; private set; }

        /// <summary>오늘 공시된 소문. 단계 3(사건 레이어) 전까지는 비어 있다.</summary>
        public IReadOnlyList<Rumour> TodayRumours => todayRumours;

        // ── 통화 원장 ────────────────────────────────────────────

        /// <summary>시작 시점의 전체 통화(플레이어 + 길드 + 모험가).</summary>
        public long InitialTotalGold { get; }
        /// <summary>마석 왕국 납품으로 새로 발행된 누적 통화 — 유일한 발행원(§1.2).</summary>
        public long MagicIssuedTotal { get; private set; }
        /// <summary>창고 수리비로 소멸한 누적 통화.</summary>
        public long RepairSpentTotal { get; private set; }
        /// <summary>창고 유지비로 소멸한 누적 통화.</summary>
        public long MaintPaidTotal { get; private set; }

        // ── 디버그 조회(시뮬레이션·개발용; 플레이어 스냅샷으로는 내보내지 않는다) ──
        /// <summary>전일 원재료 소화율 PrevRawCR(ItemId 인덱스). 개발·시뮬레이션 전용 읽기 창구.</summary>
        public IReadOnlyList<double> PrevRawCR => prevRawCR;
        /// <summary>전일 완제품 소화율 PrevProductCR(ItemId 인덱스). 개발·시뮬레이션 전용 읽기 창구.</summary>
        public IReadOnlyList<double> PrevProductCR => prevProductCR;

        public long TotalGold => Shop.Gold + Guild.Gold + Adventurers.Cash;
        public long ExpectedTotalGold => InitialTotalGold + MagicIssuedTotal - RepairSpentTotal - MaintPaidTotal;

        public EconomySimulation(SimulationParameters parameters, Random rng, RecipeBook recipes = null, IEffectModifiers effects = null)
        {
            Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            this.rng = rng ?? throw new ArgumentNullException(nameof(rng));
            Recipes = recipes ?? RecipeBook.Default;
            Effects = effects ?? NoEffects.Instance;

            Shop = new PlayerShop(parameters, Recipes);
            Adventurers = new AdventurerMarket(parameters);
            Dungeon = new DungeonState(parameters);
            Guild = new GuildState(parameters);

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

        /// <summary>오늘 이 원재료를 시장에서 더 살 수 있는 수량(Qty_market − 오늘 이미 산 수량). 원재료가 아니면 0.</summary>
        public int RemainingMarketSupplyOf(ItemId raw)
        {
            if (!initialized || !ItemIds.IsMaterial(raw)) return 0;
            return Math.Max(0, mining.Market[(int)raw] - boughtByPlayer[(int)raw]);
        }

        // ── 1일 차 아침 (§2.3) ───────────────────────────────────

        /// <summary>
        /// 1일 차 아침: 원정 결과 없이 Supply_value = α × D0 × 1.0, 길드 쿼터 분리(이월 0), 원재료·완제품 시세 = BasePrice,
        /// ③ 길드 쿼터 매입(전일 ProductCR 대신 InitialConsumptionRate 가중)과 마석 납품. 사건 선정(⑤)은 생략한다.
        /// 한 번만 부를 수 있다.
        /// </summary>
        public void Initialize()
        {
            if (initialized) throw new InvalidOperationException("Initialize는 한 번만 부를 수 있다.");
            var p = Parameters;

            prevRawCR = FilledCR(p.InitialConsumptionRate);
            prevProductCR = FilledCR(p.InitialConsumptionRate);

            // ① 채굴 입고 — 1일 차 특례: Supply_value = α × D0 × 1.0 (이월 0).
            mining = MiningModel.Compute(MiningModel.Day1SupplyValue(p), p, Guild.BacklogArray, Effects);

            // ② 원재료 시세 — 1일 차 특례: BasePrice.
            currentRawPrice = RawPriceModel.Day1Prices(p);

            // ③ 길드 쿼터 매입·마석 왕국 납품·미매입 이월.
            RunGuildQuotaPurchase();

            // ④ 완제품 시세 — 1일 차 특례: BasePrice. 2일 차 계산의 PrevProductPrice도 이 값이다(§4.3.3).
            currentProductPrice = ProductPriceModel.Day1Prices(p);
            prevProductPrice = (int[])currentProductPrice.Clone();

            // ⑤ 사건·소문 선정 — 1일 차는 생략(§2.3). 소문은 비어 있다(EVT-000/RUM-000 고정 공시는 단계 3).
            todayRumours.Clear();

            initialized = true;
            Day = 1;
            Stage = DayStage.Trading;
            quoteDirty = true;
        }

        // ── 명령: 매입 (⑥-1) ────────────────────────────────────

        public DomainError CanBuy(ItemId raw, int quantity)
        {
            if (!InTrading) return DomainError.WrongStage;
            if (!ItemIds.IsMaterial(raw)) return DomainError.NotAMaterial;
            if (quantity <= 0) return DomainError.InvalidQuantity;
            if (quantity > RemainingMarketSupplyOf(raw)) return DomainError.QuotaExceeded;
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
            if (!InTrading) return DomainError.WrongStage;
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

        // ── 영업 개시 (⑦~⑨) ─────────────────────────────────────

        public DomainError CanOpenBusiness()
        {
            if (!InTrading) return DomainError.WrongStage;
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

            // ⑦ 모험가 구매 — 플레이어 매대 + 길드 재고가 하나의 시장, 예산은 Adventurers.Cash.
            var playerSupply = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products) playerSupply[(int)product] = Shop.CounterOf(product);

            var market = MarketClearing.Clear(p, Adventurers.Population, Adventurers.EquippedWeapons, Adventurers.EquippedArmors,
                Adventurers.HeldPotion, Adventurers.Cash, currentProductPrice, playerSupply, Guild.ProductStockArray, prevProductCR);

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
            foodBoughtToday = market.Sold(ItemId.Rations); // 식량은 소모품 — 원정 식량 충족률의 근거로 오늘만 기억한다.

            // ⑧ 가공품 입고(플레이어·길드) → 창고 유지비. 창고 초과 정리는 Settlement 단계에서 플레이어가 한다(CanEndDay).
            var playerCrafted = Shop.Craft(Recipes);

            var guildCrafting = GuildCrafting.Craft(Recipes, Guild.RawStockArray, Effects);
            Guild.ApplyCrafting(guildCrafting.Products, guildCrafting.RawLeftover);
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
            prevProductPrice = (int[])currentProductPrice.Clone();

            Stage = DayStage.Settlement;
            quoteDirty = true;

            LastBusiness = new BusinessResult(Day, market, playerCrafted, guildCraftedBuilder.Build(), upkeep.paid, upkeep.unpaid);
            return LastBusiness;
        }

        // ── 하루 종료 (⑩~⑪ → 다음 날 아침) ──────────────────────

        public DomainError CanEndDay()
        {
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
            double dangerBefore = Dungeon.Danger; // D_t — 갱신 전 값(§5.1: Supply_value 기준)
            double populationBefore = Adventurers.Population;

            // ⑩ 원정 진격: 장비·오늘 산 식량·보유 포션으로 시뮬레이션한다(난수 없음).
            var expedition = ExpeditionSimulator.SimulateFromEquipment(p, dangerBefore, populationBefore,
                Adventurers.EquippedWeapons, Adventurers.EquippedArmors, foodBoughtToday, Adventurers.HeldPotion, Effects.Fatigue());
            Adventurers.UsePotions(expedition.PotionsUsed);
            foodBoughtToday = 0; // 식량은 출정 시 100% 소모된다(§5.9-1).

            // ⑪ 원정 후처리: 철검 파손 → 갑옷 파손 → 습격 판정(난수는 이 순서로만 소비) → 위험도·인구.
            var post = PostExpedition.Resolve(p, expedition.Grade, expedition.Progress, Adventurers.EquippedWeapons,
                Adventurers.EquippedArmors, dangerBefore, populationBefore, rng, Effects);
            Adventurers.Break(post.BrokenWeapons, post.BrokenArmors);

            RaidLoss raidLoss = default;
            if (post.Raid) raidLoss = Shop.Raid();

            Dungeon.ApplyNight(expedition.Grade, expedition.Progress, post.NextDanger);
            Adventurers.SetPopulation(post.NextPopulation);

            Day++;
            Stage = DayStage.Trading;

            var night = new NightResult(dayDone, expedition.Grade, expedition.Depth, expedition.Progress, expedition.Turns,
                expedition.PotionsUsed, post.BrokenWeapons, post.BrokenArmors, post.Raid, raidLoss,
                post.NextPopulation - populationBefore, dangerBefore, post.NextDanger);
            LastNight = night;

            StartNextMorning(MiningModel.SupplyValue(dangerBefore, expedition.Grade, expedition.Progress, p));
            return night;
        }

        // ── 아침 처리 (2일 차 이후, ①~⑤) ────────────────────────

        void StartNextMorning(double supplyValue)
        {
            var p = Parameters;

            // 어제 시세 보관(시세표 Delta용).
            yesterdayRawPrice = currentRawPrice;
            yesterdayProductPrice = currentProductPrice;

            // 하루 단위 기록 초기화.
            Array.Clear(boughtByPlayer, 0, boughtByPlayer.Length);

            // ① 채굴 입고: 전날 밤 결과로 산출한 Supply_value(갱신 전 D_t 기준) + 길드 미매입 이월분으로 쿼터를 분리한다.
            mining = MiningModel.Compute(supplyValue, p, Guild.BacklogArray, Effects);

            // ② 원재료 시세: 전일 완제품 시세 + 전일 원재료 소화율 + Supply_value + 오늘의 N. (시차 체인 §2.4)
            currentRawPrice = RawPriceModel.Compute(p, Recipes, supplyValue, Adventurers.Population, prevProductPrice, prevRawCR);

            // ③ 길드 쿼터 매입·마석 왕국 납품·미매입 이월.
            RunGuildQuotaPurchase();

            // ④ 완제품 시세: 당일 원재료 시세 + 전일 완제품 소화율 + 갱신 후 D + ③ 이후의 MarketCash + N. (판단: 클래스 주석 참조)
            currentProductPrice = ProductPriceModel.Compute(p, Recipes, currentRawPrice, prevProductCR, Dungeon.Danger,
                Adventurers.Cash, Adventurers.Population);

            // ⑤ 사건·소문 선정 (단계 3에서 채운다).
            SelectEventsAndRumours();

            quoteDirty = true;
        }

        /// <summary>
        /// ⑤ 사건·소문 선정 훅(명세 §5.11, §5.12): 기간 차감·만료 제거 → 발생 수 추첨 → 사건 선택(소문 중복 탈락) → 소문 공시.
        /// 단계 3에서 구현한다. 지금은 아무 일도 하지 않고 소문 목록을 비운다. 2일 차 이후 아침에만 불린다(1일 차는 §2.3 특례로 생략).
        /// 단계 3에서 난수를 쓰게 되면 이 클래스의 "난수는 EndDay에서만" 규율 문구를 함께 고쳐야 한다.
        /// </summary>
        void SelectEventsAndRumours()
        {
            todayRumours.Clear();
        }

        // ── 공통 ─────────────────────────────────────────────────

        /// <summary>
        /// ③ 길드 쿼터 매입을 실행해 상태에 반영한다: 길드 금고 → 모험가 자금(MarketCash)으로 매입 대금 이동, 마석 납품 대금 발행(길드 금고),
        /// 마석 외 원재료는 길드 원재료 재고로 입고, 못 산 잔량은 이월.
        /// 예산은 시작 시점의 길드 금고만이다(<see cref="GuildPurchaseModel"/> 판단). 가중치는 전일 완제품 소화율이다.
        /// </summary>
        void RunGuildQuotaPurchase()
        {
            var purchase = GuildPurchaseModel.Purchase(Parameters, Recipes, mining.Quota, currentRawPrice, Guild.Gold, prevProductCR);

            Guild.Spend(purchase.Spend);
            Adventurers.Earn(purchase.Spend);
            Guild.Earn(purchase.MagicDelivery);
            MagicIssuedTotal += purchase.MagicDelivery;

            foreach (var raw in ItemIds.Materials)
                if (purchase.GuildRawIntake[(int)raw] > 0) Guild.ReceiveRaw(raw, purchase.GuildRawIntake[(int)raw]);
            Guild.SetBacklog(purchase.Backlog);
            qtyGuildToday = purchase.QtyGuild;
        }

        bool InTrading => initialized && Stage == DayStage.Trading;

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
