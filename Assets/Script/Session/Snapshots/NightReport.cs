using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>(예전) 전투 연출의 한 라운드. v1.1 원정은 라운드 로그를 만들지 않아 NightReport.Rounds는 항상 비어 있다. HP는 각 진영의 시작을 100으로 본 상대값이다(연출 전용).</summary>
    public readonly struct CombatRoundView
    {
        public int Round { get; }
        public int AdventurerDamage { get; }
        public int MonsterDamage { get; }
        /// <summary>이 라운드가 끝난 뒤의 값.</summary>
        public int AdventurerHp { get; }
        public int MonsterHp { get; }
        public bool PotionUsed { get; }

        public CombatRoundView(int round, int adventurerDamage, int monsterDamage, int adventurerHp, int monsterHp, bool potionUsed)
        {
            Round = round;
            AdventurerDamage = adventurerDamage;
            MonsterDamage = monsterDamage;
            AdventurerHp = adventurerHp;
            MonsterHp = monsterHp;
            PotionUsed = potionUsed;
        }
    }

    /// <summary>
    /// 밤 연출(§6.5). 등급이 전부다(라운드 목록은 v1.1에서 항상 비어 있다). ★ 습격 여부는 담지 않는다 — 실패 연출이 "암시"만 하고
    /// 실제 손실은 다음 날 아침 <see cref="MorningReport.Raid"/>가 밝힌다. Night 단계에서만 있다.
    /// </summary>
    public sealed class NightReport
    {
        /// <summary>방금 끝난 날.</summary>
        public int Day { get; }
        public OutcomeGrade Grade { get; }
        public IReadOnlyList<CombatRoundView> Rounds { get; }

        public NightReport(int day, OutcomeGrade grade, IReadOnlyList<CombatRoundView> rounds)
        {
            Day = day;
            Grade = grade;
            Rounds = rounds;
        }
    }
}
