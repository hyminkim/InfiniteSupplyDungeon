using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>R&amp;D 연구 8종(R&amp;D 기획서 v1.0 §4.1). 선언 순서가 RND-001..008이다.</summary>
    public enum ResearchId
    {
        /// <summary>RND-001 창고 확장.</summary>
        Warehouse,
        /// <summary>RND-002 매장(매대) 확장.</summary>
        Counter,
        /// <summary>RND-003 공방 확장.</summary>
        Workshop,
        /// <summary>RND-004 무기 품질 개선.</summary>
        Weapon,
        /// <summary>RND-005 방어구 품질 개선.</summary>
        Armor,
        /// <summary>RND-006 포션 품질 개선.</summary>
        Potion,
        /// <summary>RND-007 선물 거래 해금(단발).</summary>
        FuturesUnlock,
        /// <summary>RND-008 선물 거래 배율 확장.</summary>
        FuturesLeverage,
    }

    /// <summary>연구소 화면의 3개 탭(R&amp;D 기획서 §3.1).</summary>
    public enum ResearchTab { Expansion, Quality, Contract }

    public static class ResearchIds
    {
        public const int Count = 8;

        /// <summary>RND-001..008 순서의 전종.</summary>
        public static readonly ResearchId[] All =
        {
            ResearchId.Warehouse, ResearchId.Counter, ResearchId.Workshop, ResearchId.Weapon,
            ResearchId.Armor, ResearchId.Potion, ResearchId.FuturesUnlock, ResearchId.FuturesLeverage,
        };

        /// <summary>"RND-001".."RND-008".</summary>
        public static string Code(ResearchId id) => "RND-" + ((int)id + 1).ToString("000");
    }
}
