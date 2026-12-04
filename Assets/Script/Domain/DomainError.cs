using System;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 명령이 거절되는 이유(도메인_모델.md §0). 각 명령의 CanXxx가 이 값을 돌려주고, Xxx는 같은 조건에서
    /// 예외를 던진다 — Session 계층이 try/catch 없이 사유를 UI에 전할 수 있게 하려는 것이다.
    /// </summary>
    public enum DomainError
    {
        None = 0,
        /// <summary>지금 단계(Trading/Settlement)에서 허용되지 않는 명령. Session이 판정한다.</summary>
        WrongStage,
        NotEnoughGold,
        /// <summary>오늘 시장에 나온 원재료의 잔여 물량을 넘는다. Session이 판정한다.</summary>
        MarketSupplyExceeded,
        NotAMaterial,
        NotAProduct,
        CounterFull,
        NotEnoughStock,
        /// <summary>창고 과적이 이미 있거나 이 동작으로 생긴다.</summary>
        WouldOverflow,
        /// <summary>창고 과적이 해소되지 않아 진행할 수 없다(영업 개시/하루 종료). Session이 판정한다.</summary>
        OverflowNotCleared,
        NothingToRepair,
        AlreadyScheduled,
        /// <summary>수량·비용이 0 이하이거나 단가가 1 미만.</summary>
        InvalidQuantity,
        /// <summary>작업장 빈 자리가 모자라 재료를 더 투입할 수 없다.</summary>
        WorkshopFull,
        /// <summary>R&amp;D에 쓸 마석이 창고에 모자란다.</summary>
        NotEnoughManaStone,
        /// <summary>선행 연구가 끝나지 않았다(예: 선물 거래 해금 전의 배율 확장).</summary>
        ResearchLocked,
        /// <summary>이미 끝낸 단발 연구다.</summary>
        ResearchCompleted,
        /// <summary>반복 연구가 최대 레벨(오버플로우 방지 상한)에 닿았다.</summary>
        ResearchMaxLevel,
        /// <summary>선물 거래가 아직 해금되지 않았다(RND-007 미완료).</summary>
        FuturesLocked,
        /// <summary>이 계약 종류로 거래할 수 없는 품목이다(레버리지는 마석 제외 원재료 4종, 리버스는 완제품 4종만).</summary>
        FuturesInvalidItem,
        /// <summary>배율이 선택 가능 범위(기본 배율 ~ 현재 최대 배율)를 벗어났다.</summary>
        FuturesLeverageOutOfRange,
        /// <summary>만기 일수가 선택 가능 범위를 벗어났다.</summary>
        FuturesTermOutOfRange,
        /// <summary>같은 품목에 진행 중인 계약이 이미 있다.</summary>
        FuturesDuplicateItem,
        /// <summary>수량이 현금 한도 또는 상단 한도(Q_max)를 넘는다.</summary>
        FuturesExceedsLimit,
        /// <summary>레버리지 상단 물량 부족 선택이 끝나지 않아 영업 준비 명령을 쓸 수 없다.</summary>
        FuturesChoicePending,
        /// <summary>그런 번호의 계약이 없다.</summary>
        FuturesNoSuchContract,
        /// <summary>선택을 기다리는 계약이 아니다.</summary>
        FuturesNotAwaitingChoice,
        /// <summary>게임이 끝났다(마을 멸망 또는 수리비 패배). 모든 명령이 가장 먼저 이 값으로 거절된다.</summary>
        GameOver,
    }

    /// <summary>CanXxx가 돌려준 <see cref="DomainError"/>를 Xxx의 예외로 바꾼다.</summary>
    public static class DomainErrors
    {
        /// <summary>None이면 아무것도 하지 않는다. 수량 오류는 ArgumentOutOfRange, 나머지는 InvalidOperation.</summary>
        public static void ThrowIfError(DomainError error, string command)
        {
            if (error == DomainError.None) return;
            if (error == DomainError.InvalidQuantity)
                throw new ArgumentOutOfRangeException(command, $"{command}: 수량/금액이 올바르지 않다.");
            throw new InvalidOperationException($"{command}: {error}");
        }
    }
}
