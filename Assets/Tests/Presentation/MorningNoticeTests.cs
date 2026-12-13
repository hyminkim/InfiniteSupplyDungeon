using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.MobileUI;
using InfiniteSupplyDungeon.Session;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 아침 팝업 문구(순수 C#): 던전 공략·기한, 게임 오버 사유, D-day 표기.
    public class MorningNoticeTests
    {
        static MorningReport Morning(bool cleared, int daysLeft, DefeatReason defeat = DefeatReason.None) =>
            new MorningReport(2, OutcomeGrade.Success, new RaidReport(false, new ItemAmount[0], 0, false),
                new RumourView[0], new RumourView[0], 0, null, cleared, 1, daysLeft, defeat);

        [Test]
        public void DaysLeftText_UsesDDayAtZero()
        {
            Assert.AreEqual("D-Day", MorningNotice.DaysLeftText(0));
            Assert.AreEqual("D-1", MorningNotice.DaysLeftText(1));
            Assert.AreEqual("D-6", MorningNotice.DaysLeftText(6));
            Assert.AreEqual("던전 3", MorningNotice.DungeonLabel(3));
        }

        static string Name(ItemId id) => id == ItemId.IronSword ? "철검" : id == ItemId.LeatherArmor ? "가죽 갑옷" : id == ItemId.IronOre ? "철광석" : id.ToString();

        [Test]
        public void DeadlineWarning_OnlyWhenRampageIsTwoDaysOrLess()
        {
            Assert.IsNull(MorningNotice.DeadlineWarning(5, 0.5f));
            Assert.IsNull(MorningNotice.DeadlineWarning(2, 0.5f)); // 폭주까지 3일
            Assert.AreEqual("던전 폭주까지 2일, 던전 체력 40%", MorningNotice.DeadlineWarning(1, 0.4f));
            Assert.AreEqual("던전 폭주까지 1일, 던전 체력 73%", MorningNotice.DeadlineWarning(0, 0.73f));
        }

        [Test]
        public void NightResultLine_GradeAndBrokenGear()
        {
            Assert.AreEqual("어젯밤 원정 성공", MorningNotice.NightResultLine(Morning(false, 5), Name));
            var fail = new MorningReport(2, OutcomeGrade.Fail, new RaidReport(false, new ItemAmount[0], 0, false), new RumourView[0], new RumourView[0],
                0, null, false, 1, 5, DefeatReason.None, 3, 2);
            Assert.AreEqual("어젯밤 원정 실패, 철검 3개·가죽 갑옷 2개 파손", MorningNotice.NightResultLine(fail, Name));
            var great = new MorningReport(2, OutcomeGrade.GreatSuccess, new RaidReport(false, new ItemAmount[0], 0, false), new RumourView[0], new RumourView[0],
                0, null, false, 1, 5, DefeatReason.None, 0, 1);
            Assert.AreEqual("어젯밤 원정 대성공, 가죽 갑옷 1개 파손", MorningNotice.NightResultLine(great, Name));
            Assert.IsNull(MorningNotice.NightResultLine(null, Name));
        }

        [Test]
        public void RaidLine_ListsLossesAndRepairPaid()
        {
            Assert.IsNull(MorningNotice.RaidLine(new RaidReport(false, new ItemAmount[0], 0, false), Name));
            var raid = new RaidReport(true, new[] { new ItemAmount(ItemId.IronOre, 3), new ItemAmount(ItemId.IronSword, 1) }, 4, true, 400);
            Assert.AreEqual("습격으로 철광석 3개·철검 1개 잃음, 수리비 400 G 지불", MorningNotice.RaidLine(raid, Name));
            Assert.AreEqual("습격을 받았지만 잃은 물건은 없음", MorningNotice.RaidLine(new RaidReport(true, new ItemAmount[0], 0, false), Name));
        }

        [Test]
        public void ChangeText_UsesBrightRedUpAndBrightBlueDown()
        {
            Assert.AreEqual(("▲5", UiColors.PriceUp), MorningNotice.ChangeText(5));
            Assert.AreEqual(("▼3", UiColors.PriceDown), MorningNotice.ChangeText(-3));
            Assert.AreEqual(("-", UiType.LabelColor.dark), MorningNotice.ChangeText(0));
        }

        [Test]
        public void RampageDays_CountsTodayAndNeverDropsBelowOne()
        {
            Assert.AreEqual(1, MorningNotice.RampageDays(0));
            Assert.AreEqual(7, MorningNotice.RampageDays(6));
            Assert.AreEqual(1, MorningNotice.RampageDays(-3));
        }

        [Test]
        public void GameOverScreen_TitleAndCauseFollowTheReason()
        {
            Assert.AreEqual("패배", GameOverScreen.TitleOf(DefeatReason.RepairUnpaid));
            Assert.AreEqual("멸망", GameOverScreen.TitleOf(DefeatReason.TownDestroyed));
            Assert.AreEqual("수리비 1,000 G를 내지 못했습니다", GameOverScreen.CauseOf(DefeatReason.RepairUnpaid, 1000));
            StringAssert.Contains("폭주", GameOverScreen.CauseOf(DefeatReason.TownDestroyed, 1000));
            Assert.AreEqual("", GameOverScreen.CauseOf(DefeatReason.None, 1000));
        }

        [Test]
        public void SupplyCard_LowThresholdIsThirtyPercent()
        {
            Assert.IsTrue(AdventurerSupplyCard.IsLow(0.29f));
            Assert.IsFalse(AdventurerSupplyCard.IsLow(0.30f));
            Assert.AreEqual("82%", AdventurerSupplyCard.PercentText(0.82f));
            Assert.AreEqual("100%", AdventurerSupplyCard.PercentText(1.4f));
        }

        [Test]
        public void TopBar_RampageDaysIncludesToday()
        {
            Assert.AreEqual(7, TopStatusBar.RampageDays(new DungeonView(1f, 6, 1, 7, 1)));
            Assert.AreEqual(1, TopStatusBar.RampageDays(new DungeonView(1f, 0, 1, 7, 7)));
        }

        [Test]
        public void UiText_GoldSpacedAndRepairWarning()
        {
            Assert.AreEqual("2,000 G", UiText.GoldSpaced(2000));
            Assert.AreEqual("0 G", UiText.SignedGold(0));
            Assert.AreEqual("+5 G", UiText.SignedGold(5));
            Assert.AreEqual("−5 G", UiText.SignedGold(-5));
            Assert.AreEqual("", UiText.RepairWarningLine(1000, 1000));
            StringAssert.Contains(UiText.RepairWarningText, UiText.RepairWarningLine(999, 1000));
        }

        [Test]
        public void GameOverError_HasKoreanText()
        {
            Assert.AreEqual("게임이 끝났습니다", UiText.ErrorText(DomainError.GameOver));
        }
    }
}
