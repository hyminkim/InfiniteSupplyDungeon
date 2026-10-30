using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>연구소의 연구 한 줄(R&amp;D 기획서 §3.2-2). 값은 연구별 단위가 다르다: 용량(칸·회) / ATK / DEF / Heal / 선물 최대 배율.</summary>
    public readonly struct ResearchRow
    {
        public ResearchId Id { get; }
        /// <summary>"RND-001".."RND-008".</summary>
        public string Code { get; }
        public ResearchTab Tab { get; }
        /// <summary>완료한 레벨(미연구 0; 단발 연구는 0/1).</summary>
        public int Level { get; }
        public bool IsRepeatable { get; }
        /// <summary>끝난 단발 연구(리스트 하단, [완료됨]).</summary>
        public bool IsCompleted { get; }
        /// <summary>다음 단계의 마석 비용. 완료된 단발 연구는 0.</summary>
        public int Cost { get; }
        /// <summary>지금 값.</summary>
        public double Current { get; }
        /// <summary>연구 후 값.</summary>
        public double Next { get; }
        /// <summary>선행 연구가 안 끝나 잠긴 상태("선행 연구: 선물 거래 해금 필요").</summary>
        public bool IsLocked { get; }
        /// <summary>[연구] 버튼을 지금 누를 수 있는가.</summary>
        public bool CanResearch { get; }
        /// <summary>눌러지지 않는 사유. 가능하면 <see cref="DomainError.None"/>.</summary>
        public DomainError Reason { get; }

        public ResearchRow(ResearchId id, string code, ResearchTab tab, int level, bool isRepeatable, bool isCompleted, int cost,
            double current, double next, bool isLocked, bool canResearch, DomainError reason)
        {
            Id = id;
            Code = code;
            Tab = tab;
            Level = level;
            IsRepeatable = isRepeatable;
            IsCompleted = isCompleted;
            Cost = cost;
            Current = current;
            Next = next;
            IsLocked = isLocked;
            CanResearch = canResearch;
            Reason = reason;
        }
    }

    /// <summary>연구소 보드: 보유 마석과 연구 8종(RND 순서). 모두 플레이어가 봐도 되는 값이다.</summary>
    public sealed class ResearchBoard
    {
        /// <summary>플레이어 창고의 마석 수.</summary>
        public int ManaStone { get; }
        public bool IsFuturesUnlocked { get; }
        /// <summary>선물 거래 최대 배율. 해금 전 0.</summary>
        public double FuturesMaxLeverage { get; }
        public IReadOnlyList<ResearchRow> Rows { get; }

        public ResearchBoard(int manaStone, bool isFuturesUnlocked, double futuresMaxLeverage, IReadOnlyList<ResearchRow> rows)
        {
            ManaStone = manaStone;
            IsFuturesUnlocked = isFuturesUnlocked;
            FuturesMaxLeverage = futuresMaxLeverage;
            Rows = rows;
        }

        public ResearchRow RowOf(ResearchId id) => Rows[(int)id];
    }
}
