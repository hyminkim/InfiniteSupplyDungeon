using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.MobileUI;
using InfiniteSupplyDungeon.Session;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 선물 거래 문구 도우미(순수 C#): 서식, 배율 입력 파싱, 확인 대사, 아침 알림, 계약 목록 줄.
    public class FuturesTextTests
    {
        static string NameOf(ItemId id) => id == ItemId.IronOre ? "철광석" : id == ItemId.IronSword ? "철검" : id.ToString();

        [Test]
        public void Names_UseBuyAndSellWords()
        {
            Assert.AreEqual("철광석 매입", FuturesText.Name("철광석", FuturesType.Leverage));
            Assert.AreEqual("철검 매도", FuturesText.Name("철검", FuturesType.Reverse));
        }

        [Test]
        public void Leverage_FormatsTenths()
        {
            Assert.AreEqual("2.3배", FuturesText.Leverage(23));
            Assert.AreEqual("2.0배", FuturesText.Leverage(20));
            Assert.AreEqual("2.3", FuturesText.LeverageNumber(23));
        }

        [TestCase("2.3", true, 23)]
        [TestCase("2", true, 20)]
        [TestCase(" 2.34배 ", true, 23)]
        [TestCase("2.35", true, 24)]
        [TestCase("abc", false, 0)]
        [TestCase("", false, 0)]
        public void TryParseLeverage(string raw, bool ok, int expected)
        {
            Assert.AreEqual(ok, FuturesText.TryParseLeverage(raw, out int value));
            if (ok) Assert.AreEqual(expected, value);
        }

        [Test]
        public void ClampLeverage_SnapsToNearestEnd()
        {
            Assert.AreEqual(20, FuturesText.ClampLeverage(5, 20, 30));
            Assert.AreEqual(30, FuturesText.ClampLeverage(99, 20, 30));
            Assert.AreEqual(25, FuturesText.ClampLeverage(25, 20, 30));
            Assert.AreEqual(20, FuturesText.ClampLeverage(25, 20, 20));
        }

        [Test]
        public void ConfirmBody_Leverage_HasDialogueAndSummary()
        {
            // 기획서 예: 150 G x 30개, 2.0배 -> 계약금 2,250 G, 남은 2,250 G, 3일 뒤
            string text = FuturesText.ConfirmBody("철광석", FuturesType.Leverage, 30, 150, 3, 2250, 0, 4500, 20, 5);
            StringAssert.Contains("상단 행수가 장부를 펼칩니다.", text);
            StringAssert.Contains("철광석 30개를 개당 150 G에 잡아 두지요. 3일 뒤 아침에 가져다드리겠습니다.", text);
            StringAssert.Contains("계약금 2,250 G는 지금 받고, 남은 2,250 G는 그날 아침에 준비해 두십시오.", text);
            StringAssert.Contains("계약금은 돌려드릴 수 없습니다", text);
            StringAssert.Contains("수량 30개 · 계약가 150 G · 만기 DAY 8 (3일 뒤)", text);
            StringAssert.Contains("증거금 2,250 G · 잔금 2,250 G", text);
            StringAssert.DoesNotContain("수수료", text);
        }

        [Test]
        public void ConfirmBody_Reverse_HasDialogueAndSummary()
        {
            string text = FuturesText.ConfirmBody("철검", FuturesType.Reverse, 10, 400, 3, 2000, 0, 4000, 20, 1);
            StringAssert.Contains("철검 10개를 개당 400 G에 사 드리지요. 3일 뒤 저녁 결산 때 받으러 오겠습니다.", text);
            StringAssert.Contains("계약금 2,000 G는 저희가 갖겠습니다", text);
            StringAssert.Contains("4,000 G에 계약금까지 얹어 드리지요", text);
            StringAssert.Contains("증거금 2,000 G · 계약 금액 4,000 G", text);
            StringAssert.DoesNotContain("잔금", text);
        }

        [Test]
        public void ConfirmBody_FeeLineOnlyWhenPositive()
        {
            string with = FuturesText.ConfirmBody("철광석", FuturesType.Leverage, 10, 100, 2, 500, 25, 1000, 20, 1);
            StringAssert.Contains("수수료 25 G", with);
            string without = FuturesText.ConfirmBody("철광석", FuturesType.Leverage, 10, 100, 2, 500, 0, 1000, 20, 1);
            StringAssert.DoesNotContain("수수료", without);
        }

        [Test]
        public void ReverseDueLine_ShowsHeldAndWarnsWhenShort()
        {
            var ok = new FuturesReverseDue(1, ItemId.IronSword, 10, 12);
            Assert.AreEqual("오늘 결산 때 철검 10개 인도 예정 (보유 12개)", FuturesText.ReverseDueLine(ok, NameOf));
            var short7 = new FuturesReverseDue(2, ItemId.IronSword, 10, 7);
            string text = FuturesText.ReverseDueLine(short7, NameOf);
            StringAssert.StartsWith("오늘 결산 때 철검 10개 인도 예정 (보유 7개)", text);
            StringAssert.Contains("3개가 모자랍니다", text);
        }

        [Test]
        public void MorningBody_ListsSettlementsThenReverseDue()
        {
            var settlements = new[]
            {
                new FuturesSettlementView(1, FuturesType.Leverage, ItemId.IronOre, FuturesOutcome.Delivered, 30, 2250, 0, 0, 0),
                new FuturesSettlementView(2, FuturesType.Leverage, ItemId.IronOre, FuturesOutcome.CancelledNoCash, 0, 0, 0, 0, 1500),
            };
            var due = new[] { new FuturesReverseDue(3, ItemId.IronSword, 10, 7) };
            var notice = new FuturesMorningNotice(settlements, due, new FuturesChoiceView[0]);
            Assert.IsTrue(FuturesText.HasMorningContent(notice));
            string text = FuturesText.MorningBody(notice, NameOf);
            StringAssert.Contains("철광석 30개 인도 완료 (잔금 2,250 G 지급)", text);
            StringAssert.Contains("잔금이 모자라 계약 취소 (증거금 1,500 G 몰수)", text);
            StringAssert.Contains("오늘 결산 때 철검 10개 인도 예정 (보유 7개)", text);
            Assert.IsFalse(FuturesText.HasMorningContent(new FuturesMorningNotice(new FuturesSettlementView[0], new FuturesReverseDue[0], new FuturesChoiceView[0])));
        }

        [Test]
        public void ChoiceBody_ExplainsCollectedPartialPaymentAndForfeit()
        {
            var view = new FuturesChoiceView(1, ItemId.IronOre, 30, 12, 900, 1350, 5000);
            string text = FuturesText.ChoiceBody(view, NameOf);
            StringAssert.Contains("철광석 30개", text);
            StringAssert.Contains("지금까지 모인 것은 12개뿐", text);
            StringAssert.Contains("철광석 12개를 받고 900 G을 냅니다", text);
            StringAssert.Contains("증거금 1,350 G은 몰수됩니다", text);
            StringAssert.Contains(FuturesText.DeliverPartialText, text);
            StringAssert.Contains(FuturesText.ExtendText, text);
            StringAssert.DoesNotContain("소지금", text);

            var poor = new FuturesChoiceView(1, ItemId.IronOre, 30, 12, 900, 1350, 100);
            StringAssert.Contains("소지금", FuturesText.ChoiceBody(poor, NameOf));
        }

        [Test]
        public void ContractLines()
        {
            var c = new FuturesContractView(1, FuturesType.Leverage, ItemId.IronOre, 30, 150, 170, 20, 2250, 8, 3, FuturesStatus.Open,
                600, 2250, 1000, 0, 0, false);
            Assert.AreEqual("D-3", FuturesText.StatusLabel(c));
            Assert.AreEqual("철광석 매입 30개 · 2.0배", FuturesText.ContractTitle(c, "철광석"));
            Assert.AreEqual("계약가 150 G → 오늘 170 G", FuturesText.PriceLine(c));
            Assert.AreEqual("평가 손익 +600 G", FuturesText.PnlLine(600));
            Assert.AreEqual("평가 손익 −300 G", FuturesText.PnlLine(-300));
            Assert.AreEqual("만기 잔금 2,250 G / 보유 1,000 G", FuturesText.RequirementLine(c));

            var r = new FuturesContractView(2, FuturesType.Reverse, ItemId.IronSword, 10, 400, 380, 20, 2000, 7, 0, FuturesStatus.Extended,
                200, 0, 0, 10, 7, false);
            Assert.AreEqual("연장 중", FuturesText.StatusLabel(r));
            Assert.AreEqual("인도 필요 10개 / 보유 7개", FuturesText.RequirementLine(r));
        }
    }
}
