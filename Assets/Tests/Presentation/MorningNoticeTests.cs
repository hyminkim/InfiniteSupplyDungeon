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

        [Test]
        public void DungeonBody_ClearedSaysNewDungeonOpened()
        {
            StringAssert.Contains("던전 공략 완료! 새 던전이 열렸습니다.", MorningNotice.DungeonBody(Morning(true, 6)));
        }

        [Test]
        public void DungeonBody_ShowsTheDeadlineOnlyWhenItIsClose()
        {
            Assert.IsNull(MorningNotice.DungeonBody(Morning(false, 5)));
            StringAssert.Contains("던전 폭주까지 3일", MorningNotice.DungeonBody(Morning(false, 2)));
            StringAssert.Contains("던전 폭주까지 1일", MorningNotice.DungeonBody(Morning(false, 0)));
            Assert.IsNull(MorningNotice.DungeonBody(null));
        }

        [Test]
        public void DungeonBody_IsSkippedOnGameOver()
        {
            Assert.IsNull(MorningNotice.DungeonBody(Morning(false, 0, DefeatReason.TownDestroyed)));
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
