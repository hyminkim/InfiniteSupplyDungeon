using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 연구 레벨(기획서 §8.1, 도메인_모델.md §3.10). 완제품별 레벨이 시장 전체에 적용된다:
    /// 장비의 전투력(<see cref="CpMultiplierOf"/>)과 완제품의 가치(<see cref="ValueOf"/>)가 다음 시세표부터 오른다.
    /// 연구비 지불은 호출자(Session/EconomySimulation)의 몫이다 — 이 클래스는 레벨과 비용만 안다.
    /// </summary>
    public sealed class ResearchState
    {
        readonly int[] levels = new int[ItemIds.Count];

        /// <summary>완제품의 연구 레벨. 재료를 넘기면 ArgumentException.</summary>
        public int Level(ItemId product)
        {
            RequireProduct(product);
            return levels[(int)product];
        }

        /// <summary>
        /// ★ Formula: 다음 레벨 비용 = ResearchBaseCost · (level + 1)² (TODO(design)). 골드를 소모하는 싱크다.
        /// </summary>
        public long CostOfNext(ItemId product, SimulationParameters p)
        {
            long next = Level(product) + 1;
            return p.ResearchBaseCost * next * next;
        }

        /// <summary>지불 여부와 무관하게 레벨을 올린다. 호출자가 <see cref="CanResearch"/>로 확인하고 골드를 뺀 뒤 부른다.</summary>
        public void Advance(ItemId product)
        {
            RequireProduct(product);
            levels[(int)product]++;
        }

        /// <summary>연구 가능 여부. gold는 지불할 쪽(플레이어)의 현재 골드.</summary>
        public DomainError CanResearch(ItemId product, long gold, SimulationParameters p)
        {
            if (!ItemIds.IsProduct(product)) return DomainError.NotAProduct;
            if (gold < CostOfNext(product, p)) return DomainError.NotEnoughGold;
            return DomainError.None;
        }

        /// <summary>★ Formula: 장비 전투력 배율 = 1 + ResearchCpBonus · level.</summary>
        public double CpMultiplierOf(ItemId product, SimulationParameters p)
        {
            return 1.0 + p.ResearchCpBonus * Level(product);
        }

        /// <summary>★ Formula: 완제품 가치 = BaseValue · (1 + ResearchValueBonus · level).</summary>
        public double ValueOf(ItemId product, SimulationParameters p)
        {
            return p.BaseValueOf(product) * (1.0 + p.ResearchValueBonus * Level(product));
        }

        static void RequireProduct(ItemId product)
        {
            if (!ItemIds.IsProduct(product))
                throw new ArgumentException($"{product}은(는) 완제품이 아니다.", nameof(product));
        }
    }
}
