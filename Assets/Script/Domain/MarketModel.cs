using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 시세 산정. 전날 전투 결과 · 재고 · 수요를 받아 오늘의 <see cref="DailyQuote"/>를 만든다(기획서 §5.2).
    ///
    /// **난수를 받지 않는다.** 기획서 §5.2가 정한 입력은 전날 전투 결과 · 재고 · 수요뿐이고 난수가
    /// 아니다. 시세를 확정된 상태의 순수 함수로 두면 확정 3번("시세는 확정된 상태의 순수 함수")이
    /// 타입 수준에서 지켜지고, Stage 3의 "같은 시드로 두 번 돌리면 같은 DayResult" 검증이 공짜로 성립한다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class MarketModel
    {
        readonly SimulationParameters p;

        public MarketModel(SimulationParameters parameters)
        {
            p = parameters;
        }

        /// <summary>첫날 공시. 전투 결과가 없으므로 기준가 그대로다.</summary>
        public DailyQuote Initial(int day)
        {
            var quotes = new ItemQuote[ItemIds.Count];
            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                int price = p.BasePriceOf(id);
                int marketStock = ItemIds.IsMaterial(id) ? p.BaseStockOf(id) : 0;
                quotes[i] = new ItemQuote(price, 0, marketStock);
            }
            return new DailyQuote(day, quotes);
        }

        /// <summary>
        /// 전날 시세·전투 결과·판매량으로 오늘 공시를 만든다. <paramref name="events"/>는 선택
        /// 인자다(Stage 7 3단계 이전의 모든 기존 호출부가 4개 인자만 넘기고도 그대로 컴파일돼야
        /// 한다) — null이면 이벤트 충격이 전혀 없는 것처럼 동작한다.
        /// </summary>
        public DailyQuote Next(int day, DailyQuote previous, CombatOutcome outcome, ItemTally soldYesterday, EventScheduler events = null)
        {
            var quotes = new ItemQuote[ItemIds.Count];
            for (int i = 0; i < ItemIds.Count; i++)
            {
                var id = (ItemId)i;
                int marketStock = ItemIds.IsMaterial(id) ? outcome.ResourceInflow[id] : 0;
                // 확정 3(기획서 §7): 공급 충격은 물량과 가격을 같은 아침에 같이 움직인다. 여기서
                // marketStock을 먼저 줄이고 그 값을 그대로 ComputePrice와 ItemQuote.MarketStock에
                // 둘 다 넘기는 이유다 — 플레이어가 그날 아침 소문 게시판에서 품귀 소식을 읽었는데
                // 매대에는 여전히 물량이 그대로 쌓여 있으면(가격만 오르고 살 수 있는 양은 안
                // 줄면) 소문과 화면이 어긋나 보인다. 완제품에는 공급 충격을 걸지 않는다(재료만
                // Data가 캐는 대상이라 Supply 이벤트의 TargetItem도 항상 재료다).
                if (events != null && ItemIds.IsMaterial(id))
                    marketStock = marketStock * events.SupplyMultiplierPercent(id) / 100;

                int price = ComputePrice(id, marketStock, outcome, soldYesterday);
                int delta = price - previous[id].Price;
                quotes[i] = new ItemQuote(price, delta, marketStock);
            }
            return new DailyQuote(day, quotes);
        }

        /// <summary>★ 가격 공식의 유일한 지점.</summary>
        int ComputePrice(ItemId id, int marketStock, CombatOutcome outcome, ItemTally soldYesterday)
        {
            int b = p.BasePriceOf(id);
            int pressure;

            if (ItemIds.IsMaterial(id))
            {
                // 물량이 적을수록 pressure가 커진다(품귀 → 가격 상승).
                int baseStock = Math.Max(1, p.BaseStockOf(id));
                pressure = (baseStock - marketStock) * p.MarketSupplySensitivityPercent / baseStock;
            }
            else
            {
                int reference = Math.Max(1, p.MarketProductDemandReference);
                int demandPressure = (soldYesterday[id] - reference) * p.MarketDemandSensitivityPercent / reference;
                // 모험가가 죽을수록 장비값이 뛴다 — 기획서의 "던전이 평화로우면 돈을 못 번다"를
                // 그대로 옮긴 것이다.
                int deathPressure = outcome.Casualties * p.MarketDeathPressurePercent;
                pressure = demandPressure + deathPressure;
            }

            long price = b + (long)b * pressure / 100;
            // 이 밴드가 가격 발산을 막는 유일한 장치다(§6 검증 항목 "발산 없음").
            long lo = Math.Max(1, b * (100 - p.PriceSwingPercent) / 100);
            long hi = Math.Max(lo, b * (100 + p.PriceSwingPercent) / 100);
            price = Math.Max(lo, Math.Min(hi, price));

            return (int)price;
        }
    }
}
