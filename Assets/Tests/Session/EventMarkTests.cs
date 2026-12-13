using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using NUnit.Framework;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // UX-002 사건 표식: 오늘 시세 고시 시점에 켜져 있던(대기 제외) 사건 효과의 대상 품목만 표시한다. 기간·배율·사건 ID는 내보내지 않는다.
    public class EventMarkTests
    {
        static bool AnyMark(QuoteBoard board)
        {
            foreach (var row in board.Rows) if (row.EventAffected) return true;
            return false;
        }

        [Test]
        public void NoEventLayer_NeverMarks()
        {
            var rig = SessionTestFactory.NewRig();
            Assert.IsFalse(AnyMark(rig.Session.Quote));
            SessionTestFactory.FinishDay(rig.Session);
            Assert.IsFalse(AnyMark(rig.Session.Quote));
        }

        [Test]
        public void PendingEffect_IsNotMarked_ButTheActiveDayIs()
        {
            // 픽스처: 2일차부터 매일 E1(철광석 채굴량, 1일)이 뽑힌다. 뽑힌 날은 대기 → 효과는 다음 날 아침 시세부터 반영된다.
            var rig = SessionTestFactory.NewEventRig();
            var s = rig.Session;
            Assert.IsFalse(AnyMark(s.Quote), "1일차");
            SessionTestFactory.FinishDay(s);
            Assert.AreEqual(2, s.Day);
            Assert.IsFalse(AnyMark(s.Quote), "2일차: E1을 막 뽑았지만 아직 대기");
            SessionTestFactory.FinishDay(s);
            Assert.AreEqual(3, s.Day);
            Assert.IsTrue(s.Quote.RowOf(ItemId.IronOre).EventAffected, "3일차: 켜진 효과의 대상");
            foreach (var row in s.Quote.Rows)
                if (row.Item != ItemId.IronOre) Assert.IsFalse(row.EventAffected, row.Item.ToString());
            // 기록에도 그날 표식이 그대로 남는다(굳은 스냅샷).
            Assert.IsTrue(s.QuoteHistory.Days[0].RowOf(ItemId.IronOre).EventAffected);
            SessionTestFactory.FinishDay(s);
            Assert.AreEqual(4, s.Day);
            Assert.IsFalse(AnyMark(s.Quote), "4일차: 기간 1일이 끝나고 새로 뽑은 것은 대기");
            Assert.IsTrue(s.QuoteHistory.Days[1].RowOf(ItemId.IronOre).EventAffected, "어제 기록은 표식을 유지");
        }

        [Test]
        public void NightReport_CarriesTheDungeonNumber_AndMorningTheBrokenCounts()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);
            Assert.AreEqual(1, s.Night.DungeonNumber);
            Assert.IsTrue(s.Continue().Ok);
            Assert.GreaterOrEqual(s.Morning.WeaponsBroken, 0);
            Assert.GreaterOrEqual(s.Morning.ArmorsBroken, 0);
        }
    }
}
