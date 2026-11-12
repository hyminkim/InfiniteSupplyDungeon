using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>만기 처리 한 줄(아침 알림·결산 영수증 공용). 금액은 플레이어 기준이다.</summary>
    public readonly struct FuturesSettlementView
    {
        public int ContractId { get; }
        public FuturesType Type { get; }
        public ItemId Item { get; }
        public FuturesOutcome Outcome { get; }
        /// <summary>실제로 받은(레버리지) 또는 넘긴(리버스) 수량.</summary>
        public int QuantityDelivered { get; }
        public long GoldPaid { get; }
        public long GoldReceived { get; }
        public long MarginReturned { get; }
        public long MarginForfeited { get; }

        public FuturesSettlementView(int contractId, FuturesType type, ItemId item, FuturesOutcome outcome, int quantityDelivered,
            long goldPaid, long goldReceived, long marginReturned, long marginForfeited)
        {
            ContractId = contractId;
            Type = type;
            Item = item;
            Outcome = outcome;
            QuantityDelivered = quantityDelivered;
            GoldPaid = goldPaid;
            GoldReceived = goldReceived;
            MarginReturned = marginReturned;
            MarginForfeited = marginForfeited;
        }
    }

    /// <summary>오늘 만기인 리버스 계약: 넘겨야 할 수량과 지금 가진 수량(창고 + 매대).</summary>
    public readonly struct FuturesReverseDue
    {
        public int ContractId { get; }
        public ItemId Item { get; }
        public int RequiredQuantity { get; }
        public int HeldQuantity { get; }
        public bool Enough => HeldQuantity >= RequiredQuantity;

        public FuturesReverseDue(int contractId, ItemId item, int requiredQuantity, int heldQuantity)
        {
            ContractId = contractId;
            Item = item;
            RequiredQuantity = requiredQuantity;
            HeldQuantity = heldQuantity;
        }
    }

    /// <summary>
    /// 레버리지 상단 물량 부족으로 플레이어의 선택을 기다리는 계약(선물 거래 §6-1). 상황 설명에 필요한 그 계약의 숫자만 담는다:
    /// 계약 수량 Q, 모인 수량 Q', 일부 인도 시 낼 돈과 몰수될 증거금, 지금 소지금.
    /// </summary>
    public readonly struct FuturesChoiceView
    {
        public int ContractId { get; }
        public ItemId Item { get; }
        public int Quantity { get; }
        /// <summary>Q' — 지금까지 모인 수량.</summary>
        public int CollectedQuantity { get; }
        /// <summary>일부 인도를 고르면 내야 할 돈(F × Q' − 증거금 충당분). Q'가 0이면 0.</summary>
        public long PartialPayment { get; }
        /// <summary>일부 인도를 고르면 몰수되는 증거금.</summary>
        public long MarginForfeitedIfPartial { get; }
        public long PlayerGold { get; }
        public bool CanPayPartial => PlayerGold >= PartialPayment;

        public FuturesChoiceView(int contractId, ItemId item, int quantity, int collectedQuantity, long partialPayment,
            long marginForfeitedIfPartial, long playerGold)
        {
            ContractId = contractId;
            Item = item;
            Quantity = quantity;
            CollectedQuantity = collectedQuantity;
            PartialPayment = partialPayment;
            MarginForfeitedIfPartial = marginForfeitedIfPartial;
            PlayerGold = playerGold;
        }
    }

    /// <summary>
    /// 아침 보고에 붙는 선물 알림: 오늘 아침 레버리지 만기 처리 결과(인도·취소·연장·선택 대기), 오늘 만기인 리버스 계약의 수량 현황,
    /// 선택 대기 중인 계약. 밤이 끝날 때 공개된다. 선택을 마친 뒤의 최신 상태는 <see cref="GameSession.FuturesPendingChoices"/>가 준다.
    /// </summary>
    public sealed class FuturesMorningNotice
    {
        public IReadOnlyList<FuturesSettlementView> Settlements { get; }
        public IReadOnlyList<FuturesReverseDue> ReverseDue { get; }
        public IReadOnlyList<FuturesChoiceView> PendingChoices { get; }
        public bool IsEmpty => Settlements.Count == 0 && ReverseDue.Count == 0 && PendingChoices.Count == 0;

        public FuturesMorningNotice(IReadOnlyList<FuturesSettlementView> settlements, IReadOnlyList<FuturesReverseDue> reverseDue,
            IReadOnlyList<FuturesChoiceView> pendingChoices)
        {
            Settlements = settlements;
            ReverseDue = reverseDue;
            PendingChoices = pendingChoices;
        }
    }

    /// <summary>
    /// 결산 영수증의 선물 줄(선물 거래 §4.4-8). 오늘 하루(아침 ③-1 레버리지 만기 + 선택, 영업 ⑦-0 리버스 만기, ⑥ 신규 계약)의 실현 손익이다.
    /// 증거금 납입·반환은 예치금의 이동이라 순수익에 넣지 않는다(<see cref="MarginDeposited"/>·<see cref="MarginReturned"/>는 참고용).
    /// 순수익에는 <see cref="Received"/>(리버스 대금), <see cref="GoodsCost"/>(레버리지로 받은 원재료의 값 F × 인도 수량),
    /// <see cref="MarginForfeited"/>(몰수), <see cref="Fee"/>(수수료)가 들어간다.
    /// </summary>
    public sealed class FuturesReceipt
    {
        public static readonly FuturesReceipt Empty = new FuturesReceipt(new FuturesSettlementView[0], 0, 0, 0, 0, 0, 0);

        /// <summary>오늘 끝난 계약의 만기 처리 줄(인도·취소만; 연장·선택 대기 알림은 뺀다).</summary>
        public IReadOnlyList<FuturesSettlementView> Lines { get; }
        /// <summary>리버스 대금 합(F × Q).</summary>
        public long Received { get; }
        /// <summary>레버리지로 인도받은 원재료의 값 합(계약가 × 인도 수량 = 낸 잔금 + 증거금 충당분).</summary>
        public long GoodsCost { get; }
        public long MarginReturned { get; }
        public long MarginForfeited { get; }
        /// <summary>오늘 신규 계약의 수수료 합.</summary>
        public long Fee { get; }
        /// <summary>오늘 신규 계약의 증거금 납입 합(참고용).</summary>
        public long MarginDeposited { get; }
        /// <summary>순수익에 더해진 값: Received − GoodsCost − MarginForfeited − Fee.</summary>
        public long NetEffect => Received - GoodsCost - MarginForfeited - Fee;

        public FuturesReceipt(IReadOnlyList<FuturesSettlementView> lines, long received, long goodsCost, long marginReturned,
            long marginForfeited, long fee, long marginDeposited)
        {
            Lines = lines;
            Received = received;
            GoodsCost = goodsCost;
            MarginReturned = marginReturned;
            MarginForfeited = marginForfeited;
            Fee = fee;
            MarginDeposited = marginDeposited;
        }
    }
}
