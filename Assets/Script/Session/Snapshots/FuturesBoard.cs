using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 선물 거래 화면의 품목 한 줄(선물 거래 §4.4). 값은 모두 "지금 초안" 기준이다: 배율·만기·수량은 초안이고, 계약가는 오늘 시세,
    /// 증거금·수수료·계약금액은 그 초안으로 계약할 때 드는 돈이다. 상단 쪽 숫자(금고·예치·적립)는 어디에도 없고 <see cref="QMax"/>(최대 수량)만 보인다.
    /// </summary>
    public readonly struct FuturesRow
    {
        public ItemId Item { get; }
        /// <summary>원재료는 Leverage(선매입), 완제품은 Reverse(선매도).</summary>
        public FuturesType Type { get; }
        /// <summary>F — 오늘 시세(계약가).</summary>
        public int ContractPrice { get; }
        public int Leverage10 { get; }
        public int Term { get; }
        /// <summary>초안 수량(이미 QMax로 붙잡혀 있다).</summary>
        public int Quantity { get; }
        /// <summary>지금 이 배율·만기로 맺을 수 있는 최대 수량.</summary>
        public int QMax { get; }
        /// <summary>초안의 증거금. 수량 0이면 0.</summary>
        public long Margin { get; }
        public long Fee { get; }
        /// <summary>F × Q.</summary>
        public long ContractAmount { get; }
        /// <summary>이 품목에 진행 중인 계약이 이미 있다(품목당 1건).</summary>
        public bool HasActiveContract { get; }
        /// <summary>[계약] 버튼을 지금 누를 수 있는가(<c>CanOpenFutures == None</c>).</summary>
        public bool CanConfirm { get; }
        /// <summary>눌러지지 않는 사유. 가능하면 <see cref="DomainError.None"/>.</summary>
        public DomainError Reason { get; }

        public FuturesRow(ItemId item, FuturesType type, int contractPrice, int leverage10, int term, int quantity, int qMax,
            long margin, long fee, long contractAmount, bool hasActiveContract, bool canConfirm, DomainError reason)
        {
            Item = item;
            Type = type;
            ContractPrice = contractPrice;
            Leverage10 = leverage10;
            Term = term;
            Quantity = quantity;
            QMax = qMax;
            Margin = margin;
            Fee = fee;
            ContractAmount = contractAmount;
            HasActiveContract = hasActiveContract;
            CanConfirm = canConfirm;
            Reason = reason;
        }
    }

    /// <summary>
    /// 선물 거래 보드: 해금 여부, 선택 가능한 배율·만기 범위, 8품목 줄(원재료 4종 Leverage → 완제품 4종 Reverse).
    /// 해금 전이면 <see cref="IsUnlocked"/>가 false이고 <see cref="MaxLeverage10"/>은 0이다.
    /// </summary>
    public sealed class FuturesBoard
    {
        public bool IsUnlocked { get; }
        public int MinLeverage10 { get; }
        public int MaxLeverage10 { get; }
        public int MinTerm { get; }
        public int MaxTerm { get; }
        public IReadOnlyList<FuturesRow> Rows { get; }

        public FuturesBoard(bool isUnlocked, int minLeverage10, int maxLeverage10, int minTerm, int maxTerm, IReadOnlyList<FuturesRow> rows)
        {
            IsUnlocked = isUnlocked;
            MinLeverage10 = minLeverage10;
            MaxLeverage10 = maxLeverage10;
            MinTerm = minTerm;
            MaxTerm = maxTerm;
            Rows = rows;
        }

        public FuturesRow RowOf(ItemId item)
        {
            foreach (var row in Rows)
                if (row.Item == item) return row;
            throw new System.ArgumentException("선물 거래 품목이 아니다: " + item, nameof(item));
        }
    }
}
