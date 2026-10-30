using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// R&amp;D 연구의 비용·효과 공식(R&amp;D 기획서 v1.0 §3.3). 정적 순수 계산이다 — 상태 클래스를 모르고 난수를 쓰지 않는다.
    /// 레벨 L은 "이미 완료한 레벨"(초기 0)이고, <see cref="Cost"/>는 다음 단계(L+1)를 연구하는 비용이다.
    /// 모든 계수는 <see cref="SimulationParameters"/>에서 읽는다(하드코딩 금지).
    /// </summary>
    public static class ResearchModel
    {
        public static ResearchTab TabOf(ResearchId id)
        {
            switch (id)
            {
                case ResearchId.Warehouse:
                case ResearchId.Counter:
                case ResearchId.Workshop:
                    return ResearchTab.Expansion;
                case ResearchId.Weapon:
                case ResearchId.Armor:
                case ResearchId.Potion:
                    return ResearchTab.Quality;
                default:
                    return ResearchTab.Contract;
            }
        }

        /// <summary>무한 반복 연구인가. 선물 거래 해금(RND-007)만 단발이다.</summary>
        public static bool IsRepeatable(ResearchId id) => id != ResearchId.FuturesUnlock;

        /// <summary>선행 연구(레벨 1 이상 완료 필요). 없으면 null. 배율 확장(RND-008)은 선물 거래 해금(RND-007)이 선행이다.</summary>
        public static ResearchId? Prerequisite(ResearchId id) =>
            id == ResearchId.FuturesLeverage ? ResearchId.FuturesUnlock : (ResearchId?)null;

        // ── 비용 (§3.3-1) ────────────────────────────────────────

        /// <summary>다음 단계(L+1)의 마석 비용. 단발 연구는 해금 비용 고정.</summary>
        public static int Cost(ResearchId id, int level, SimulationParameters p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            switch (id)
            {
                case ResearchId.Warehouse: return Linear(p.RndWarehouseBaseCost, p.RndWarehouseCostStep, level);
                case ResearchId.Counter: return Linear(p.RndCounterBaseCost, p.RndCounterCostStep, level);
                case ResearchId.Workshop: return Linear(p.RndCraftBaseCost, p.RndCraftCostStep, level);
                case ResearchId.Weapon: return Linear(p.RndWeaponBaseCost, p.RndWeaponCostStep, level);
                case ResearchId.Armor: return Linear(p.RndArmorBaseCost, p.RndArmorCostStep, level);
                case ResearchId.Potion: return Linear(p.RndPotionBaseCost, p.RndPotionCostStep, level);
                case ResearchId.FuturesUnlock: return p.RndFuturesUnlockCost;
                default: return Linear(p.RndFuturesMultBaseCost, p.RndFuturesMultCostStep, level);
            }
        }

        // 비용 산출을 이 한 함수로 분리해 둔다 — 테스트 결과에 따라 2차 전환(§3.3 주: base + step * L * L)이 필요하면 여기만 바꾼다.
        static int Linear(int baseCost, int costStep, int level) => baseCost + costStep * level;

        // ── 확장 효과 (§3.3-2) ───────────────────────────────────

        public static int WarehouseCapacity(int level, SimulationParameters p) => p.InitialCapWarehouse + p.RndWarehouseCapStep * level;
        public static int CounterCapacity(int level, SimulationParameters p) => p.InitialCapCounter + p.RndCounterCapStep * level;
        public static int CraftCapacity(int level, SimulationParameters p) => p.InitialCapCraft + p.RndCraftCapStep * level;

        // ── 품질 효과 (§3.3-3) ───────────────────────────────────

        public static double AtkPerSword(int level, SimulationParameters p) => p.AtkPerSword + p.RndWeaponAtkStep * level;
        public static double DefPerArmor(int level, SimulationParameters p) => p.DefPerArmor + p.RndArmorDefStep * level;
        public static int PotionHeal(int level, SimulationParameters p) => p.PotionHeal + p.RndPotionHealStep * level;

        /// <summary>품목의 품질 레벨: 철검=무기, 가죽 갑옷=방어구, 포션=포션 연구. 식량 등 그 밖의 품목은 항상 0.</summary>
        public static int QualityLevelOf(ItemId product, ResearchState state)
        {
            switch (product)
            {
                case ItemId.IronSword: return state.LevelOf(ResearchId.Weapon);
                case ItemId.LeatherArmor: return state.LevelOf(ResearchId.Armor);
                case ItemId.Potion: return state.LevelOf(ResearchId.Potion);
                default: return 0;
            }
        }

        /// <summary>★ Formula R&amp;D §3.3-3 BasePrice_j(L) = floor(BasePrice_j,0 × (1.0 + priceScalePerQuality × L)).</summary>
        public static int BaseValue(ItemId product, int qualityLevel, SimulationParameters p) =>
            (int)Math.Floor(p.BaseValue[(int)product] * (1.0 + p.RndQualityPriceScale * qualityLevel));

        /// <summary>현재 레벨 기준 완제품 4종의 유효 기초가(ItemId 인덱스, 완제품 칸만 값).</summary>
        public static int[] EffectiveBaseValues(ResearchState state, SimulationParameters p)
        {
            var values = new int[ItemIds.Count];
            foreach (var product in ItemIds.Products) values[(int)product] = BaseValue(product, QualityLevelOf(product, state), p);
            return values;
        }

        // ── 계약 (§3.3-4) ────────────────────────────────────────

        /// <summary>선물 거래 최대 배율. 해금 전 0, 해금 후 기본 배율 + 배율 확장 레벨 × 증가량.</summary>
        public static double FuturesMaxLeverage(ResearchState state, SimulationParameters p) =>
            !state.IsFuturesUnlocked ? 0.0 : p.RndFuturesBaseMultiplier + p.RndFuturesMultStep * state.LevelOf(ResearchId.FuturesLeverage);

        /// <summary>
        /// 레벨 L에서 이 연구가 보여 주는 값(현재 → 다음 표시용): 용량 / ATK / DEF / Heal / 선물 최대 배율.
        /// 선물 거래 해금은 0(잠김) → 기본 배율(해금), 배율 확장은 L 레벨일 때의 최대 배율이다(해금 전제).
        /// </summary>
        public static double Value(ResearchId id, int level, SimulationParameters p)
        {
            switch (id)
            {
                case ResearchId.Warehouse: return WarehouseCapacity(level, p);
                case ResearchId.Counter: return CounterCapacity(level, p);
                case ResearchId.Workshop: return CraftCapacity(level, p);
                case ResearchId.Weapon: return AtkPerSword(level, p);
                case ResearchId.Armor: return DefPerArmor(level, p);
                case ResearchId.Potion: return PotionHeal(level, p);
                case ResearchId.FuturesUnlock: return level >= 1 ? p.RndFuturesBaseMultiplier : 0.0;
                default: return p.RndFuturesBaseMultiplier + p.RndFuturesMultStep * level;
            }
        }
    }
}
