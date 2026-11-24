using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 선물 거래 화면의 문구·서식을 만드는 순수 도우미(UnityEngine 없음). 화면 문구는 "레버리지·리버스" 대신 "선매입·선매도"를 쓴다.
    /// 품목 이름은 호출자가 ItemTable에서 찾아 <c>Func&lt;ItemId, string&gt;</c>(또는 문자열)로 넘긴다.
    /// </summary>
    public static class FuturesText
    {
        public const string BuyHeader = "선매입";
        public const string SellHeader = "선매도";
        public const string ConfirmTitle = "계약 확인";
        public const string SignText = "서명한다";
        public const string DeclineText = "그만둔다";
        public const string MorningTitle = "오늘 만기";
        public const string ChoiceTitle = "물량이 모자랍니다";
        public const string DeliverPartialText = "모인 만큼 받는다";
        public const string ExtendText = "만기를 연장한다";
        public const string EmptyContracts = "진행 중인 계약이 없습니다";

        public static string TypeLabel(FuturesType type) => type == FuturesType.Leverage ? "선매입" : "선매도";

        /// <summary>"철광석 선매입" / "철검 선매도".</summary>
        public static string Name(string itemName, FuturesType type) => itemName + " " + TypeLabel(type);

        /// <summary>배율 × 10 → "2.3배".</summary>
        public static string Leverage(int leverage10) => LeverageNumber(leverage10) + "배";

        /// <summary>배율 × 10 → "2.3" (입력 칸용).</summary>
        public static string LeverageNumber(int leverage10)
        {
            int v = Math.Max(0, leverage10);
            return (v / 10).ToString(CultureInfo.InvariantCulture) + "." + (v % 10).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"2.3", "2", "2.35배" 같은 글자를 배율 × 10으로(소수 둘째 자리는 반올림). 숫자가 아니면 false.</summary>
        public static bool TryParseLeverage(string raw, out int leverage10)
        {
            leverage10 = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim().TrimEnd('배', ' ');
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) return false;
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0 || value > 1000) return false;
            leverage10 = (int)Math.Round(value * 10.0, MidpointRounding.AwayFromZero);
            return true;
        }

        /// <summary>범위 밖이면 가까운 끝값으로.</summary>
        public static int ClampLeverage(int leverage10, int min, int max) => Math.Max(min, Math.Min(leverage10, Math.Max(min, max)));

        /// <summary>"D-3" / 오늘 만기는 "D-day".</summary>
        public static string DaysLeft(int days) => days <= 0 ? "D-day" : "D-" + days;

        // ── 계약 확인 팝업 ─────────────────────────────────────

        /// <summary>
        /// 계약 확인 본문: 상단 사람의 말투 대사 + 같은 숫자의 작은 요약 줄. 수수료 줄은 수수료가 0보다 클 때만 붙는다.
        /// <paramref name="today"/>는 계약일(만기일 = 오늘 + 만기 일수).
        /// </summary>
        public static string ConfirmBody(string itemName, FuturesType type, int quantity, int price, int term, long margin, long fee,
            long contractAmount, int leverage10, int today)
        {
            long remainder = contractAmount - margin;
            var sb = new StringBuilder();
            if (type == FuturesType.Leverage)
            {
                sb.Append("상단 행수가 장부를 펼칩니다.\n\n");
                sb.Append('"').Append(itemName).Append(' ').Append(quantity).Append("개를 개당 ").Append(UiText.Gold(price)).Append("에 잡아 두지요. ");
                sb.Append(term).Append("일 뒤 아침에 가져다드리겠습니다. ");
                sb.Append("계약금 ").Append(UiText.Gold(margin)).Append("는 지금 받고, 남은 ").Append(UiText.Gold(remainder)).Append("는 그날 아침에 준비해 두십시오. ");
                sb.Append("그때 돈이 모자라면, 아시겠지만 계약금은 돌려드릴 수 없습니다.\"");
            }
            else
            {
                sb.Append("상단 행수가 장부를 펼칩니다.\n\n");
                sb.Append('"').Append(itemName).Append(' ').Append(quantity).Append("개를 개당 ").Append(UiText.Gold(price)).Append("에 사 드리지요. ");
                sb.Append(term).Append("일 뒤 저녁 결산 때 받으러 오겠습니다. ");
                sb.Append("한 개라도 모자라면 거래는 없던 일로 하고, 맡기신 계약금 ").Append(UiText.Gold(margin)).Append("는 저희가 갖겠습니다. ");
                sb.Append("대신 약속만 지키시면 ").Append(UiText.Gold(contractAmount)).Append("에 계약금까지 얹어 드리지요.\"");
            }

            sb.Append("\n\n<size=80%><color=#B8A684>");
            sb.Append(Name(itemName, type)).Append(" · ").Append(Leverage(leverage10)).Append('\n');
            sb.Append("수량 ").Append(quantity).Append("개 · 계약가 ").Append(UiText.Gold(price))
              .Append(" · 만기 DAY ").Append(today + term).Append(" (").Append(term).Append("일 뒤)\n");
            sb.Append("증거금 ").Append(UiText.Gold(margin));
            if (type == FuturesType.Leverage) sb.Append(" · 잔금 ").Append(UiText.Gold(remainder));
            else sb.Append(" · 계약 금액 ").Append(UiText.Gold(contractAmount));
            if (fee > 0) sb.Append("\n수수료 ").Append(UiText.Gold(fee)).Append(" (돌려받지 못합니다)");
            sb.Append("</color></size>");
            return sb.ToString();
        }

        // ── 아침: 오늘 만기 ─────────────────────────────────────

        /// <summary>"오늘 만기"에 띄울 내용이 있는가(선택 대기는 따로 팝업이 뜨므로 여기서 세지 않는다).</summary>
        public static bool HasMorningContent(FuturesMorningNotice notice)
        {
            if (notice == null) return false;
            return notice.Settlements.Count > 0 || notice.ReverseDue.Count > 0;
        }

        public static string MorningBody(FuturesMorningNotice notice, Func<ItemId, string> nameOf)
        {
            var lines = new List<string>();
            foreach (var s in notice.Settlements) lines.Add(SettlementLine(s, nameOf));
            foreach (var due in notice.ReverseDue) lines.Add(ReverseDueLine(due, nameOf));
            return string.Join("\n\n", lines);
        }

        public static string SettlementLine(FuturesSettlementView s, Func<ItemId, string> nameOf)
        {
            string name = Name(nameOf(s.Item), s.Type);
            switch (s.Outcome)
            {
                case FuturesOutcome.Delivered:
                    if (s.Type == FuturesType.Leverage)
                        return "<b>" + name + "</b>\n" + nameOf(s.Item) + " " + s.QuantityDelivered + "개 인도 완료 (잔금 " + UiText.Gold(s.GoldPaid) + " 지급)";
                    return "<b>" + name + "</b>\n" + nameOf(s.Item) + " " + s.QuantityDelivered + "개 인도 완료 (대금 " + UiText.Gold(s.GoldReceived) + " 수령)";
                case FuturesOutcome.PartialDelivered:
                    return "<b>" + name + "</b>\n모인 " + nameOf(s.Item) + " " + s.QuantityDelivered + "개만 인도 (" + UiText.Gold(s.GoldPaid) + " 지급, 증거금 "
                        + UiText.Gold(s.MarginForfeited) + " 몰수)";
                case FuturesOutcome.CancelledNoCash:
                    return "<b>" + name + "</b>\n잔금이 모자라 계약 취소 (증거금 " + UiText.Gold(s.MarginForfeited) + " 몰수)";
                case FuturesOutcome.CancelledShortStock:
                    return "<b>" + name + "</b>\n" + (s.Type == FuturesType.Reverse ? "넘길 물건이 모자라 계약 불성립" : "물량이 모이지 않아 계약 취소")
                        + " (증거금 " + UiText.Gold(s.MarginForfeited) + " 몰수)";
                case FuturesOutcome.Extended:
                    return "<b>" + name + "</b>\n물량이 아직 모이지 않아 만기를 연장합니다";
                case FuturesOutcome.AwaitingChoice:
                    return "<b>" + name + "</b>\n상단 물량이 모자랍니다. 선택이 필요합니다";
                default:
                    return name;
            }
        }

        /// <summary>"오늘 결산 때 철검 10개 인도 예정 (보유 7개)" (+ 모자라면 경고).</summary>
        public static string ReverseDueLine(FuturesReverseDue due, Func<ItemId, string> nameOf)
        {
            string text = "오늘 결산 때 " + nameOf(due.Item) + " " + due.RequiredQuantity + "개 인도 예정 (보유 " + due.HeldQuantity + "개)";
            if (!due.Enough) text += "\n<color=#E05A4A>" + (due.RequiredQuantity - due.HeldQuantity) + "개가 모자랍니다. 채우지 못하면 증거금을 잃습니다.</color>";
            return text;
        }

        // ── 아침: 물량 부족 선택 ────────────────────────────────

        public static string ChoiceBody(FuturesChoiceView c, Func<ItemId, string> nameOf)
        {
            string item = nameOf(c.Item);
            var sb = new StringBuilder();
            sb.Append("상단 행수가 난처한 얼굴로 장부를 내밉니다.\n\n");
            sb.Append('"').Append(item).Append(' ').Append(c.Quantity).Append("개를 약속드렸는데, 지금까지 모인 것은 ")
              .Append(c.CollectedQuantity).Append("개뿐입니다. 어찌하시겠습니까?\"\n\n");

            sb.Append("<b>").Append(DeliverPartialText).Append("</b>\n");
            if (c.CollectedQuantity <= 0)
                sb.Append("모인 물건이 없어 계약이 취소되고, 증거금 ").Append(UiText.Gold(c.MarginForfeitedIfPartial)).Append("은 돌려받지 못합니다.");
            else
            {
                sb.Append(item).Append(' ').Append(c.CollectedQuantity).Append("개를 받고 ").Append(UiText.Gold(c.PartialPayment)).Append("을 냅니다.");
                if (c.MarginForfeitedIfPartial > 0) sb.Append(" 증거금 ").Append(UiText.Gold(c.MarginForfeitedIfPartial)).Append("은 몰수됩니다.");
                if (!c.CanPayPartial)
                    sb.Append("\n<color=#E05A4A>지금 소지금(").Append(UiText.Gold(c.PlayerGold)).Append(")으로는 모자라 계약이 취소됩니다.</color>");
            }

            sb.Append("\n\n<b>").Append(ExtendText).Append("</b>\n다 모일 때까지 기다립니다. 매일 아침 다시 확인하며, 그동안 증거금은 묶여 있습니다.");
            return sb.ToString();
        }

        // ── 정보 메뉴: 계약 목록 ────────────────────────────────

        /// <summary>"D-3" / "연장 중" / "선택 대기".</summary>
        public static string StatusLabel(FuturesContractView c)
        {
            switch (c.Status)
            {
                case FuturesStatus.Extended: return "연장 중";
                case FuturesStatus.AwaitingChoice: return "선택 대기";
                default: return DaysLeft(c.DaysLeft);
            }
        }

        public static string ContractTitle(FuturesContractView c, string itemName) =>
            Name(itemName, c.Type) + " " + c.Quantity + "개 · " + Leverage(c.Leverage10);

        public static string PriceLine(FuturesContractView c) =>
            "계약가 " + UiText.Gold(c.ContractPrice) + " → 오늘 " + UiText.Gold(c.TodayPrice);

        /// <summary>"평가 손익 +1,200G" / "−300G" / "0G".</summary>
        public static string PnlLine(long pnl) => "평가 손익 " + SignedGold(pnl);

        public static string SignedGold(long value)
        {
            if (value > 0) return "+" + UiText.Gold(value);
            if (value < 0) return "−" + UiText.Gold(-value);
            return UiText.Gold(0);
        }

        public static string RequirementLine(FuturesContractView c)
        {
            if (c.Type == FuturesType.Leverage)
                return "만기 잔금 " + UiText.Gold(c.RequiredGold) + " / 보유 " + UiText.Gold(c.PlayerGold);
            return "인도 필요 " + c.RequiredQuantity + "개 / 보유 " + c.HeldQuantity + "개";
        }

        // ── 결산 영수증 ─────────────────────────────────────────

        public const string ReceiptHeader = "선물 거래";
        public const string ReceivedLabel = "선매도 대금";
        public const string MarginReturnedLabel = "증거금 반환";
        public const string MarginForfeitedLabel = "증거금 몰수";
        public const string GoodsCostLabel = "선매입 인수 원가";
        public const string FeeLabel = "수수료";
    }
}
