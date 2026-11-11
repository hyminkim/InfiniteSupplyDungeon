using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>밤 연출의 한 턴. Blue는 파랑 채움(기력 S_t/S_max), Advance는 진격률(x_t/D_target)이며 둘 다 0..1이다(연출 전용).</summary>
    public readonly struct CombatTurnView
    {
        public int Turn { get; }
        /// <summary>턴 종료 시 파랑 채움 = S_t / S_max.</summary>
        public float Blue { get; }
        /// <summary>턴 종료 시 진격률 = x_t / D_target.</summary>
        public float Advance { get; }
        public bool PotionUsed { get; }
        /// <summary>빨강 채움 = 남은 던전 = 1 − Advance.</summary>
        public float Red => 1f - Advance;

        public CombatTurnView(int turn, float blue, float progress, bool potionUsed)
        {
            Turn = turn;
            Blue = blue;
            Advance = progress;
            PotionUsed = potionUsed;
        }
    }

    /// <summary>
    /// 밤 연출(§6.5). 등급과 턴별 게이지 기록이다. ★ 습격 여부는 담지 않는다 — 실패 연출이 "암시"만 하고
    /// 실제 손실은 다음 날 아침 <see cref="MorningReport.Raid"/>가 밝힌다. Night 단계에서만 있다.
    /// </summary>
    public sealed class NightReport
    {
        /// <summary>방금 끝난 날.</summary>
        public int Day { get; }
        public OutcomeGrade Grade { get; }
        /// <summary>해 질 녘에 파랑이 차오르는 목표(S_0 / S_max, 0..1). 식량을 덜 팔았으면 1보다 낮다.</summary>
        public float StartBlue { get; }
        public IReadOnlyList<CombatTurnView> Turns { get; }

        public NightReport(int day, OutcomeGrade grade, float startBlue, IReadOnlyList<CombatTurnView> turns)
        {
            Day = day;
            Grade = grade;
            StartBlue = startBlue;
            Turns = turns;
        }
    }
}
