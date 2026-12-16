using InfiniteSupplyDungeon.Presentation.MobileUI;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 튜토리얼 데이터가 기획과 어긋나지 않는지 본다. 순수 C#이라 씬이 필요 없다. 인덱스는 TutorialScript의 24칸 순서 그대로다.
    public class TutorialScriptTests
    {
        static TutorialStep At(int i) => TutorialScript.Steps[i];

        const TutorialSpeaker Adv = TutorialSpeaker.AdventurerGuildMaster;
        const TutorialSpeaker Mer = TutorialSpeaker.MerchantGuildMaster;

        [Test]
        public void HasTwentyFourSteps_IntroAndGoalsComeFirst()
        {
            Assert.AreEqual(24, TutorialScript.Count);
            Assert.AreEqual(Adv, At(0).Speaker);
            Assert.AreEqual(TutorialTarget.MorningIntro, At(0).Target);
            StringAssert.Contains("모험가 길드장", At(0).Text);
            StringAssert.Contains("상점 운영법", At(0).Text);
            Assert.AreEqual(Adv, At(1).Speaker);
            Assert.AreEqual(TutorialTarget.MorningIntro, At(1).Target);
            StringAssert.Contains("상인님의 목표는 세 가지예요.", At(1).Text);
            StringAssert.Contains("수리비를 내지 못하면 패배예요", At(1).Text);
            StringAssert.Contains("7일 안에 던전을 공략하기", At(1).Text);
        }

        [Test]
        public void TopBarThenMorningNews()
        {
            Assert.AreEqual(TutorialTarget.TopBar, At(2).Target);
            Assert.AreEqual(Adv, At(2).Speaker);
            Assert.IsNull(TutorialScript.TabOf(At(2).Target));
            Assert.AreEqual(TutorialTarget.MorningNews, At(3).Target);
            StringAssert.DoesNotContain("모험가 길드장이에요", At(3).Text);
        }

        [Test]
        public void InfoSteps_LiveOnTheInfoTab()
        {
            Assert.AreEqual(TutorialTarget.NavInfo, At(4).Target);
            Assert.AreEqual(ShopTab.Info, TutorialScript.TabOf(At(4).Target));
            Assert.AreEqual(TutorialAdvance.Next, At(4).Advance);
            StringAssert.Contains("던전 상태", At(4).Text);
            Assert.AreEqual(TutorialTarget.InfoQuotePanel, At(5).Target);
            Assert.AreEqual(TutorialTarget.InfoBoard, At(6).Target);
            Assert.AreEqual(TutorialTarget.InfoDungeon, At(7).Target);
            for (int i = 5; i <= 7; i++) Assert.AreEqual(ShopTab.Info, TutorialScript.TabOf(At(i).Target), $"{i}단계 탭");
            StringAssert.Contains("드래그", At(6).Text);
            StringAssert.Contains("보급률", At(7).Text);
        }

        [Test]
        public void TradeIntro_MentionsMagicStoneAndLab_AndLabStepIsGone()
        {
            Assert.AreEqual(TutorialTarget.TradeCardList, At(8).Target);
            StringAssert.Contains("마석", At(8).Text);
            StringAssert.Contains("연구소", At(8).Text);
            foreach (var step in TutorialScript.Steps)
            {
                Assert.AreNotEqual(TutorialTarget.LabCardList, step.Target);
                Assert.AreNotEqual(TutorialSpeaker.LabChief, step.Speaker);
            }
        }

        [Test]
        public void WarehouseAndLabTabNavigationStepsAreGone()
        {
            foreach (var step in TutorialScript.Steps)
            {
                StringAssert.DoesNotContain("'창고' 탭", step.Text);
                StringAssert.DoesNotContain("'연구소' 탭", step.Text);
                var tap = TutorialScript.TapTabOf(step.Target);
                Assert.IsFalse(tap == ShopTab.Warehouse || tap == ShopTab.Lab);
            }
        }

        [Test]
        public void SpeakersMatchTheDesignerTable()
        {
            var adventurer = new[] { 0, 1, 2, 3, 21, 22, 23 };
            for (int i = 0; i < TutorialScript.Count; i++)
            {
                var expected = System.Array.IndexOf(adventurer, i) >= 0 ? Adv : Mer;
                Assert.AreEqual(expected, At(i).Speaker, $"{i}단계 화자");
            }
        }

        [Test]
        public void EveryStepHasText()
        {
            foreach (var step in TutorialScript.Steps) Assert.IsFalse(string.IsNullOrWhiteSpace(step.Text));
        }

        [Test]
        public void TapTargetSteps_AreConfirms_AndOpenBusiness()
        {
            int taps = 0;
            for (int i = 0; i < TutorialScript.Count; i++)
                if (At(i).Advance == TutorialAdvance.TapTarget) taps++;
            Assert.AreEqual(3, taps);
            Assert.AreEqual(TutorialAdvance.TapTarget, At(12).Advance, "매입 확정");
            Assert.AreEqual(TutorialAdvance.TapTarget, At(16).Advance, "가공 확정");
            Assert.AreEqual(TutorialAdvance.TapTarget, At(19).Advance, "영업 개시");
        }

        [Test]
        public void ConfirmSteps_MoveToTheNextTabWhenDone()
        {
            Assert.AreEqual(TutorialTarget.TradeConfirm, At(12).Target);
            Assert.AreEqual(ShopTab.Workshop, TutorialScript.TapTabOf(At(12).Target));
            Assert.AreEqual(TutorialTarget.WorkshopConfirm, At(16).Target);
            Assert.AreEqual(ShopTab.Workshop, TutorialScript.TabOf(At(16).Target));
            Assert.AreEqual(ShopTab.Counter, TutorialScript.TapTabOf(At(16).Target));
            Assert.AreEqual(TutorialTarget.CounterOpen, At(19).Target);
            Assert.AreEqual(ShopTab.Counter, TutorialScript.TabOf(At(19).Target));
        }

        [Test]
        public void SliderTrySteps_OpenWholeCardList_AdvanceWithNext()
        {
            var expected = new[]
            {
                (10, TutorialTarget.TradeCardList, ShopTab.Trade),
                (15, TutorialTarget.WorkshopCardList, ShopTab.Workshop),
                (18, TutorialTarget.CounterCardList, ShopTab.Counter),
            };
            foreach (var (index, target, tab) in expected)
            {
                var step = At(index);
                Assert.AreEqual(target, step.Target, $"{index} 대상(카드 목록 전체)");
                Assert.AreEqual(TutorialAdvance.Next, step.Advance, $"{index}는 [다음]으로 넘긴다");
                Assert.AreEqual(Mer, step.Speaker, $"{index} 화자");
                Assert.AreEqual(tab, TutorialScript.TabOf(step.Target), $"{index} 탭");
                StringAssert.Contains("직접 슬라이더를 움직여", step.Text);
            }
        }

        [Test]
        public void SettlementAndNightSteps()
        {
            StringAssert.Contains("여러 쪽", At(20).Text);
            Assert.IsNull(TutorialScript.TabOf(At(20).Target));
            string text = At(22).Text;
            StringAssert.Contains("던전 체력을 0으로 만들면 대성공", text);
            StringAssert.Contains("모험가 체력이 먼저 떨어지면 실패", text);
            StringAssert.Contains("그 외", text);
        }

        [Test]
        public void LastStepEndsTheTutorial()
        {
            Assert.AreEqual(TutorialTarget.None, At(23).Target);
            Assert.AreEqual("이후로는 같은 흐름으로 반복돼요. 이제 튜토리얼은 끝이에요, 행운을 빌어요!", At(23).Text);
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
