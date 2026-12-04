using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 던전 노르마 공식(던전 노르마 문서 §1, §4, §5): 던전 체력, 공략 시 다음 위험도, 공략 다음 날 추가 채굴.
    /// 정적 순수 계산이다 — 상태 클래스를 모르고 난수가 없다.
    /// </summary>
    public static class DungeonModel
    {
        /// <summary>
        /// ★ Formula 노르마 §1-5: 던전 최대 체력 = (첫 던전이면 FirstDungeonHpPerDanger, 아니면 DungeonHpPerDanger) × max(1, D).
        /// </summary>
        public static double DungeonMaxHp(SimulationParameters p, double danger, bool first)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            double perDanger = first ? p.FirstDungeonHpPerDanger : p.DungeonHpPerDanger;
            return perDanger * Math.Max(1.0, danger);
        }

        /// <summary>
        /// ★ Formula 노르마 §5-2: 다음 던전 위험도 = max(1, D + DangerStepOnClear + DangerPerFail × 실패 수 − DangerPerDayLeft × 남은 일수).
        /// 남은 일수는 공략한 날 기준 기한까지 남은 날(<see cref="DungeonState.DaysLeft"/>)이고 §6에 따라 위험도는 최소 1이다.
        /// </summary>
        public static double DangerOnClear(SimulationParameters p, double danger, int fails, int daysLeft)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            return Math.Max(1.0, danger + p.DangerStepOnClear + p.DangerPerFail * Math.Max(0, fails) - p.DangerPerDayLeft * daysLeft);
        }

        /// <summary>
        /// ★ Formula 노르마 §4: 대성공 다음 날 아침 추가 채굴 비율. 일반 원재료는 ClearBonusSupplyRate, 마석은 ClearBonusSupplyRate × ClearBonusManaShare.
        /// <see cref="MiningModel.Compute"/>가 품목별로 floor(Total × 이 값)을 더한다.
        /// </summary>
        public static double ClearBonusRate(SimulationParameters p, ItemId raw)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            double rate = p.ClearBonusSupplyRate;
            return raw == ItemId.ManaStone ? rate * p.ClearBonusManaShare : rate;
        }
    }
}
