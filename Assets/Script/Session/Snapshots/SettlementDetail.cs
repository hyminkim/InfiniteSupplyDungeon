using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>평가 손익 한 줄(결산 1쪽): 오늘 판 품목의 판매가·평단가·이익. 선매도 만기 인도도 한 줄(<see cref="IsFuturesSale"/>, 판매가 = 계약 단가).</summary>
    public readonly struct SaleProfitRow
    {
        public ItemId Product { get; }
        public int Quantity { get; }
        /// <summary>개당 판매가(일반 판매 = 오늘 시세, 선매도 = 계약 단가).</summary>
        public int UnitPrice { get; }
        public long Revenue { get; }
        /// <summary>판매 시점의 평단가(오늘 가공품이 창고에 들어오기 전 값).</summary>
        public int AverageCost { get; }
        /// <summary>이익 = 매출 − round(평단가 × 수량).</summary>
        public long Profit { get; }
        public bool IsFuturesSale { get; }

        public SaleProfitRow(ItemId product, int quantity, int unitPrice, long revenue, int averageCost, long profit, bool isFuturesSale)
        {
            Product = product;
            Quantity = quantity;
            UnitPrice = unitPrice;
            Revenue = revenue;
            AverageCost = averageCost;
            Profit = profit;
            IsFuturesSale = isFuturesSale;
        }
    }

    /// <summary>공방 가공 결과 한 줄(결산 2쪽): 만든 물건 · 투입 재료 · 개당 원가(= 재료 평단가 × 투입 ÷ 산출).</summary>
    public readonly struct CraftedDetailRow
    {
        public ItemId Product { get; }
        public int Quantity { get; }
        public ItemId Material { get; }
        public int MaterialQuantity { get; }
        public int UnitCost { get; }

        public CraftedDetailRow(ItemId product, int quantity, ItemId material, int materialQuantity, int unitCost)
        {
            Product = product;
            Quantity = quantity;
            Material = material;
            MaterialQuantity = materialQuantity;
            UnitCost = unitCost;
        }
    }

    /// <summary>오늘 맺은 계약(결산 3쪽 '체결 계약'): 만기일, 낸 증거금, 낸 수수료.</summary>
    public readonly struct FuturesOpenedRow
    {
        public int ContractId { get; }
        public FuturesType Type { get; }
        public ItemId Item { get; }
        public int MaturityDay { get; }
        public long Margin { get; }
        public long Fee { get; }
        /// <summary>실제로 나간 돈(음수) = −(증거금 + 수수료).</summary>
        public long MoneyMoved => -(Margin + Fee);

        public FuturesOpenedRow(int contractId, FuturesType type, ItemId item, int maturityDay, long margin, long fee)
        {
            ContractId = contractId;
            Type = type;
            Item = item;
            MaturityDay = maturityDay;
            Margin = margin;
            Fee = fee;
        }
    }

    /// <summary>
    /// 오늘 만료 처리된 계약 한 줄(결산 3쪽 '만료 계약'). 오늘 아침의 선매입 만기 + 오늘의 선택 결과 + 영업 개시 때의 선매도 만기.
    /// 몰수된 증거금은 이미 낸 돈이라 <see cref="MoneyMoved"/>에 넣지 않는다.
    /// </summary>
    public readonly struct FuturesExpiredRow
    {
        public int ContractId { get; }
        public FuturesType Type { get; }
        public ItemId Item { get; }
        public FuturesOutcome Outcome { get; }
        public int QuantityDelivered { get; }
        /// <summary>계약 수량 Q.</summary>
        public int Required { get; }
        /// <summary>만기 때 가지고 있던(또는 모인) 수량. 불성립 사유 줄 "n개 필요, 보유 m개"에 쓴다.</summary>
        public int Held { get; }
        public long GoldPaid { get; }
        public long GoldReceived { get; }
        public long MarginReturned { get; }
        public long MarginForfeited { get; }
        /// <summary>실제로 오간 돈(부호 포함) = 받은 돈 + 반환 증거금 − 낸 돈.</summary>
        public long MoneyMoved => GoldReceived + MarginReturned - GoldPaid;

        public FuturesExpiredRow(int contractId, FuturesType type, ItemId item, FuturesOutcome outcome, int quantityDelivered, int required, int held,
            long goldPaid, long goldReceived, long marginReturned, long marginForfeited)
        {
            ContractId = contractId;
            Type = type;
            Item = item;
            Outcome = outcome;
            QuantityDelivered = quantityDelivered;
            Required = required;
            Held = held;
            GoldPaid = goldPaid;
            GoldReceived = goldReceived;
            MarginReturned = marginReturned;
            MarginForfeited = marginForfeited;
        }
    }

    /// <summary>결산 1~3쪽이 추가로 쓰는 값 묶음(<see cref="SettlementReport"/>가 풀어서 내보낸다).</summary>
    public sealed class SettlementExtras
    {
        public static readonly SettlementExtras Empty = new SettlementExtras(0, 0, new SaleProfitRow[0], new CraftedDetailRow[0], 0, 0,
            new FuturesOpenedRow[0], new FuturesExpiredRow[0]);

        public long DayStartGold { get; }
        public long RaidRepairPaid { get; }
        public IReadOnlyList<SaleProfitRow> SaleProfits { get; }
        public IReadOnlyList<CraftedDetailRow> CraftedDetails { get; }
        public int WorkshopUsed { get; }
        public int WorkshopCapacity { get; }
        public IReadOnlyList<FuturesOpenedRow> FuturesOpened { get; }
        public IReadOnlyList<FuturesExpiredRow> FuturesExpired { get; }

        public SettlementExtras(long dayStartGold, long raidRepairPaid, IReadOnlyList<SaleProfitRow> saleProfits, IReadOnlyList<CraftedDetailRow> craftedDetails,
            int workshopUsed, int workshopCapacity, IReadOnlyList<FuturesOpenedRow> futuresOpened, IReadOnlyList<FuturesExpiredRow> futuresExpired)
        {
            DayStartGold = dayStartGold;
            RaidRepairPaid = raidRepairPaid;
            SaleProfits = saleProfits;
            CraftedDetails = craftedDetails;
            WorkshopUsed = workshopUsed;
            WorkshopCapacity = workshopCapacity;
            FuturesOpened = futuresOpened;
            FuturesExpired = futuresExpired;
        }
    }
}
