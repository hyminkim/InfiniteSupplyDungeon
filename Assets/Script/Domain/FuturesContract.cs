namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>선물 계약의 종류(선물 거래 시스템 §1). 화면 문구는 레버리지 = "선매입", 리버스 = "선매도".</summary>
    public enum FuturesType
    {
        /// <summary>원재료 선매입. 증거금만 먼저 내고 만기에 잔금을 내고 인도받는다.</summary>
        Leverage,
        /// <summary>완제품 선매도. 만기에 전량을 넘기면 대금을 받는다.</summary>
        Reverse,
    }

    /// <summary>계약 상태(§7.2). Open과 Extended, AwaitingChoice는 "진행 중", Settled와 Cancelled는 끝난 계약이다.</summary>
    public enum FuturesStatus
    {
        Open,
        /// <summary>레버리지 상단 물량 부족으로 플레이어가 만기를 연장했다. 매일 아침 ③ 직후 다시 검사한다.</summary>
        Extended,
        /// <summary>레버리지 상단 물량 부족 — 플레이어의 선택(일부 인도 / 연장)을 기다린다. 고르기 전에는 영업 준비 명령이 막힌다.</summary>
        AwaitingChoice,
        Settled,
        Cancelled,
    }

    /// <summary>레버리지 상단 물량 부족 시(§6-1) 플레이어의 선택.</summary>
    public enum FuturesShortfallChoice
    {
        /// <summary>모인 만큼만 인도한다. 증거금은 인도분 비율만 잔금에 충당되고 나머지는 몰수된다.</summary>
        DeliverPartial,
        /// <summary>만기를 연장한다. 다 모일 때까지 매일 아침 다시 검사한다.</summary>
        Extend,
    }

    /// <summary>만기 처리의 결과 종류.</summary>
    public enum FuturesOutcome
    {
        /// <summary>전량 인도(레버리지는 잔금을 내고 원재료 수령, 리버스는 대금과 증거금 수령).</summary>
        Delivered,
        /// <summary>레버리지에서 모인 만큼만 인도(§6-1 선택 ①).</summary>
        PartialDelivered,
        /// <summary>레버리지에서 물량은 모였으나 잔금을 못 내 취소 — 증거금 몰수.</summary>
        CancelledNoCash,
        /// <summary>재고 부족으로 취소 — 증거금 몰수(리버스 인도 불성립, 또는 모인 물량이 0인 부분 인도).</summary>
        CancelledShortStock,
        /// <summary>연장 중인데 아직 다 모이지 않아 계속 진행(또는 플레이어가 연장을 골랐다).</summary>
        Extended,
        /// <summary>레버리지 물량 부족 — 플레이어의 선택을 기다린다.</summary>
        AwaitingChoice,
    }

    /// <summary>
    /// 선물 계약 한 건(선물 거래 시스템 §7.2 FuturesContract). 계약 시점의 값(수량·계약가·증거금·배율)은 바뀌지 않고 <see cref="Status"/>만 만기 처리에서 바뀐다.
    /// 값만 들고 있으며 공식은 <see cref="FuturesModel"/>의 몫이다. 만들 수 있는 곳은 <see cref="EconomySimulation"/>(OpenFutures)뿐이다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class FuturesContract
    {
        public int Id { get; }
        public FuturesType Type { get; }
        public ItemId ItemId { get; }
        /// <summary>Q — 인도할 물량(개).</summary>
        public int Quantity { get; }
        /// <summary>F — 계약가(계약일 당일 시세).</summary>
        public int ContractPrice { get; }
        /// <summary>M — 증거금(계약 시 현금으로 냄).</summary>
        public long Margin { get; }
        /// <summary>계약 시 낸 수수료(소멸). 수수료율 0이면 0.</summary>
        public long Fee { get; }
        /// <summary>계약 당시 배율 × 10.</summary>
        public int Leverage10 { get; }
        public int StartDay { get; }
        public int MaturityDay { get; }
        public FuturesStatus Status { get; internal set; }

        internal FuturesContract(int id, FuturesType type, ItemId itemId, int quantity, int contractPrice, long margin, long fee,
            int leverage10, int startDay, int maturityDay)
        {
            Id = id;
            Type = type;
            ItemId = itemId;
            Quantity = quantity;
            ContractPrice = contractPrice;
            Margin = margin;
            Fee = fee;
            Leverage10 = leverage10;
            StartDay = startDay;
            MaturityDay = maturityDay;
            Status = FuturesStatus.Open;
        }

        /// <summary>F × Q — 계약 금액.</summary>
        public long Notional => (long)ContractPrice * Quantity;

        /// <summary>R — 레버리지 만기 잔금 = F × Q − M.</summary>
        public long Remainder => Notional - Margin;

        /// <summary>아직 끝나지 않은 계약(Open / Extended / AwaitingChoice).</summary>
        public bool IsActive => Status == FuturesStatus.Open || Status == FuturesStatus.Extended || Status == FuturesStatus.AwaitingChoice;
    }

    /// <summary>
    /// 만기 처리 기록 한 줄(영수증·아침 알림용). 금액은 플레이어 기준이다.
    /// 레버리지 전량 인도에서 증거금은 대금의 일부로 쓰이므로 반환도 몰수도 아니다(둘 다 0). 리버스 전량 인도는 대금과 증거금 반환을 따로 적는다.
    /// </summary>
    public readonly struct FuturesSettlement
    {
        public readonly int ContractId;
        public readonly FuturesType Type;
        public readonly ItemId ItemId;
        public readonly FuturesOutcome Outcome;
        /// <summary>플레이어가 실제로 받은(레버리지) 또는 넘긴(리버스) 물량.</summary>
        public readonly int QuantityDelivered;
        /// <summary>이 처리에서 플레이어가 낸 골드(레버리지 잔금 / 부분 인도 지불액).</summary>
        public readonly long GoldPaid;
        /// <summary>이 처리에서 플레이어가 받은 골드(리버스 대금 F × Q).</summary>
        public readonly long GoldReceived;
        public readonly long MarginReturned;
        public readonly long MarginForfeited;
        public readonly int Day;

        public FuturesSettlement(int contractId, FuturesType type, ItemId itemId, FuturesOutcome outcome, int quantityDelivered,
            long goldPaid, long goldReceived, long marginReturned, long marginForfeited, int day)
        {
            ContractId = contractId;
            Type = type;
            ItemId = itemId;
            Outcome = outcome;
            QuantityDelivered = quantityDelivered;
            GoldPaid = goldPaid;
            GoldReceived = goldReceived;
            MarginReturned = marginReturned;
            MarginForfeited = marginForfeited;
            Day = day;
        }
    }
}
