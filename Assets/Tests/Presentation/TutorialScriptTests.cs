using InfiniteSupplyDungeon.Presentation.MobileUI;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 튜토리얼 데이터(기획서 §2.2 표)가 표와 어긋나지 않는지 본다. 순수 C#이라 씬이 필요 없다.
    public class TutorialScriptTests
    {
        // 기획서 단계 번호(1~18)의 0부터 인덱스. 맨 앞에 목표 안내(0단계)가 있고, 2 뒤에 게시판 안내 2b, 5 뒤에 슬라이더 5b, 9 뒤에 슬라이더 9b·가공 확정 9c가 더해졌다.
        // 창고·연구소 탭 이동 단계(11·12a·12b)는 빠졌다(-1). 진열 슬라이더 10b는 14(영업 개시) 바로 앞에 있다. offset = 그 단계 뒤 몇 번째 칸(b=1, c=2).
        static readonly int[] FirstIndex = { -1, 2, 3, 6, 7, 8, 10, 11, 12, 13, 16, -1, -1, 17, 19, 20, 21, 22, 23 };

        static TutorialStep Step(int designerStep, bool second = false) => StepAt(designerStep, second ? 1 : 0);

        static TutorialStep StepAt(int designerStep, int offset) => TutorialScript.Steps[FirstIndex[designerStep] + offset];

        // 10b: 영업 개시 바로 앞 칸
        static TutorialStep CounterSliderStep => TutorialScript.Steps[FirstIndex[14] - 1];

        [Test]
        public void BoardStepFollowsQuote_OnInfoTab_MentionsDrag()
        {
            Assert.AreEqual(TutorialTarget.InfoQuotePanel, Step(2).Target);
            Assert.AreEqual(TutorialTarget.InfoBoard, Step(2, true).Target);
            Assert.AreEqual(ShopTab.Info, TutorialScript.TabOf(Step(2, true).Target));
            StringAssert.Contains("드래그", Step(2, true).Text);
            StringAssert.Contains("여러 쪽", Step(15).Text);
        }

        [Test]
        public void TopBarAndDungeonSteps_UX023()
        {
            var top = TutorialScript.Steps[1];
            Assert.AreEqual(TutorialSpeaker.AdventurerGuildMaster, top.Speaker);
            Assert.AreEqual(TutorialTarget.TopBar, top.Target);
            Assert.IsNull(TutorialScript.TabOf(top.Target));
            var dungeon = TutorialScript.Steps[5];
            Assert.AreEqual(TutorialTarget.InfoBoard, TutorialScript.Steps[4].Target);
            Assert.AreEqual(TutorialTarget.InfoDungeon, dungeon.Target);
            Assert.AreEqual(TutorialSpeaker.MerchantGuildMaster, dungeon.Speaker);
            Assert.AreEqual(ShopTab.Info, TutorialScript.TabOf(dungeon.Target));
            Assert.AreEqual(TutorialTarget.NavInfo, TutorialScript.Steps[6].Target);
            StringAssert.Contains("보급률", dungeon.Text);
        }

        [Test]
        public void HasTwentyFourSteps_FirstStatesTheThreeGoals()
        {
            Assert.AreEqual(24, TutorialScript.Count);
            var first = TutorialScript.Steps[0];
            Assert.AreEqual(TutorialSpeaker.AdventurerGuildMaster, first.Speaker);
            Assert.AreEqual(TutorialTarget.MorningNews, first.Target);
            Assert.AreEqual(TutorialTarget.TopBar, TutorialScript.Steps[1].Target, "0단계 뒤에 상단 바 안내");
            Assert.AreEqual(TutorialTarget.MorningNews, TutorialScript.Steps[2].Target);
            StringAssert.Contains("상인님의 목표는 세 가지예요.", first.Text);
            StringAssert.Contains("못 내면 패배예요", first.Text);
            StringAssert.Contains("7일 안에 던전을 공략하지 못하면 던전이 폭주해요", first.Text);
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
            var adventurer = new[] { 1, 16, 17, 18 };
            for (int s = 1; s <= 18; s++)
            {
                if (FirstIndex[s] < 0) continue; // 빠진 단계
                var expected = System.Array.IndexOf(adventurer, s) >= 0 ? TutorialSpeaker.AdventurerGuildMaster
                    : s == 13 ? TutorialSpeaker.LabChief
                    : TutorialSpeaker.MerchantGuildMaster;
                Assert.AreEqual(expected, Step(s).Speaker, $"{s}단계 화자");
            }
            Assert.AreEqual(TutorialSpeaker.AdventurerGuildMaster, TutorialScript.Steps[0].Speaker, "0단계 목표 안내는 모험가 길드장");
        }

        [Test]
        public void EveryStepHasText()
        {
            foreach (var step in TutorialScript.Steps) Assert.IsFalse(string.IsNullOrWhiteSpace(step.Text));
        }

        [Test]
        public void TapTargetSteps_AreConfirms_AndOpenBusiness()
        {
            Assert.AreEqual(TutorialAdvance.TapTarget, Step(7).Advance, "7 매입 확정");
            Assert.AreEqual(TutorialAdvance.TapTarget, StepAt(9, 2).Advance, "9c 가공 확정");
            Assert.AreEqual(TutorialAdvance.TapTarget, Step(14).Advance);
            int taps = 0;
            foreach (var step in TutorialScript.Steps) if (step.Advance == TutorialAdvance.TapTarget) taps++;
            Assert.AreEqual(3, taps);
        }

        [Test]
        public void ConfirmSteps_MoveToTheNextTabWhenDone()
        {
            Assert.AreEqual(TutorialTarget.TradeConfirm, Step(7).Target);
            Assert.AreEqual(ShopTab.Workshop, TutorialScript.TapTabOf(Step(7).Target));
            Assert.AreEqual(TutorialTarget.WorkshopConfirm, StepAt(9, 2).Target);
            Assert.AreEqual(ShopTab.Workshop, TutorialScript.TabOf(StepAt(9, 2).Target));
            Assert.AreEqual(ShopTab.Counter, TutorialScript.TapTabOf(StepAt(9, 2).Target));
            Assert.AreEqual(TutorialSpeaker.MerchantGuildMaster, StepAt(9, 2).Speaker);
        }

        [Test]
        public void SliderTrySteps_OpenWholeCardList_AdvanceWithNext()
        {
            var expected = new[]
            {
                ("5b", Step(5, true), TutorialTarget.TradeCardList, ShopTab.Trade),
                ("9b", Step(9, true), TutorialTarget.WorkshopCardList, ShopTab.Workshop),
                ("10b", CounterSliderStep, TutorialTarget.CounterCardList, ShopTab.Counter),
            };
            foreach (var (name, step, target, tab) in expected)
            {
                Assert.AreEqual(target, step.Target, $"{name} 대상(카드 목록 전체)");
                Assert.AreEqual(TutorialAdvance.Next, step.Advance, $"{name}는 [다음]으로 넘긴다");
                Assert.AreEqual(TutorialSpeaker.MerchantGuildMaster, step.Speaker, $"{name} 화자");
                Assert.AreEqual(tab, TutorialScript.TabOf(step.Target), $"{name} 탭");
                StringAssert.Contains("직접 슬라이더를 움직여", step.Text);
            }
        }

        [Test]
        public void StepSeventeen_ExplainsTheThreeOutcomes()
        {
            string text = Step(17).Text;
            StringAssert.Contains("던전 체력을 0으로 만들면 대성공", text);
            StringAssert.Contains("모험가 체력이 먼저 떨어지면 실패", text);
            StringAssert.Contains("그 외", text);
        }

        [Test]
        public void TabsFollowTheTargets()
        {
            Assert.AreEqual(ShopTab.Info, TutorialScript.TabOf(Step(2).Target));
            Assert.AreEqual(ShopTab.Trade, TutorialScript.TabOf(Step(7).Target));
            Assert.AreEqual(ShopTab.Workshop, TutorialScript.TabOf(Step(8).Target));
            Assert.AreEqual(ShopTab.Counter, TutorialScript.TabOf(Step(10).Target));
            Assert.AreEqual(ShopTab.Counter, TutorialScript.TabOf(Step(14).Target));
            Assert.AreEqual(ShopTab.Lab, TutorialScript.TabOf(Step(13).Target));
            Assert.IsNull(TutorialScript.TabOf(Step(15).Target));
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
