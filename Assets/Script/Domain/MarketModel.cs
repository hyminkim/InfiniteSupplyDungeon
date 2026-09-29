using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 하루치 시세를 만드는 데 필요한 어제·오늘의 관측값(도메인_모델.md §3.6). 파라미터가 많아 메서드 인자로
    /// 풀어 쓰면 순서를 헷갈리기 쉬워서 묶었다. 값만 담는다 — 계산은 <see cref="MarketModel"/>이 한다.
    /// </summary>
    public readonly struct MarketInputs
    {
        /// <summary>재료별, 어제 두 상점이 산 수량(재료 가격의 수요 쪽).</summary>
        public ItemTally MaterialDemandYesterday { get; init; }
        /// <summary>재료별, 오늘의 전체 공급(길드 할당 두 몫의 합).</summary>
        public ItemTally TotalSupplyToday { get; init; }
        /// <summary>재료별, 오늘 플레이어 몫 — 시세표의 MarketStock이 된다.</summary>
        public ItemTally PlayerSupplyToday { get; init; }
        /// <summary>완제품별, 시세 시점의 진열 재고(플레이어 매대 + 경쟁 상점 진열대).</summary>
        public ItemTally ShelvedProducts { get; init; }
        public int Population { get; init; }
        public int EquippedWeapons { get; init; }
        public int EquippedArmors { get; init; }
        public double CpTotal { get; init; }
        public long Danger { get; init; }
        public ResearchState Research { get; init; }
    }

    /// <summary>
    /// 공시가 산정(기획서 §4.2-2, Q3). 목표가를 먼저 구하고, 어제 가격에서 그쪽으로 완충해 다가가게 한 뒤
    /// 클램프한다. 재료는 수급(수요/공급), 완제품은 모험가의 필요/진열 재고가 목표를 정한다.
    /// 상태를 들지 않는다 — 어제 시세표(<see cref="DailyQuote"/>)가 곧 상태다.
    /// </summary>
    public sealed class MarketModel
    {
        readonly SimulationParameters p;

        public MarketModel(SimulationParameters parameters)
        {
            p = parameters ?? throw new ArgumentNullException(nameof(parameters));
        }

        /// <summary>
        /// 1일차 시세. 재료는 기준 매입가, 완제품은 (연구 반영) 기준 가치 그대로이고 등락은 0이다.
        /// <paramref name="playerSupply"/>는 플레이어 몫 공급(MarketStock).
        /// </summary>
        public DailyQuote Initial(int day, ItemTally playerSupply, ResearchState research)
        {
            var quotes = new ItemQuote[ItemIds.Count];
            foreach (var material in ItemIds.Materials)
                quotes[(int)material] = new ItemQuote(p.BaseBuyPriceOf(material), 0, playerSupply[material]);
            foreach (var product in ItemIds.Products)
                quotes[(int)product] = new ItemQuote(Math.Max(1, (int)Math.Round(research.ValueOf(product, p), MidpointRounding.AwayFromZero)), 0, 0);
            return new DailyQuote(day, quotes);
        }

        /// <summary>어제 시세표에서 오늘 시세표를 만든다.</summary>
        public DailyQuote Next(int day, DailyQuote previous, in MarketInputs inputs)
        {
            var quotes = new ItemQuote[ItemIds.Count];
            double deficit = AdventurerMarket.Deficit(inputs.CpTotal, inputs.Danger, p);

            foreach (var material in ItemIds.Materials)
            {
                int basePrice = p.BaseBuyPriceOf(material);
                double target = MaterialTarget(basePrice, inputs.MaterialDemandYesterday[material], inputs.TotalSupplyToday[material]);
                int prev = previous[material].Price;
                int price = SmoothedPrice(prev, target, basePrice);
                quotes[(int)material] = new ItemQuote(price, price - prev, inputs.PlayerSupplyToday[material]);
            }

            foreach (var product in ItemIds.Products)
            {
                double value = inputs.Research.ValueOf(product, p);
                double need = ProductNeed(product, inputs, deficit);
                double target = ProductTarget(value, need, inputs.ShelvedProducts[product]);
                int prev = previous[product].Price;
                int price = SmoothedPrice(prev, target, value);
                quotes[(int)product] = new ItemQuote(price, price - prev, 0);
            }

            return new DailyQuote(day, quotes);
        }

        /// <summary>
        /// ★ Formula (재료 목표가): target = Base · clamp((DemandPrev / max(1, SupplyToday))^Elasticity, Floor, Ceiling).
        /// 어제 많이 팔렸는데 오늘 공급이 적으면(희소) 오르고, 공급이 넘치면(과잉) 내린다.
        /// </summary>
        public double MaterialTarget(int basePrice, double demandPrev, double supplyToday)
        {
            return basePrice * ClampedPressure(demandPrev / Math.Max(1.0, supplyToday));
        }

        /// <summary>
        /// ★ Formula (완제품 목표가): target = Value · clamp((Need / max(1, Shelved))^Elasticity, Floor, Ceiling).
        /// 모험가가 필요로 하는데 진열된 게 적으면 오르고, 재고가 넘치면 내린다.
        /// </summary>
        public double ProductTarget(double value, double need, double shelved)
        {
            return value * ClampedPressure(need / Math.Max(1.0, shelved));
        }

        /// <summary>
        /// ★ Formula (필요량 Need): 무기 (N−W)·(1+deficit), 방어구 (N−A)·(1+deficit), 식량 N, 포션 N·(1+deficit).
        /// deficit은 전투력이 권장치에 못 미친 정도(<see cref="AdventurerMarket.Deficit"/>)다.
        /// </summary>
        public double ProductNeed(ItemId product, in MarketInputs inputs, double deficit)
        {
            switch (ItemIds.CategoryOf(product))
            {
                case ProductCategory.Weapon: return Math.Max(0, inputs.Population - inputs.EquippedWeapons) * (1.0 + deficit);
                case ProductCategory.Armor: return Math.Max(0, inputs.Population - inputs.EquippedArmors) * (1.0 + deficit);
                case ProductCategory.Rations: return inputs.Population;
                default: return inputs.Population * (1.0 + deficit);
            }
        }

        /// <summary>
        /// ★ Formula (완충 + 클램프): price = prev + round(Smoothing · (target − prev)), [ceil(Base·Floor), floor(Base·Ceiling)]로 자르고 최소 1.
        /// 하한은 올림, 상한은 내림이라 정수 가격이 실수 구간 밖으로 나가지 않는다. Base는 재료면 기준 매입가, 완제품이면 (연구 반영) 가치.
        /// 보폭(step)을 반올림하고 .5는 0에서 먼 쪽으로 — 문서의 round(prev + step)와 같지만, 동률(.5)일 때 항상 목표 쪽으로
        /// 굴러서 가격이 목표 바로 앞에서 멈추지 않는다(값을 통째로 반올림하면 내려가는 쪽만 한 칸 앞에서 멈춘다).
        /// </summary>
        public int SmoothedPrice(int previous, double target, double basePrice)
        {
            int price = previous + (int)Math.Round(p.PriceSmoothing * (target - previous), MidpointRounding.AwayFromZero);

            int low = Math.Max(1, (int)Math.Ceiling(basePrice * p.PriceFloor));
            int high = Math.Max(low, (int)Math.Floor(basePrice * p.PriceCeiling));
            if (price < low) price = low;
            if (price > high) price = high;
            return price;
        }

        double ClampedPressure(double ratio)
        {
            double pressure = Math.Pow(ratio, p.PriceElasticity);
            return Math.Min(p.PriceCeiling, Math.Max(p.PriceFloor, pressure));
        }
    }
}
