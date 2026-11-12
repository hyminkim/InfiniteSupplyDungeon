using System;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 선물 거래 상태(선물 거래 시스템 §7.2): 계약 목록, 플레이어가 맡긴 증거금 합계, 상단의 레버리지 적립 원재료, 리버스 예치금,
    /// 리버스 인도품(당일 보류분), 소멸한 수수료 누계, 오늘의 만기 처리 기록. 값만 들고 있고 공식은 모른다 — 공식은 <see cref="FuturesModel"/>,
    /// 변경은 <see cref="EconomySimulation"/>이 규칙을 통과시킨 뒤 내부 메서드로만 한다(<see cref="GuildState"/>와 같은 분업).
    ///
    /// 통화 원장: 증거금은 만기 전까지 어느 주머니에도 없으므로 <see cref="MarginHeld"/>로 보관해 TotalGold에 합산한다.
    /// 예치금(<see cref="Escrow"/>)은 길드 금고 안의 예약액일 뿐이라 골드는 움직이지 않는다. 수수료만 시스템 밖으로 사라진다(<see cref="FeeTotal"/>).
    ///
    /// 만기 처리 기록은 아침 시작(Initialize, StartNextMorning)에서 비운다 — 오늘 아침의 레버리지 기록과
    /// 오늘 결산(⑦-0)의 리버스 기록이 다음 날 아침까지 남아 영수증이 읽을 수 있다.
    ///
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public sealed class FuturesBook
    {
        readonly List<FuturesContract> contracts = new List<FuturesContract>();
        readonly List<FuturesSettlement> settlements = new List<FuturesSettlement>();
        readonly int[] reserve = new int[ItemIds.Count];
        readonly int[] inbound = new int[ItemIds.Count];
        int nextId = 1;

        /// <summary>FuturesContracts — 맺은 모든 계약(끝난 것 포함, 계약 순).</summary>
        public IReadOnlyList<FuturesContract> Contracts => contracts;

        /// <summary>진행 중인 계약 증거금의 합(플레이어 주머니를 떠나 길드에도 가지 않은 돈).</summary>
        public long MarginHeld { get; private set; }

        /// <summary>GuildFuturesReserve — 상단이 레버리지 계약용으로 따로 모은 원재료(ItemId 인덱스, 원재료 칸만 값).</summary>
        public IReadOnlyList<int> Reserve => reserve;

        /// <summary>GuildFuturesEscrow — 리버스 대금으로 예치한 액수(길드 금고 안의 예약액).</summary>
        public long Escrow { get; private set; }

        /// <summary>GuildFuturesInbound — 리버스로 인도받아 ⑧까지 보류 중인 완제품(ItemId 인덱스, 완제품 칸만 값).</summary>
        public IReadOnlyList<int> Inbound => inbound;

        /// <summary>계약 수수료로 소멸한 누적 통화.</summary>
        public long FeeTotal { get; private set; }

        /// <summary>오늘 아침부터 지금까지의 만기 처리 기록.</summary>
        public IReadOnlyList<FuturesSettlement> Settlements => settlements;

        public int ReserveOf(ItemId raw) => reserve[(int)raw];
        public int InboundOf(ItemId product) => inbound[(int)product];

        /// <summary>진행 중인(Open/Extended/AwaitingChoice) 계약 중 이 품목의 것. 없으면 null.</summary>
        public FuturesContract ActiveOf(ItemId item)
        {
            foreach (var c in contracts)
                if (c.ItemId == item && c.IsActive) return c;
            return null;
        }

        /// <summary>플레이어의 선택을 기다리는 계약이 있는가.</summary>
        public bool HasAwaitingChoice
        {
            get
            {
                foreach (var c in contracts)
                    if (c.Status == FuturesStatus.AwaitingChoice) return true;
                return false;
            }
        }

        public FuturesContract Find(int id)
        {
            foreach (var c in contracts)
                if (c.Id == id) return c;
            return null;
        }

        // ── 내부 변경(EconomySimulation만) ────────────────────────

        internal int[] ReserveArray => reserve;
        internal int[] InboundArray => inbound;

        internal int NextId() => nextId++;

        internal void Add(FuturesContract contract)
        {
            if (contract == null) throw new ArgumentNullException(nameof(contract));
            contracts.Add(contract);
        }

        internal void AddMargin(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            MarginHeld += amount;
        }

        internal void ReleaseMargin(long amount)
        {
            if (amount < 0 || amount > MarginHeld) throw new ArgumentOutOfRangeException(nameof(amount), amount, $"보관 중 증거금 {MarginHeld}G.");
            MarginHeld -= amount;
        }

        internal void AddFee(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            FeeTotal += amount;
        }

        internal void AddEscrow(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Escrow += amount;
        }

        internal void ReleaseEscrow(long amount)
        {
            if (amount < 0 || amount > Escrow) throw new ArgumentOutOfRangeException(nameof(amount), amount, $"예치금 {Escrow}G.");
            Escrow -= amount;
        }

        internal void AddSettlement(FuturesSettlement settlement) => settlements.Add(settlement);

        internal void ClearSettlements() => settlements.Clear();
    }
}
