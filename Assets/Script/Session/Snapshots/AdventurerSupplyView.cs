using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>모험가 보급률 한 줄(무기·방어구·포션·식량 중 하나). 불변.</summary>
    public readonly struct AdventurerSupplyRow
    {
        public ItemId Item { get; }
        /// <summary>장비 강화 수치(연구소 품질 연구 레벨). 식량은 -1 = "없음".</summary>
        public int UpgradeLevel { get; }
        /// <summary>보급률 0..1 = 보유량 / 최대 보급량(100%에서 멈춘다). 최대가 0이면 1.</summary>
        public float Ratio { get; }

        public AdventurerSupplyRow(ItemId item, int upgradeLevel, float ratio)
        {
            Item = item;
            UpgradeLevel = upgradeLevel;
            Ratio = ratio < 0f ? 0f : ratio > 1f ? 1f : ratio;
        }
    }

    /// <summary>
    /// 모험가 보급률(UX-006/018): 무기·방어구·포션·식량 네 줄. ★ 인구는 담지 않는다 — 비율만 공개한다.
    /// 최대 보급량은 시장 수요 계산(<c>MarketClearing.Demands</c>)과 같다: 장비·포션 = 인구 수, 식량 = 인구 수 × max(1, RationStockDays).
    /// </summary>
    public sealed class AdventurerSupplyView
    {
        public AdventurerSupplyRow Weapon { get; }
        public AdventurerSupplyRow Armor { get; }
        public AdventurerSupplyRow Potion { get; }
        public AdventurerSupplyRow Rations { get; }

        /// <summary>무기, 방어구, 포션, 식량 순.</summary>
        public IReadOnlyList<AdventurerSupplyRow> Rows { get; }

        public AdventurerSupplyView(AdventurerSupplyRow weapon, AdventurerSupplyRow armor, AdventurerSupplyRow potion, AdventurerSupplyRow rations)
        {
            Weapon = weapon;
            Armor = armor;
            Potion = potion;
            Rations = rations;
            Rows = Array.AsReadOnly(new[] { weapon, armor, potion, rations });
        }

        /// <summary>보급률 = 보유 / 최대, 0..1로 자른다. 최대가 0 이하면 1(보급할 필요가 없다).</summary>
        public static float RatioOf(int held, int max)
        {
            if (max <= 0) return 1f;
            float ratio = (float)((double)held / max);
            return ratio < 0f ? 0f : ratio > 1f ? 1f : ratio;
        }

        /// <summary>전부 같은 비율인 값(디버그·테스트용).</summary>
        public static AdventurerSupplyView Uniform(float ratio) => new AdventurerSupplyView(
            new AdventurerSupplyRow(ItemId.IronSword, 0, ratio), new AdventurerSupplyRow(ItemId.LeatherArmor, 0, ratio),
            new AdventurerSupplyRow(ItemId.Potion, 0, ratio), new AdventurerSupplyRow(ItemId.Rations, -1, ratio));
    }

    /// <summary>원정 기록 한 줄(정보 탭 던전 하위 탭용): 그날 밤 결과, 출정 보급률, 던전 체력 피해 비율. 불변.</summary>
    public readonly struct ExpeditionLogRow
    {
        public int Day { get; }
        public OutcomeGrade Grade { get; }
        public AdventurerSupplyView Supply { get; }
        /// <summary>그날 밤 깎은 던전 체력 / 최대 체력(0..1).</summary>
        public float HpDamageRatio { get; }

        public ExpeditionLogRow(int day, OutcomeGrade grade, AdventurerSupplyView supply, float hpDamageRatio)
        {
            Day = day;
            Grade = grade;
            Supply = supply;
            HpDamageRatio = hpDamageRatio < 0f ? 0f : hpDamageRatio > 1f ? 1f : hpDamageRatio;
        }
    }
}
