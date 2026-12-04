using System.Collections.Generic;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // 던전 노르마의 세션 쪽: 체력 비율·D-day 스냅샷, 밤 빨강 게이지, 아침 보고의 공략·게임 오버 표시, 게임 오버 뒤 명령 거절, 저장 규칙.
    // 기본 NoiseFree는 기한·수리 패배 종료를 꺼 두므로 여기서는 매개변수를 직접 만든다.
    [TestFixture]
    public class DungeonNormaSessionTests
    {
        // 장비·포션·식량 완비 길드: 1일 차부터 원정이 성공한다. 첫 던전 체력 계수로 "깨느냐 못 깨느냐"를 정한다.
        static SimulationParameters Geared(double firstHpPerDanger, int deadlineDays = 7) => new SimulationParameters
        {
            InitialMarketCash = 100000, CombatNoise = 0, RumourFalseRate = 0,
            InitialGuildProductStock = GuildStock(),
            FirstDungeonHpPerDanger = firstHpPerDanger, DungeonDeadlineDays = deadlineDays, RepairDefeatEndsGame = false,
        };

        // 길드 완제품 재고: 철검·가죽 갑옷·포션·식량 각 16개.
        static int[] GuildStock()
        {
            var stock = new int[ItemIds.Count];
            stock[(int)ItemId.IronSword] = 16;
            stock[(int)ItemId.LeatherArmor] = 16;
            stock[(int)ItemId.Potion] = 16;
            stock[(int)ItemId.Rations] = 16;
            return stock;
        }

        // 장비를 못 사서 매일 실패하는 세계 — 체력이 거의 안 깎이니 기한이 차면 마을이 멸망한다.
        static SimulationParameters Hopeless(int deadlineDays) => new SimulationParameters
        {
            InitialMarketCash = 0, InitialGuildGold = 0, CombatNoise = 0, RumourFalseRate = 0,
            FirstDungeonHpPerDanger = 1e9, DungeonDeadlineDays = deadlineDays, RepairDefeatEndsGame = false,
        };

        // ShopOps → (영업) → 정산 → 밤까지 간다. 밤 단계에서 멈춘다.
        static void ToNight(GameSession s)
        {
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);
        }

        [Test]
        public void Dungeon_view_starts_full_and_counts_the_deadline_down_while_hp_only_falls()
        {
            var rig = SessionTestFactory.NewRig(1, Geared(32.0));
            var s = rig.Session;

            Assert.AreEqual(1f, s.Dungeon.HpRatio, 1e-6f);
            Assert.AreEqual(6, s.Dungeon.DaysLeft);
            Assert.AreEqual(1, s.Dungeon.DungeonNumber);

            float previous = 1f;
            for (int day = 1; day <= 3; day++)
            {
                SessionTestFactory.FinishDay(s);
                var view = s.Dungeon;
                Assert.AreEqual(6 - day, view.DaysLeft);
                Assert.AreEqual(1, view.DungeonNumber);
                Assert.LessOrEqual(view.HpRatio, previous + 1e-6f, "체력은 다음 날로 이어지며 늘지 않는다");
                Assert.GreaterOrEqual(view.HpRatio, 0f);
                previous = view.HpRatio;
            }
            Assert.Less(previous, 1f, "장비를 갖춘 원정이 사흘을 갔는데 체력이 하나도 안 깎였다");
            Assert.AreEqual(rig.Sim.Dungeon.Hp / rig.Sim.Dungeon.MaxHp, s.Dungeon.HpRatio, 1e-5);
        }

        [Test]
        public void Dungeon_view_during_the_night_still_shows_the_state_before_the_night()
        {
            var rig = SessionTestFactory.NewRig(1, Geared(0.001));
            var s = rig.Session;
            ToNight(s);

            Assert.AreEqual(1f, s.Dungeon.HpRatio, 1e-6f);
            Assert.AreEqual(6, s.Dungeon.DaysLeft);
            Assert.AreEqual(1, s.Dungeon.DungeonNumber, "공략했어도 밤 동안은 새 던전이 보이지 않는다");

            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(2, s.Dungeon.DungeonNumber);
            Assert.AreEqual(1f, s.Dungeon.HpRatio, 1e-6f, "새 던전은 가득 찬 체력으로 열린다");
            Assert.AreEqual(6, s.Dungeon.DaysLeft);
        }

        [Test]
        public void Night_red_starts_at_StartRed_falls_monotonically_and_ends_at_the_hp_left()
        {
            var rig = SessionTestFactory.NewRig(1, Geared(32.0));
            var s = rig.Session;
            SessionTestFactory.FinishDay(s); // 1일 차: 체력이 일부 깎인 채 2일 차로

            float startOfDay2 = s.Dungeon.HpRatio;
            ToNight(s);
            var night = s.Night;

            Assert.AreEqual(startOfDay2, night.StartRed, 1e-5f);
            Assert.Less(night.StartRed, 1f);
            Assert.Greater(night.Turns.Count, 0);
            float previous = night.StartRed;
            foreach (var turn in night.Turns)
            {
                Assert.LessOrEqual(turn.Red, previous + 1e-6f);
                Assert.GreaterOrEqual(turn.Red, 0f);
                previous = turn.Red;
            }
            Assert.AreEqual(rig.Sim.Dungeon.Hp / rig.Sim.Dungeon.MaxHp, night.Turns[night.Turns.Count - 1].Red, 1e-5f,
                "마지막 턴의 빨강은 밤이 끝난 뒤 체력 비율이다");
        }

        [Test]
        public void Cleared_night_red_runs_from_full_to_zero()
        {
            var rig = SessionTestFactory.NewRig(1, Geared(0.001));
            var s = rig.Session;
            ToNight(s);
            var night = s.Night;

            Assert.AreEqual(OutcomeGrade.GreatSuccess, night.Grade);
            Assert.AreEqual(1f, night.StartRed, 1e-6f);
            Assert.AreEqual(0f, night.Turns[night.Turns.Count - 1].Red, 1e-6f);
        }

        [Test]
        public void Morning_reports_the_clear_and_the_new_dungeon()
        {
            var rig = SessionTestFactory.NewRig(1, Geared(0.001));
            var s = rig.Session;
            SessionTestFactory.FinishDay(s);

            var morning = s.Morning;
            Assert.IsTrue(morning.DungeonCleared);
            Assert.AreEqual(2, morning.DungeonNumber);
            Assert.AreEqual(6, morning.DaysLeft);
            Assert.AreEqual(DefeatReason.None, morning.Defeat);
            Assert.IsFalse(s.IsGameOver);
        }

        [Test]
        public void Morning_without_a_clear_keeps_the_dungeon_and_counts_down()
        {
            var rig = SessionTestFactory.NewRig(1, Geared(32.0));
            var s = rig.Session;
            SessionTestFactory.FinishDay(s);

            var morning = s.Morning;
            Assert.IsFalse(morning.DungeonCleared);
            Assert.AreEqual(1, morning.DungeonNumber);
            Assert.AreEqual(5, morning.DaysLeft);
            Assert.AreEqual(DefeatReason.None, morning.Defeat);
        }

        [Test]
        public void Missing_the_deadline_destroys_the_town_and_every_command_says_GameOver()
        {
            var rig = SessionTestFactory.NewRig(1, Hopeless(1));
            var s = rig.Session;
            Assert.IsFalse(s.IsGameOver);

            SessionTestFactory.FinishDay(s);

            Assert.IsTrue(s.IsGameOver);
            Assert.AreEqual(DefeatReason.TownDestroyed, s.Defeat);
            Assert.AreEqual(DefeatReason.TownDestroyed, s.Morning.Defeat);
            Assert.IsFalse(s.Morning.DungeonCleared);

            var open = s.OpenBusiness();
            Assert.IsFalse(open.Ok);
            Assert.AreEqual(DomainError.GameOver, open.Error);
        }

        [Test]
        public void Committed_is_not_raised_on_the_night_that_ends_the_game()
        {
            var rig = SessionTestFactory.NewRig(1, Hopeless(2));
            var s = rig.Session;
            var days = new List<int>();
            using (var recorder = new SaveRecorder(s, 1, "hash"))
            {
                recorder.Committed += save => days.Add(save.Day);
                SessionTestFactory.FinishDay(s); // 1일 차 밤: 기한 안
                SessionTestFactory.FinishDay(s); // 2일 차 밤: 마을 멸망
            }

            Assert.IsTrue(s.IsGameOver);
            CollectionAssert.AreEqual(new[] { 1 }, days, "게임이 끝난 밤은 저장으로 남기지 않는다");
        }

        [Test]
        public void Play_log_night_line_carries_cleared_and_defeat()
        {
            var cleared = new List<string>();
            var rig = SessionTestFactory.NewRig(1, Geared(0.001));
            using (new PlayLogRecorder(rig.Session, new PlayLogHeader { InstallId = "i", SessionId = "s", Build = "b", Platform = "T", Seed = 1, ParamsHash = "h", StartedUtc = "2026-01-01T00:00:00Z" },
                       new CollectSink(cleared), () => 0))
            {
                ToNight(rig.Session);
            }
            var line = cleared.Find(l => l.Contains("\"t\":\"night\""));
            StringAssert.Contains("\"cleared\":true", line);
            StringAssert.Contains("\"defeat\":\"None\"", line);

            var lost = new List<string>();
            var rig2 = SessionTestFactory.NewRig(1, Hopeless(1));
            using (new PlayLogRecorder(rig2.Session, new PlayLogHeader { InstallId = "i", SessionId = "s", Build = "b", Platform = "T", Seed = 1, ParamsHash = "h", StartedUtc = "2026-01-01T00:00:00Z" },
                       new CollectSink(lost), () => 0))
            {
                ToNight(rig2.Session);
            }
            line = lost.Find(l => l.Contains("\"t\":\"night\""));
            StringAssert.Contains("\"cleared\":false", line);
            StringAssert.Contains("\"defeat\":\"TownDestroyed\"", line);
        }

        sealed class CollectSink : IPlayLogSink
        {
            readonly List<string> lines;
            public CollectSink(List<string> lines) { this.lines = lines; }
            public void Append(string jsonLine) => lines.Add(jsonLine);
            public void Flush() { }
        }
    }
}
