using InfiniteSupplyDungeon.Presentation.MobileUI;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 튜토리얼 데이터(기획서 §2.2 표)가 표와 어긋나지 않는지 본다. 순수 C#이라 씬이 필요 없다.
    public class TutorialScriptTests
    {
        // 기획서 단계 번호를 0부터의 인덱스로. 2 뒤에 게시판 안내 2b(second)가 더해졌고, 12는 12a·12b로 나뉜다.
        static TutorialStep Step(int designerStep, bool second = false)
        {
            int index = designerStep == 1 ? 0
                : designerStep == 2 ? (second ? 2 : 1)
                : designerStep <= 11 ? designerStep
                : designerStep == 12 ? (second ? 13 : 12)
                : designerStep + 1;
            return TutorialScript.Steps[index];
        }

        [Test]
        public void BoardStepFollowsQuote_OnInfoTab_MentionsDrag()
        {
            Assert.AreEqual(TutorialTarget.InfoQuotePanel, Step(2).Target);
            Assert.AreEqual(TutorialTarget.InfoBoard, Step(2, true).Target);
            Assert.AreEqual(ShopTab.Info, TutorialScript.TabOf(Step(2, true).Target));
            StringAssert.Contains("드래그", Step(2, true).Text);
            StringAssert.Contains("드래그", Step(15).Text);
        }

        [Test]
        public void HasTwentySteps_TwelveSplitIntoTwo()
        {
            Assert.AreEqual(20, TutorialScript.Count);
            Assert.AreEqual(TutorialTarget.WarehouseTable, Step(12).Target);
            Assert.AreEqual(TutorialTarget.NavLab, Step(12, true).Target);
        }

        [Test]
        public void SpeakersMatchTheDesignerTable()
        {
            var adventurer = new[] { 1, 16, 17, 18 };
            for (int s = 1; s <= 18; s++)
            {
                var expected = System.Array.IndexOf(adventurer, s) >= 0 ? TutorialSpeaker.AdventurerGuildMaster
                    : s == 13 ? TutorialSpeaker.LabChief
                    : TutorialSpeaker.MerchantGuildMaster;
                Assert.AreEqual(expected, Step(s).Speaker, $"{s}단계 화자");
            }
            Assert.AreEqual(TutorialSpeaker.MerchantGuildMaster, Step(12, true).Speaker, "12b도 상인 길드장");
        }

        [Test]
        public void EveryStepHasText()
        {
            foreach (var step in TutorialScript.Steps) Assert.IsFalse(string.IsNullOrWhiteSpace(step.Text));
        }

        [Test]
        public void TapTargetSteps_AreNavWarehouse_NavLab_AndOpenBusiness()
        {
            Assert.AreEqual(TutorialAdvance.TapTarget, Step(11).Advance);
            Assert.AreEqual(TutorialAdvance.TapTarget, Step(12, true).Advance);
            Assert.AreEqual(TutorialAdvance.TapTarget, Step(14).Advance);
            int taps = 0;
            foreach (var step in TutorialScript.Steps) if (step.Advance == TutorialAdvance.TapTarget) taps++;
            Assert.AreEqual(3, taps);
        }

        [Test]
        public void StepSeventeen_ExplainsTheThreeOutcomes()
        {
            string text = Step(17).Text;
            StringAssert.Contains("몬스터 체력이 먼저 떨어지면 대성공", text);
            StringAssert.Contains("모험가 체력이 먼저 떨어지면 실패", text);
            StringAssert.Contains("그 외", text);
        }

        [Test]
        public void TabsFollowTheTargets()
        {
            Assert.AreEqual(ShopTab.Info, TutorialScript.TabOf(Step(2).Target));
            Assert.AreEqual(ShopTab.Trade, TutorialScript.TabOf(Step(7).Target));
            Assert.AreEqual(ShopTab.Workshop, TutorialScript.TabOf(Step(8).Target));
            Assert.AreEqual(ShopTab.Counter, TutorialScript.TabOf(Step(11).Target));
            Assert.AreEqual(ShopTab.Counter, TutorialScript.TabOf(Step(14).Target));
            Assert.AreEqual(ShopTab.Lab, TutorialScript.TabOf(Step(13).Target));
            Assert.IsNull(TutorialScript.TabOf(Step(15).Target));
            Assert.AreEqual(ShopTab.Warehouse, TutorialScript.TapTabOf(Step(11).Target));
            Assert.AreEqual(ShopTab.Lab, TutorialScript.TapTabOf(Step(12, true).Target));
        }

        [Test]
        public void SpeakerNamesAndPortraitKeys()
        {
            Assert.AreEqual("모험가 길드장", TutorialText.SpeakerName(TutorialSpeaker.AdventurerGuildMaster));
            Assert.AreEqual("상인 길드장", TutorialText.SpeakerName(TutorialSpeaker.MerchantGuildMaster));
            Assert.AreEqual("연구소장", TutorialText.SpeakerName(TutorialSpeaker.LabChief));
            Assert.AreEqual("tutor_adventurer_guild", TutorialText.PortraitKey(TutorialSpeaker.AdventurerGuildMaster));
            Assert.AreEqual("tutor_merchant_guild", TutorialText.PortraitKey(TutorialSpeaker.MerchantGuildMaster));
            Assert.AreEqual("tutor_lab_chief", TutorialText.PortraitKey(TutorialSpeaker.LabChief));
        }
    }
}
