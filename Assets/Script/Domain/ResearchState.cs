using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// R&amp;D 연구 상태(R&amp;D 기획서 v1.0): 연구별 완료 레벨만 들고 있다. 비용·효과 공식은 모른다 — 그건 <see cref="ResearchModel"/>의 몫이고,
    /// 이 클래스는 <see cref="EconomySimulation"/>이 명령을 통과시킨 뒤 레벨을 올릴 때만 바뀐다(<see cref="GuildState"/>와 같은 분업).
    /// 단발 연구(<see cref="ResearchId.FuturesUnlock"/>)는 레벨 0/1이다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class ResearchState
    {
        /// <summary>산술 오버플로우 방지용 최대 레벨(기획서 §5-5).</summary>
        public const int MaxLevel = 999;

        readonly int[] levels = new int[ResearchIds.Count];

        public ResearchState()
        {
        }

        /// <summary>테스트·세이브 복원용. levels는 RND 순서이고 칸이 모자라면 나머지는 0이다.</summary>
        public ResearchState(int[] levels)
        {
            if (levels == null) throw new ArgumentNullException(nameof(levels));
            if (levels.Length > ResearchIds.Count) throw new ArgumentException("레벨 칸이 연구 수보다 많다.", nameof(levels));
            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] < 0 || levels[i] > MaxLevel) throw new ArgumentOutOfRangeException(nameof(levels));
                this.levels[i] = levels[i];
            }
        }

        /// <summary>완료한 레벨 L (미연구 0).</summary>
        public int LevelOf(ResearchId id) => levels[(int)id];

        /// <summary>선물 거래 해금 여부(RND-007 완료).</summary>
        public bool IsFuturesUnlocked => LevelOf(ResearchId.FuturesUnlock) >= 1;

#if UNITY_EDITOR
        /// <summary>에디터 전용(ISD/Dev 토글): 연구 레벨을 바로 정한다.</summary>
        public void DevSetLevel(ResearchId id, int level) => levels[(int)id] = Math.Max(0, Math.Min(MaxLevel, level));
#endif

        /// <summary>레벨을 1 올린다. 조건 검사는 호출자(<see cref="EconomySimulation"/>)가 이미 했다고 본다.</summary>
        internal void Advance(ResearchId id)
        {
            if (levels[(int)id] >= MaxLevel) throw new InvalidOperationException($"{id}은(는) 최대 레벨이다.");
            levels[(int)id]++;
        }
    }
}
