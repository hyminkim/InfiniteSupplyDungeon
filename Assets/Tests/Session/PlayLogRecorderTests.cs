using System;
using System.Collections.Generic;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    [TestFixture]
    public class PlayLogRecorderTests
    {
        sealed class ListSink : IPlayLogSink
        {
            public readonly List<string> Lines = new List<string>();
            public int Flushes;
            public void Append(string jsonLine) => Lines.Add(jsonLine);
            public void Flush() => Flushes++;
        }

        static PlayLogHeader Header() => new PlayLogHeader
        {
            InstallId = "inst", SessionId = "sess", Build = "b1", Platform = "Test", Seed = 7, ParamsHash = "abc", StartedUtc = "2026-01-01T00:00:00Z",
        };

        static PlayLogRecorder Attach(Rig rig, ListSink sink, Func<long> clock = null) =>
            new PlayLogRecorder(rig.Session, Header(), sink, clock ?? (() => 0));

        static List<string> ActLines(ListSink sink) => sink.Lines.FindAll(l => l.Contains("\"t\":\"act\""));

        [Test]
        public void Header_and_first_morning_are_written_at_construction()
        {
            var rig = SessionTestFactory.NewRig();
            var sink = new ListSink();
            using (Attach(rig, sink))
            {
                Assert.AreEqual(2, sink.Lines.Count);
                StringAssert.StartsWith("{\"t\":\"header\",\"v\":1,\"installId\":\"inst\",\"sessionId\":\"sess\"", sink.Lines[0]);
                StringAssert.Contains("\"seed\":7", sink.Lines[0]);
                StringAssert.StartsWith("{\"t\":\"morning\",\"day\":1,\"gold\":", sink.Lines[1]);
                StringAssert.Contains("\"quote\":{\"IronOre\":[", sink.Lines[1]);
                StringAssert.Contains("\"items\":{\"IronOre\":[", sink.Lines[1]);
                StringAssert.Contains("\"mana\":", sink.Lines[1]);
            }
        }

        [Test]
        public void Confirmed_buy_emits_one_act_with_quantities_and_cost()
        {
            var rig = SessionTestFactory.NewRig();
            var sink = new ListSink();
            using (Attach(rig, sink))
            {
                int price = rig.Session.Quote.RowOf(ItemId.IronOre).Price;
                Assert.IsTrue(rig.Session.SetBuy(ItemId.IronOre, 3).Ok);
                Assert.AreEqual(0, ActLines(sink).Count, "SetBuy는 초안이라 기록하지 않는다");

                Assert.IsTrue(rig.Session.ConfirmBuy().Ok);
                var acts = ActLines(sink);
                Assert.AreEqual(1, acts.Count);
                StringAssert.Contains("\"k\":\"Buy\"", acts[0]);
                StringAssert.Contains("\"items\":{\"IronOre\":3}", acts[0]);
                StringAssert.Contains("\"cost\":" + (3 * price), acts[0]);
                StringAssert.Contains("\"day\":1", acts[0]);
                StringAssert.Contains("\"phase\":\"ShopOps\"", acts[0]);
            }
        }

        [Test]
        public void Rejected_commands_emit_nothing()
        {
            var rig = SessionTestFactory.NewRig();
            var sink = new ListSink();
            using (Attach(rig, sink))
            {
                int before = sink.Lines.Count;
                Assert.IsFalse(rig.Session.ConfirmBuy().Ok); // 초안이 비어 있다
                Assert.IsFalse(rig.Session.Discard(ItemId.IronOre, 999).Ok);
                Assert.IsTrue(rig.Session.OpenBusiness().Ok);
                Assert.IsFalse(rig.Session.ConfirmBuy().Ok); // WrongStage
                Assert.IsFalse(rig.Session.OpenBusiness().Ok); // WrongStage

                var acts = ActLines(sink);
                Assert.AreEqual(1, acts.Count, "성공한 OpenBusiness 하나뿐");
                StringAssert.Contains("\"k\":\"OpenBusiness\"", acts[0]);
                Assert.Greater(sink.Lines.Count, before);
            }
        }

        [Test]
        public void Confirmed_display_records_the_final_counter_for_every_product()
        {
            var rig = SessionTestFactory.NewRig();
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 10);
            var sink = new ListSink();
            using (Attach(rig, sink))
            {
                Assert.IsTrue(rig.Session.SetDisplay(ItemId.Potion, 4).Ok);
                Assert.AreEqual(0, ActLines(sink).Count);
                Assert.IsTrue(rig.Session.ConfirmDisplay().Ok);

                var acts = ActLines(sink);
                Assert.AreEqual(1, acts.Count);
                StringAssert.Contains("\"k\":\"Display\"", acts[0]);
                StringAssert.Contains("\"Potion\":4", acts[0]);
                StringAssert.Contains("\"Rations\":", acts[0]);
                StringAssert.Contains("\"IronSword\":", acts[0]);
                StringAssert.Contains("\"LeatherArmor\":", acts[0]);
            }
        }

        [Test]
        public void Confirmed_craft_records_material_units()
        {
            var rig = SessionTestFactory.NewRig();
            var sink = new ListSink();
            using (Attach(rig, sink))
            {
                Assert.IsTrue(rig.Session.SetBuy(ItemId.Herb, 20).Ok);
                Assert.IsTrue(rig.Session.ConfirmBuy().Ok);
                Assert.IsTrue(rig.Session.SetCraftMax(ItemId.Herb).Ok);
                int qty = rig.Session.CraftDraft.LineOf(ItemId.Herb).Quantity;
                Assert.Greater(qty, 0);
                Assert.IsTrue(rig.Session.ConfirmCraft().Ok);

                var acts = ActLines(sink);
                Assert.AreEqual(2, acts.Count);
                StringAssert.Contains("\"k\":\"Craft\"", acts[1]);
                StringAssert.Contains("\"items\":{\"Herb\":" + qty + "}", acts[1]);
            }
        }

        [Test]
        public void A_full_day_writes_result_night_and_the_next_morning_in_order()
        {
            var rig = SessionTestFactory.NewRig();
            var sink = new ListSink();
            using (Attach(rig, sink))
            {
                SessionTestFactory.FinishDay(rig.Session);

                var types = new List<string>();
                foreach (string line in sink.Lines)
                {
                    int i = line.IndexOf("\"t\":\"", StringComparison.Ordinal) + 5;
                    types.Add(line.Substring(i, line.IndexOf('"', i) - i));
                }
                // header, morning, act(OpenBusiness), act(Continue), result, act(Continue), night, act(Continue), morning
                CollectionAssert.AreEqual(
                    new[] { "header", "morning", "act", "act", "result", "act", "night", "act", "morning" }, types);
                StringAssert.Contains("\"day\":2", sink.Lines[sink.Lines.Count - 1]);
                StringAssert.Contains("\"t\":\"night\",\"day\":1,\"grade\":\"", sink.Lines[6]);
                StringAssert.Contains("\"day\":1", sink.Lines[4]);
                Assert.GreaterOrEqual(sink.Flushes, 1, "밤 줄 뒤에 Flush");
            }
        }

        [Test]
        public void Act_ms_is_the_time_since_the_phase_was_entered()
        {
            var rig = SessionTestFactory.NewRig();
            var sink = new ListSink();
            long now = 1000;
            using (Attach(rig, sink, () => now))
            {
                now = 4500;
                Assert.IsTrue(rig.Session.OpenBusiness().Ok);
                StringAssert.Contains("\"ms\":3500", ActLines(sink)[0]);
            }
        }

        [Test]
        public void Header_strings_are_json_escaped_and_every_line_is_one_line()
        {
            var rig = SessionTestFactory.NewRig();
            var sink = new ListSink();
            var header = Header();
            header.Build = "a\"b\\c\nd\te\u0001";
            using (new PlayLogRecorder(rig.Session, header, sink, () => 0))
            {
                SessionTestFactory.FinishDay(rig.Session);
                StringAssert.Contains("\"build\":\"a\\\"b\\\\c\\nd\\te\\u0001\"", sink.Lines[0]);
                foreach (string line in sink.Lines)
                {
                    Assert.IsFalse(line.Contains("\n") || line.Contains("\r"), line);
                    Assert.IsTrue(line.StartsWith("{") && line.EndsWith("}"), line);
                }
            }
        }

        [Test]
        public void Dispose_stops_recording_and_WriteEnd_flushes()
        {
            var rig = SessionTestFactory.NewRig();
            var sink = new ListSink();
            var recorder = Attach(rig, sink);
            recorder.WriteEnd("completed");
            StringAssert.Contains("\"t\":\"end\"", sink.Lines[sink.Lines.Count - 1]);
            StringAssert.Contains("\"reason\":\"completed\"", sink.Lines[sink.Lines.Count - 1]);
            Assert.AreEqual(1, sink.Flushes);

            recorder.Dispose();
            int count = sink.Lines.Count;
            Assert.IsTrue(rig.Session.OpenBusiness().Ok);
            Assert.AreEqual(count, sink.Lines.Count);
        }

        [Test]
        public void ParamsHash_is_stable_for_equal_params_and_changes_with_a_parameter()
        {
            string a = PlayLogHeader.ComputeParamsHash(SimulationParameters.Default);
            string b = PlayLogHeader.ComputeParamsHash(SimulationParameters.Default);
            Assert.AreEqual(a, b);
            Assert.AreEqual(16, a.Length);

            var changed = new SimulationParameters { InitialPlayerGold = SimulationParameters.Default.InitialPlayerGold + 1 };
            Assert.AreNotEqual(a, PlayLogHeader.ComputeParamsHash(changed));
        }
    }
}
