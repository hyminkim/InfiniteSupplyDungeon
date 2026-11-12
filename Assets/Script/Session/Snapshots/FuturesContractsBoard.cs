using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 진행 중인 계약 한 건(정보 메뉴 "계약" 탭). 플레이어 쪽 숫자만 있다 — 상단이 얼마나 모았는지는 보이지 않는다.
    /// 레버리지는 <see cref="RequiredGold"/>(만기 잔금)과 <see cref="PlayerGold"/>를, 리버스는 <see cref="RequiredQuantity"/>(Q)와
    /// <see cref="HeldQuantity"/>(창고 + 매대)를 비교한다. 레버리지의 물량 조건은 상단 몫이라 <see cref="MeetsCondition"/>은 잔금만 본다.
    /// </summary>
    public readonly struct FuturesContractView
    {
        public int Id { get; }
        public FuturesType Type { get; }
        public ItemId Item { get; }
        public int Quantity { get; }
        public int ContractPrice { get; }
        public int TodayPrice { get; }
        public int Leverage10 { get; }
        public long Margin { get; }
        public int MaturityDay { get; }
        /// <summary>만기까지 남은 날(MaturityDay − 오늘). 연장 중이거나 선택 대기 중이면 0.</summary>
        public int DaysLeft { get; }
        /// <summary>Open / Extended / AwaitingChoice 중 하나.</summary>
        public FuturesStatus Status { get; }
        /// <summary>평가손익: 레버리지 (오늘 − 계약가) × Q, 리버스 (계약가 − 오늘) × Q.</summary>
        public long UnrealizedPnl { get; }
        /// <summary>레버리지 만기 잔금(F × Q − 증거금). 리버스는 0.</summary>
        public long RequiredGold { get; }
        public long PlayerGold { get; }
        /// <summary>리버스가 넘겨야 할 수량(Q). 레버리지는 0.</summary>
        public int RequiredQuantity { get; }
        /// <summary>리버스: 창고 + 매대의 보유 수량. 레버리지는 0.</summary>
        public int HeldQuantity { get; }
        public bool MeetsCondition { get; }

        public FuturesContractView(int id, FuturesType type, ItemId item, int quantity, int contractPrice, int todayPrice, int leverage10,
            long margin, int maturityDay, int daysLeft, FuturesStatus status, long unrealizedPnl, long requiredGold, long playerGold,
            int requiredQuantity, int heldQuantity, bool meetsCondition)
        {
            Id = id;
            Type = type;
            Item = item;
            Quantity = quantity;
            ContractPrice = contractPrice;
            TodayPrice = todayPrice;
            Leverage10 = leverage10;
            Margin = margin;
            MaturityDay = maturityDay;
            DaysLeft = daysLeft;
            Status = status;
            UnrealizedPnl = unrealizedPnl;
            RequiredGold = requiredGold;
            PlayerGold = playerGold;
            RequiredQuantity = requiredQuantity;
            HeldQuantity = heldQuantity;
            MeetsCondition = meetsCondition;
        }
    }

    /// <summary>계약 탭: 진행 중인 계약을 만기가 빠른 순(같으면 번호 순)으로.</summary>
    public sealed class FuturesContractsBoard
    {
        public bool IsUnlocked { get; }
        public IReadOnlyList<FuturesContractView> Entries { get; }

        public FuturesContractsBoard(bool isUnlocked, IReadOnlyList<FuturesContractView> entries)
        {
            IsUnlocked = isUnlocked;
            Entries = entries;
        }
    }
}
