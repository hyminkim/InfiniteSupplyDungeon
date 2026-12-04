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
            StringAssert.Contains("던전 공략 기한: D-2", MorningNotice.DungeonBody(Morning(false, 2)));
            StringAssert.Contains("던전 공략 기한: D-Day", MorningNotice.DungeonBody(Morning(false, 0)));
            Assert.IsNull(MorningNotice.DungeonBody(null));
        }

        [Test]
        public void DungeonBody_IsSkippedOnGameOver()
        {
            Assert.IsNull(MorningNotice.DungeonBody(Morning(false, 0, DefeatReason.TownDestroyed)));
        }

        [Test]
        public void GameOverBody_FollowsTheReason()
        {
            StringAssert.Contains("마을이 멸망했습니다", MorningNotice.GameOverBody(DefeatReason.TownDestroyed));
            StringAssert.Contains("가게가 문을 닫았습니다", MorningNotice.GameOverBody(DefeatReason.RepairUnpaid));
            Assert.IsNull(MorningNotice.GameOverBody(DefeatReason.None));
            Assert.AreEqual("게임 오버", MorningNotice.GameOverTitle);
        }

        [Test]
        public void GameOverError_HasKoreanText()
        {
            Assert.AreEqual("게임이 끝났습니다", UiText.ErrorText(DomainError.GameOver));
        }
    }
}
