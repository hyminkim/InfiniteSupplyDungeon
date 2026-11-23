using System.Linq;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // 세션이 소문을 게시판에 올리는 방식: 환영 소문, 이름 치환, 사건 정보 비노출, 밤 동안 비공개.
    [TestFixture]
    public class GameSessionRumourTests
    {
        [Test]
        public void Day_one_board_shows_the_welcome_rumour_as_new_with_default_names()
        {
            var s = SessionTestFactory.NewEventRig().Session;

            var day = s.RumourBoard.Days.Single();
            Assert.AreEqual(1, day.Day);
            var rumour = day.Rumours.Single();
            Assert.AreEqual("RUM-000", rumour.Id);
            Assert.AreEqual("환영한다, 우리 상점 주인. 이름 없는 마을에 온 것을.", rumour.Text);
            Assert.IsTrue(rumour.IsNew);
            Assert.IsNull(s.Morning, "1일차에는 아침 보고가 없다(환영 소문은 게시판에만 있다)");
        }

        [Test]
        public void Placeholders_use_the_names_given_to_the_session()
        {
            var s = SessionTestFactory.NewEventRig(villageName: "한빛 마을", shopName: "모닥불").Session;
            Assert.AreEqual("환영한다, 모닥불 주인. 한빛 마을에 온 것을.", s.RumourBoard.Days[0].Rumours[0].Text);

            SessionTestFactory.FinishDay(s);
            Assert.AreEqual("한빛 마을의 광산에서 소란이 있다더라. 모닥불도 조심해라. 한빛 마을 만세. {알 수 없음}", s.Morning.Rumours.Single().Text,
                "알 수 없는 중괄호는 그대로 남는다");
        }

        [Test]
        public void Each_morning_shows_exactly_the_linked_rumour_of_the_event_that_fired()
        {
            var rig = SessionTestFactory.NewEventRig();
            var s = rig.Session;
            // 경제 개편: 뽑힌 사건은 대기(하루) → 적용(하루) 동안 후보에서 빠지므로 기간 1일짜리 사건도 이틀에 한 번 터진다(2·4일 차).
            for (int day = 2; day <= 5; day++)
            {
                SessionTestFactory.FinishDay(s);
                if (day % 2 == 1)
                {
                    Assert.AreEqual(0, rig.Sim.TodayEventIds.Count, $"{day}일 차: 적용 중이라 다시 뽑히지 않는다");
                    Assert.AreEqual(0, s.Morning.Rumours.Count);
                    continue;
                }
                CollectionAssert.AreEqual(new[] { "E1" }, rig.Sim.TodayEventIds);
                var rumour = s.Morning.Rumours.Single();
                Assert.AreEqual("R1", rumour.Id);
                Assert.AreEqual(RumourTextFormatter.Format(SessionTestFactory.FixtureRumourTemplate, GameSession.DefaultVillageName, GameSession.DefaultShopName), rumour.Text);
                Assert.AreEqual(day, s.RumourBoard.Days.Last().Day);
                Assert.AreEqual("R1", s.RumourBoard.Days.Last().Rumours.Single().Id);
            }
        }

        [Test]
        public void The_new_days_rumour_does_not_leak_during_the_night()
        {
            var rig = SessionTestFactory.NewEventRig();
            var s = rig.Session;
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok);

            Assert.AreEqual(GamePhase.Night, s.Phase);
            Assert.AreEqual(1, rig.Sim.TodayRumourSpecs.Count, "도메인은 이미 다음 날 소문을 정했다");
            Assert.AreEqual("R1", rig.Sim.TodayRumourSpecs[0].Id);
            Assert.AreEqual("RUM-000", s.RumourBoard.Days.Single().Rumours.Single().Id, "밤에는 새 소문이 게시판에 없다");
            Assert.IsNull(s.Morning);
        }

        [Test]
        public void A_quiet_day_adds_an_empty_day_and_keeps_RaidOccurred()
        {
            var rig = SessionTestFactory.NewRig(p: SessionTestFactory.Hostile());
            var s = rig.Session;
            SessionTestFactory.FinishDay(s);

            var day = s.RumourBoard.Days.Last();
            Assert.AreEqual(2, day.Day);
            Assert.AreEqual(0, day.Rumours.Count);
            Assert.AreEqual(rig.Sim.LastNight.Raided, day.RaidOccurred);
            Assert.IsTrue(day.RaidOccurred);
        }

        [Test]
        public void The_session_never_exposes_the_days_event_ids()
        {
            foreach (var type in typeof(GameSession).Assembly.GetTypes().Where(t => t.IsPublic && t.Namespace == typeof(GameSession).Namespace))
                foreach (var member in type.GetMembers())
                {
                    StringAssert.DoesNotContain("TodayEvent", member.Name, type.Name);
                    StringAssert.DoesNotContain("EventIds", member.Name, type.Name);
                }

            var rig = SessionTestFactory.NewEventRig();
            SessionTestFactory.FinishDay(rig.Session);
            Assert.AreEqual("E1", rig.Sim.TodayEventIds.Single());
            var text = string.Join("|", rig.Session.Morning.Rumours.Select(r => r.Id + r.Text));
            StringAssert.DoesNotContain("E1", text.Replace("R1", ""));
        }
    }
}
