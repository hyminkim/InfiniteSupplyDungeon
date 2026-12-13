using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 밤 연출의 한 턴. Blue는 파랑 채움(기력 S_t/S_max), Advance는 진격률(x_t/D_target, 떨어지는 효과용), Red는 빨강 채움(남은 던전 체력 비율)이며
    /// 모두 0..1이다(연출 전용). 던전 체력은 밤을 넘어 이어지므로 Red는 Advance로 못 구하고 저장해 둔다.
    /// </summary>
    public readonly struct CombatTurnView
    {
        public int Turn { get; }
        /// <summary>턴 종료 시 파랑 채움 = S_t / S_max.</summary>
        public float Blue { get; }
        /// <summary>턴 종료 시 진격률 = x_t / D_target.</summary>
        public float Advance { get; }
        public bool PotionUsed { get; }
        /// <summary>턴 종료 시 빨강 채움 = 남은 던전 체력 / 최대 체력. 밤의 <see cref="NightReport.StartRed"/>에서 시작해 마지막 턴에 밤이 끝난 뒤의 값에 닿는다.</summary>
        public float Red { get; }

        public CombatTurnView(int turn, float blue, float progress, bool potionUsed, float red = -1f)
        {
            Turn = turn;
            Blue = blue;
            Advance = progress;
            PotionUsed = potionUsed;
            Red = red < 0f ? 1f - progress : red; // 값을 안 주면(옛 호출·테스트) 던전이 매 밤 새로 시작한다고 보고 1 − 진격률.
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
        /// <summary>해 질 녘에 빨강이 차오르는 목표(밤이 오기 전 던전 체력 비율, 0..1). 지난밤에 깎인 만큼 1보다 낮다.</summary>
        public float StartRed { get; }
        public IReadOnlyList<CombatTurnView> Turns { get; }
        /// <summary>오늘 밤 출정하는 모험가의 보급률(밤이 오기 전, EndDay 전 값).</summary>
        public AdventurerSupplyView Supply { get; }
        /// <summary>이 밤에 던전을 공략했는가(등급과 무관).</summary>
        public bool Cleared { get; }
        /// <summary>이 밤에 싸운 던전의 번호(1부터). 공략했다면 다음 던전은 +1이다.</summary>
        public int DungeonNumber { get; }

        public NightReport(int day, OutcomeGrade grade, float startBlue, float startRed, IReadOnlyList<CombatTurnView> turns,
            AdventurerSupplyView supply = null, bool cleared = false, int dungeonNumber = 1)
        {
            DungeonNumber = dungeonNumber;
            Supply = supply ?? AdventurerSupplyView.Uniform(1f);
            Cleared = cleared;
            Day = day;
            Grade = grade;
            StartBlue = startBlue;
            StartRed = startRed;
            Turns = turns;
        }
    }
}
