using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 하루(②오전 공시 → ③영업 → ④저녁 결산 → ⑤밤)를 한 단위로 굴리는 척추.
    /// `CombatResolver` · `MarketModel` · `NewsModel` · `ShopState` · `DungeonState` ·
    /// `AdventurerParty`를 모두 쥐고 있으면서, 그날 하루가 정확히 어떤 순서로 진행되는지는
    /// 이 클래스 하나(<see cref="AdvanceDay"/>)에만 적혀 있다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class EconomySimulation
    {
        readonly SimulationParameters p;
        readonly ShopState shop;
        readonly Random rng;
        readonly CombatResolver resolver;
        readonly MarketModel market;
        readonly NewsModel news;
        readonly EventScheduler events;

        // 매일 재사용하는 누산기. 배속 밸런싱 루프(1000일)에서 할당을 0으로 유지한다 —
        // CombatResolver.inflowBuilder와 같은 패턴.
        readonly ItemTally.Builder soldQuantityBuilder = new ItemTally.Builder();
        readonly ItemTally.Builder soldRevenueBuilder = new ItemTally.Builder();
        readonly ItemTally.Builder stallRemainingBuilder = new ItemTally.Builder();

        readonly ItemId[] saleOrder = (ItemId[])ItemIds.Products.Clone();

        public int Day { get; private set; } // 아직 진행하지 않은 "오늘"
        public DailyQuote CurrentQuote { get; private set; }
        public DungeonState Dungeon { get; }
        public AdventurerParty Party { get; }

        /// <summary>폐쇄계 검증용 누적 지출 — 유지비로 계 밖에 나간 돈의 총합.</summary>
        public int UpkeepPaidTotal { get; private set; }
        /// <summary>폐쇄계 검증용 누적 지출 — 세금으로 계 밖에 나간 돈의 총합.</summary>
        public int TaxPaidTotal { get; private set; }

        bool initialized;

        public EconomySimulation(SimulationParameters parameters, ShopState shop, Random rng, NewsPhraseEntry[] newsPhrases = null,
            EventDefinitionData[] eventDefinitions = null)
        {
            parameters.Validate();
            this.shop = shop ?? throw new ArgumentNullException(nameof(shop));
            this.rng = rng ?? throw new ArgumentNullException(nameof(rng));
            p = parameters;

            Dungeon = new DungeonState(p);
            Party = new AdventurerParty(p);
            resolver = new CombatResolver(p);
            market = new MarketModel(p);
            news = new NewsModel(newsPhrases);
            events = new EventScheduler(p, eventDefinitions);
        }

        /// <summary>Day 1 시세를 공시하고 돌려준다. 두 번 부르면 예외.</summary>
        public DailyQuote Initialize()
        {
            if (initialized)
                throw new InvalidOperationException("EconomySimulation은 이미 초기화됐다.");

            Day = 1;
            CurrentQuote = market.Initial(1);
            initialized = true;
            return CurrentQuote;
        }

        /// <summary>
        /// 하루를 진행한다. ③영업 확정 → ④저녁 판매 → ④결산 → ⑤밤(습격 → 공방 → 던전/모험가
        /// 갱신) → 다음날 시세·문구 준비, 순서 그대로다.
        /// </summary>
        public DayResult AdvanceDay(PlayerOrder order)
        {
            if (!initialized)
                throw new InvalidOperationException("Initialize()를 먼저 불러야 한다.");

            // ── ③영업 확정 ──────────────────────────────────────
            // UI는 이미 Preview로 유효하지 않은 주문을 막고 있다 — 여기 도달했는데 !IsValid면
            // 호출자(UI/봇)가 Preview를 거치지 않고 Apply했다는 뜻이므로 호출자 버그다.
            var preview = shop.Preview(order, CurrentQuote);
            if (!preview.IsValid)
                throw new InvalidOperationException($"적용할 수 없는 주문이 AdvanceDay에 들어왔다 — {preview}");

            int buyCost = (int)preview.TotalBuyCost; // Preview가 소지금 검사를 통과시켰으므로 int 범위다
            shop.Apply(order, CurrentQuote);

            // ★ 폐쇄계(기획서 §5.1): 플레이어가 재료값으로 낸 돈은 사라지지 않고 모험가
            // 지갑으로 들어간다. 상점과 모험가 사이를 도는 돈이지, 계 밖으로 나가는 돈이 아니다.
            Party.Earn(buyCost);

            // ── ④저녁 판매 ──────────────────────────────────────
            soldQuantityBuilder.Clear();
            soldRevenueBuilder.Clear();

            ShuffleSaleOrder();
            foreach (var product in saleOrder)
            {
                // 수요 상한이 모험가 인구에 비례한다 — 기획서 §6이 "수요 천장을 올리는 유일한
                // 길은 모험가 수"라고 못 박은 것을 그대로 옮긴 것이다.
                int demand = p.MarketProductDemandReference * Party.Population / Math.Max(1, p.AdventurerInitialPopulation);
                // 수요 충격(기획서 §7, Stage 7 4단계). events는 생성자가 항상 만들어 주므로(위 필드
                // 선언 참조) null 가드가 필요 없다 — MarketModel.Next와 달리 EconomySimulation은
                // 외부 호출자가 events 없이 부를 수 있는 공개 API가 아니다.
                demand = demand * events.DemandMultiplierPercent(product) / 100;
                int price = CurrentQuote[product].Price;
                int qty = Math.Min(shop.DisplayedOf(product), demand);

                // 지갑 한도. price가 0이면 지갑이 한도가 되지 않는다.
                if (price > 0) qty = Math.Min(qty, Party.Gold / price);

                if (qty > 0)
                {
                    int revenue = shop.SellFromDisplay(product, qty, price);
                    Party.Spend(revenue);
                    soldQuantityBuilder.Add(product, qty);
                    soldRevenueBuilder.Add(product, revenue);
                }
            }

            var soldQuantity = soldQuantityBuilder.Build();
            var soldRevenue = soldRevenueBuilder.Build();
            int revenueTotal = soldRevenue.Total;

            // ── ④결산 ───────────────────────────────────────────
            int tax = revenueTotal * p.TaxRatePercent / 100;
            int upkeep = p.UpkeepPerDay;

            // ★ shop.Pay는 소지금이 모자라면 예외를 던진다. 1000일 루프에서 파산 한 번에
            // 시뮬레이션 전체가 죽으면 안 되므로, 있는 만큼만 낸다.
            // TODO(기획) 파산(유지비를 못 내는 상태) 규칙 미확정 — 지금은 낼 수 있는 만큼만
            // 내고 넘어간다. 미납분에 대한 페널티나 부채 개념은 없다.
            int due = upkeep + tax;
            int paid = Math.Min(shop.Gold, due);
            shop.Pay(paid);

            int upkeepPaid = Math.Min(paid, upkeep);
            UpkeepPaidTotal += upkeepPaid;
            TaxPaidTotal += paid - upkeepPaid;

            int netProfit = revenueTotal - buyCost - paid;

            // ── ⑤밤 ─────────────────────────────────────────────
            // ★ 전투력이 되는 장비는 진열분이 아니라 오늘 실제로 팔린 분이다 — 안 팔린
            // 진열품은 모험가 손에 없다. 그리고 장비는 누적되지 않는다(어제 산 검이 오늘도
            // 남아 있지 않다). 이건 단순화다.
            // TODO(기획) 장비 소모/보유 모델 미확정 — 지금은 "그날 산 장비로 그날만 싸운다"로
            // 가정했다. 내구도나 재사용 개념이 생기면 이 전제를 다시 봐야 한다.
            var supplied = soldQuantity;
            // 위험도 충격(기획서 §7, Stage 7 4단계): 저녁 판매(수요 충격, 위)와 이 밤 전투(위험도
            // 충격) 둘 다 이날 events.Advance(rng)를 부르기 전에 읽는다 — 즉 오늘 하루가 읽는
            // 건 "어제 밤 끝(N-1일차 결산)에 발동한" 이벤트다. 오늘 아침 소문 게시판에서 플레이어가
            // 읽는 문구도 바로 그 N-1일차 DayResult.NewsPhraseId이므로, 소문을 읽은 그날 하루의
            // 수요·위험도가 실제로 그 소문대로 움직인다(기획서 §7이 요구하는 "루머가 발동일 당일에
            // 바로 체감된다"는 조건). events.Advance(rng)는 아래(⑤밤의 끝)에서 이 하루가 다 끝난
            // 뒤에야 불려서 "내일 읽을" 새 이벤트를 판정한다.
            var outcome = resolver.Resolve(Dungeon, Party, supplied, rng, events);

            RaidLoss raid = default;
            if (outcome.RaidTriggered)
            {
                int lootCount = rng.Next(p.RaidLootCountMin, p.RaidLootCountMax + 1);
                int storageLoss = rng.Next(p.StorageCapacityLossMin, p.StorageCapacityLossMax + 1);
                int stallLoss = rng.Next(p.StallCapacityLossMin, p.StallCapacityLossMax + 1);
                // 확정 3번: 판정은 밤 안에서 전부 끝난다. 아침으로 미루는 "예정" 상태를 만들지 않는다.
                raid = shop.Raid(rng, lootCount, storageLoss, stallLoss);
            }

            // 공방 투입 + 가공은 습격 뒤에 — 이미 털린 재고로 가공할 수는 없다(로드맵 §3-1).
            // 지시 수량을 여기서 한 번 더 조이는 이유 — ③영업에서 Preview가 검증한 뒤에 습격이
            // 재고를 털어갈 수 있다(그때는 지시한 만큼 못 만든다). 남은 만큼만 만들고 예외를
            // 던지지 않는다.
            foreach (var material in ItemIds.Materials)
            {
                int amount = Math.Min(order.CraftOf(material), Math.Min(shop.StockOf(material), shop.WorkshopFree));
                if (amount > 0) shop.PutInWorkshop(material, amount);
            }
            int crafted = shop.CraftOvernight();

            Dungeon.AdvanceNight(p);
            Party.Replenish(p);

            // ★ 이벤트 판정은 밤(N일차) 끝에서 한다 — 그래서 오늘 발동한 공급 충격이 바로 다음
            // market.Next(Day + 1, ...) 호출(N+1일 시세)에 실리고, 문구도 같은 DayResult(N일차
            // 결과)에 실려 플레이어에게 같은 아침 화면(소문 게시판 + 오늘 시세)으로 함께 도착한다
            // (확정 3). 오늘의 저녁 판매(수요, 위)와 밤 전투(위험도, 위)는 이 호출보다 앞서
            // 실행되므로 오늘 발동한 이벤트가 아니라 "어제 밤 끝에 발동한" 이벤트를 읽는다 — 다음
            // AdvanceDay 호출(N+1일차)에서야 이 스케줄러가 오늘 발동한 이벤트를 처음 읽는다
            // (Stage 7 4단계, 위 ⑤밤 진입부 주석 참조).
            events.Advance(rng);

            // ── 다음날 준비 ──────────────────────────────────────
            var tomorrowQuote = market.Next(Day + 1, CurrentQuote, outcome, supplied, events);
            // Stage 7 5단계(§7): events.Advance(rng)가 이미 위에서 끝났으므로 FiredPhraseIds는
            // "오늘 밤 발동한(=내일 아침 읽을)" 이벤트의 문구 풀이다. NewsModel은 EventScheduler를
            // 몰라도 되게(NewsModel.SelectPhrase 문서 참조) 여기서 원시 목록만 뽑아 넘긴다.
            int phraseId = news.SelectPhrase(outcome, raid, rng, events.FiredPhraseIds);

            stallRemainingBuilder.Clear();
            foreach (var product in ItemIds.Products)
                stallRemainingBuilder.Add(product, shop.DisplayedOf(product));
            var stallRemaining = stallRemainingBuilder.Build();

            var result = new DayResult
            {
                Day = Day,
                SoldQuantity = soldQuantity,
                SoldRevenue = soldRevenue,
                Revenue = revenueTotal,
                BuyCost = buyCost,
                Upkeep = upkeep,
                Tax = tax,
                NetProfit = netProfit,
                CraftedQuantity = crafted,
                Combat = outcome,
                Raid = raid,
                StallRemaining = stallRemaining,
                NewsPhraseId = phraseId,
                FiredEventId = events.FiredEventId,
                TomorrowQuote = tomorrowQuote,
            };

            CurrentQuote = tomorrowQuote;
            Day++;

            // ★ Stage 1에서 실제로 밟았던 함정: 목표 수량 계약에서 "지금 매대 그대로"의
            // '지금'은 하루가 끝난 시점이다. Apply 직후에 부르면 저녁 판매 전 수량이 목표로
            // 박히고, 밤에 팔려 매대가 줄면 목표만 어제 값으로 남아 다음 날 주문이
            // StockShort로 막힌다. 여기(하루의 맨 끝)서 부르는 덕분에 TradingPhaseDriver가
            // 수동으로 부르던 책임이 AdvanceDay 안으로 들어왔다.
            shop.ResetOrder(order);

            return result;
        }

        /// <summary>
        /// 앞 품목이 모험가 지갑을 먼저 먹는 순서 편향이 있어 매일 순서를 섞는다. 이건 임시 조치다 —
        /// 품목별 수요를 파라미터/이벤트로 정하게 되면(예: 슬라임 폭증 이벤트로 갑옷 수요 증가) 그쪽이
        /// 이 셔플을 대체한다. rng는 시드 고정이므로 결정성은 유지된다.
        /// </summary>
        void ShuffleSaleOrder()
        {
            for (int i = saleOrder.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (saleOrder[i], saleOrder[j]) = (saleOrder[j], saleOrder[i]);
            }
        }
    }
}
