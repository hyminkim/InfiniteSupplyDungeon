using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // 철인 저장: SaveRecorder가 확정 명령을 모으고 SaveReplayer가 같은 시드의 새 세션에 되풀이해 같은 세계를 복원하는지.
    public sealed class SaveReplayTests
    {
        const int Seed = 7;

        // 하루를 "그럴듯하게" 보낸다: 살 수 있는 만큼 사고, 만들고, 진열하고, 하나 버리고, 되면 연구한다. 실패한 시도는 초안을 비우고 넘어간다.
        // 어떤 명령이 통했는지는 중요하지 않다 - 통한 것만 ActionApplied로 기록되고, 복원이 그것들과 같은 결과를 내야 한다.
        static void PlayDay(GameSession s, int day)
        {
            Assert.AreEqual(GamePhase.ShopOps, s.Phase);

            foreach (var row in s.Quote.Rows)
            {
                if (!row.IsMaterial || row.AvailableToBuy <= 0) continue;
                int qty = Math.Min(row.AvailableToBuy, 2 + day);
                if (!s.SetBuy(row.Item, qty).Ok) s.ClearBuy();
            }
            if (!s.ConfirmBuy().Ok) s.ClearBuy();

            foreach (var material in ItemIds.Materials)
            {
                int stock = s.Shop.ItemOf(material).InWarehouse;
                if (stock <= 0) continue;
                if (!s.SetCraft(material, Math.Min(stock, 2)).Ok) s.ClearCraft();
            }
            if (!s.ConfirmCraft().Ok) s.ClearCraft();

            foreach (var product in ItemIds.Products)
            {
                var row = s.Shop.ItemOf(product);
                if (row.InWarehouse <= 0) continue;
                if (!s.SetDisplay(product, row.OnCounter + 1).Ok) s.ClearDisplay();
            }
            if (!s.ConfirmDisplay().Ok) s.ClearDisplay();

            foreach (var item in SessionTestFactory.AllItems)
            {
                if (s.Shop.ItemOf(item).InWarehouse > 1) { s.Discard(item, 1); break; }
            }

            foreach (var id in ResearchIds.All)
            {
                if (s.CanResearch(id).Ok) { s.Research(id); break; }
            }

            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok); // Settlement로
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.Continue().Ok); // Night로 (여기서 확정)
        }

        static string Describe(GameSession s)
        {
            var sb = new StringBuilder();
            foreach (var board in s.QuoteHistory.Days)
            {
                sb.Append("Q").Append(board.Day).Append(':');
                foreach (var r in board.Rows) sb.Append(r.Item).Append(',').Append(r.Price).Append(',').Append(r.Delta).Append(',').Append(r.AvailableToBuy).Append(';');
            }
            foreach (var day in s.RumourBoard.Days)
            {
                sb.Append("R").Append(day.Day).Append(day.RaidOccurred).Append(':');
                foreach (var r in day.Rumours) sb.Append(r.Id).Append(',').Append(r.Text).Append(',').Append(r.IsNew).Append(';');
            }
            var m = s.Morning;
            if (m != null)
            {
                sb.Append("M").Append(m.Day).Append(m.Grade).Append(m.YesterdayRevenue).Append(m.Raid.Occurred).Append(':');
                foreach (var r in m.Rumours) sb.Append(r.Id).Append(',').Append(r.Text).Append(';');
                foreach (var r in m.PreviousRumours) sb.Append(r.Id).Append(',').Append(r.Text).Append(';');
            }
            return sb.ToString();
        }

        // 원본을 days일 진행한다. 마지막 Committed 저장을 돌려주고, 원본은 다음 날 ShopOps까지 넘겨 둔다.
        static SaveGame PlayAndSave(Rig rig, int days, List<int> committedDays = null)
        {
            SaveGame last = null;
            using (var recorder = new SaveRecorder(rig.Session, Seed, "hash"))
            {
                recorder.Committed += save => { last = save; if (committedDays != null) committedDays.Add(save.Day); };
                for (int d = 1; d <= days; d++)
                {
                    PlayDay(rig.Session, d);
                    Assert.IsTrue(rig.Session.Continue().Ok); // Night에서 다음 날 ShopOps로
                }
            }
            return last;
        }

        static bool HasKind(SaveGame save, PlayActionKind kind)
        {
            foreach (var a in save.Actions) if (a.Kind == kind) return true;
            return false;
        }

        [Test]
        public void Committed_FiresOncePerSettlementToNight_WithTheDay()
        {
            var rig = SessionTestFactory.NewEventRig(Seed);
            var days = new List<int>();
            PlayAndSave(rig, 4, days);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, days);
        }

        [Test]
        public void Replay_RestoresTheNextMorningExactly()
        {
            var original = SessionTestFactory.NewEventRig(Seed);
            const int n = 5;
            var save = PlayAndSave(original, n);

            Assert.IsNotNull(save);
            Assert.AreEqual(n, save.Day);
            Assert.AreEqual(SaveGame.CurrentVersion, save.Version);
            Assert.AreEqual(Seed, save.Seed);
            Assert.IsTrue(save.Actions.Count > 0);
            Assert.IsTrue(HasKind(save, PlayActionKind.Buy), "테스트가 매입을 한 번도 하지 못했다 - 의미 없는 검증");
            Assert.IsTrue(HasKind(save, PlayActionKind.Craft), "테스트가 제작을 한 번도 하지 못했다 - 의미 없는 검증");

            var restored = SessionTestFactory.NewEventRig(Seed);
            var result = SaveReplayer.Replay(restored.Session, save);

            Assert.IsTrue(result.Ok, result.ToString());
            Assert.AreEqual(GamePhase.ShopOps, restored.Session.Phase);
            Assert.AreEqual(n + 1, restored.Session.Day);
            Assert.AreEqual(SessionTestFactory.Fingerprint(original), SessionTestFactory.Fingerprint(restored));
            Assert.AreEqual(Describe(original.Session), Describe(restored.Session));
            Assert.AreEqual(original.Session.Shop.Gold, restored.Session.Shop.Gold);
        }

        [Test]
        public void Replay_TamperedBuy_Fails()
        {
            var save = PlayAndSave(SessionTestFactory.NewEventRig(Seed), 3);
            var tampered = new List<PlayAction>();
            bool changed = false;
            foreach (var a in save.Actions)
            {
                if (!changed && a.Kind == PlayActionKind.Buy && a.Items.Count > 0)
                {
                    var items = new List<ItemAmount>();
                    foreach (var it in a.Items) items.Add(new ItemAmount(it.Item, 1000000));
                    tampered.Add(new PlayAction(a.Kind, a.Day, a.Phase, items, a.Research, a.Cost));
                    changed = true;
                }
                else tampered.Add(a);
            }
            Assert.IsTrue(changed);

            var result = SaveReplayer.Replay(SessionTestFactory.NewEventRig(Seed).Session,
                new SaveGame(save.Version, save.Seed, save.ParamsHash, save.Day, tampered));
            Assert.IsFalse(result.Ok);
        }

        [Test]
        public void Replay_UnaffordableResearchOrUnknownKind_FailsWithoutThrowing()
        {
            var fresh = SessionTestFactory.NewEventRig(Seed);
            ResearchId? blocked = null;
            foreach (var id in ResearchIds.All)
                if (!fresh.Session.CanResearch(id).Ok) { blocked = id; break; }
            Assert.IsTrue(blocked.HasValue, "1일차에 연구할 수 없는 항목이 있어야 한다");

            var research = new SaveGame(SaveGame.CurrentVersion, Seed, "hash", 1, new[]
            {
                new PlayAction(PlayActionKind.Research, 1, GamePhase.ShopOps, null, blocked, 0),
            });
            Assert.IsFalse(SaveReplayer.Replay(SessionTestFactory.NewEventRig(Seed).Session, research).Ok);

            var badId = new SaveGame(SaveGame.CurrentVersion, Seed, "hash", 1, new[]
            {
                new PlayAction(PlayActionKind.Research, 1, GamePhase.ShopOps, null, (ResearchId)99, 0),
            });
            Assert.IsFalse(SaveReplayer.Replay(SessionTestFactory.NewEventRig(Seed).Session, badId).Ok);

            var badKind = new SaveGame(SaveGame.CurrentVersion, Seed, "hash", 1, new[]
            {
                new PlayAction((PlayActionKind)99, 1, GamePhase.ShopOps, null, null, 0),
            });
            Assert.IsFalse(SaveReplayer.Replay(SessionTestFactory.NewEventRig(Seed).Session, badKind).Ok);
        }

        [Test]
        public void Replay_OnNonFreshSession_Fails()
        {
            var save = PlayAndSave(SessionTestFactory.NewEventRig(Seed), 2);

            var used = SessionTestFactory.NewEventRig(Seed);
            SessionTestFactory.FinishDay(used.Session); // 2일차 ShopOps
            var result = SaveReplayer.Replay(used.Session, save);
            Assert.IsFalse(result.Ok);
            Assert.AreEqual(DomainError.WrongStage, result.Error);

            var midDay = SessionTestFactory.NewEventRig(Seed);
            Assert.IsTrue(midDay.Session.OpenBusiness().Ok);
            Assert.AreEqual(DomainError.WrongStage, SaveReplayer.Replay(midDay.Session, save).Error);
        }

        [Test]
        public void Recorder_WithPrior_KeepsAccumulating()
        {
            var save = PlayAndSave(SessionTestFactory.NewEventRig(Seed), 2);

            var restored = SessionTestFactory.NewEventRig(Seed);
            Assert.IsTrue(SaveReplayer.Replay(restored.Session, save).Ok);
            SaveGame next = null;
            using (var recorder = new SaveRecorder(restored.Session, Seed, "hash", save.Actions))
            {
                recorder.Committed += s => next = s;
                PlayDay(restored.Session, 3);
            }
            Assert.IsNotNull(next);
            Assert.AreEqual(3, next.Day);
            Assert.IsTrue(next.Actions.Count > save.Actions.Count);
            Assert.AreSame(save.Actions[0], next.Actions[0]);
        }
    }
}
