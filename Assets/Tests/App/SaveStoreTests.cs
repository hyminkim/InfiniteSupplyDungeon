using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.App
{
    // SaveStore: 임시 폴더에서 저장 파일 입출력(왕복, .tmp 대체 읽기, 깨진 파일, 삭제)을 확인한다.
    public sealed class SaveStoreTests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "isd-savestore-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static SaveGame Sample()
        {
            var actions = new List<PlayAction>
            {
                new PlayAction(PlayActionKind.Buy, 1, GamePhase.ShopOps,
                    new[] { new ItemAmount(ItemId.IronOre, 5), new ItemAmount(ItemId.Herb, 3) }, null, 1234567890123L),
                new PlayAction(PlayActionKind.Research, 2, GamePhase.ShopOps, null, ResearchId.Counter, 0),
                new PlayAction(PlayActionKind.Discard, 2, GamePhase.Settlement, new[] { new ItemAmount(ItemId.IronOre, 1) }, null, 0),
                new PlayAction(PlayActionKind.Continue, 2, GamePhase.Settlement, null, null, 0),
            };
            return new SaveGame(SaveGame.CurrentVersion, 20260911, "abcdef0123456789", 2, actions);
        }

        static void AssertSame(SaveGame expected, SaveGame actual)
        {
            Assert.AreEqual(expected.Version, actual.Version);
            Assert.AreEqual(expected.Seed, actual.Seed);
            Assert.AreEqual(expected.ParamsHash, actual.ParamsHash);
            Assert.AreEqual(expected.Day, actual.Day);
            Assert.AreEqual(expected.Actions.Count, actual.Actions.Count);
            for (int i = 0; i < expected.Actions.Count; i++)
            {
                var e = expected.Actions[i];
                var a = actual.Actions[i];
                Assert.AreEqual(e.Kind, a.Kind);
                Assert.AreEqual(e.Day, a.Day);
                Assert.AreEqual(e.Phase, a.Phase);
                Assert.AreEqual(e.Research, a.Research);
                Assert.AreEqual(e.Cost, a.Cost);
                Assert.AreEqual(e.Items.Count, a.Items.Count);
                for (int k = 0; k < e.Items.Count; k++)
                {
                    Assert.AreEqual(e.Items[k].Item, a.Items[k].Item);
                    Assert.AreEqual(e.Items[k].Quantity, a.Items[k].Quantity);
                }
            }
        }

        [Test]
        public void WriteThenTryLoad_RoundTripsEveryField()
        {
            var save = Sample();
            Assert.IsFalse(SaveStore.Exists(dir));
            SaveStore.Write(dir, save);
            Assert.IsTrue(SaveStore.Exists(dir));
            Assert.IsFalse(File.Exists(Path.Combine(dir, SaveSlot.FileName + ".tmp")), "쓰고 나면 .tmp는 남지 않는다");

            Assert.IsTrue(SaveStore.TryLoad(dir, out var loaded));
            AssertSame(save, loaded);
        }

        [Test]
        public void Write_Twice_Overwrites()
        {
            SaveStore.Write(dir, Sample());
            var second = new SaveGame(SaveGame.CurrentVersion, 1, "h", 3, new List<PlayAction>());
            SaveStore.Write(dir, second);
            Assert.IsTrue(SaveStore.TryLoad(dir, out var loaded));
            AssertSame(second, loaded);
        }

        [Test]
        public void TryLoad_FallsBackToTmp_WhenMainFileIsMissing()
        {
            var save = Sample();
            SaveStore.Write(dir, save);
            string main = Path.Combine(dir, SaveSlot.FileName);
            File.Move(main, main + ".tmp"); // 옮기기 직전에 꺼진 상황

            Assert.IsTrue(SaveStore.TryLoad(dir, out var loaded));
            AssertSame(save, loaded);
        }

        [Test]
        public void TryLoad_CorruptOrMissingOrWrongVersion_ReturnsFalse()
        {
            Assert.IsFalse(SaveStore.TryLoad(dir, out _));

            string main = Path.Combine(dir, SaveSlot.FileName);
            File.WriteAllText(main, "{ not json");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.IsFalse(SaveStore.TryLoad(dir, out _));

            File.WriteAllText(main, "{\"version\":999,\"seed\":1,\"paramsHash\":\"\",\"day\":1,\"actions\":[]}");
            Assert.IsFalse(SaveStore.TryLoad(dir, out _));
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
        }

        [Test]
        public void Delete_RemovesMainAndTmp()
        {
            SaveStore.Write(dir, Sample());
            File.WriteAllText(Path.Combine(dir, SaveSlot.FileName + ".tmp"), "x");
            SaveStore.Delete(dir);
            Assert.IsFalse(SaveStore.Exists(dir));
            Assert.IsFalse(File.Exists(Path.Combine(dir, SaveSlot.FileName + ".tmp")));
        }

        [Test]
        public void MoveAsideBroken_RenamesAndOverwrites()
        {
            string main = Path.Combine(dir, SaveSlot.FileName);
            string broken = Path.Combine(dir, SaveStore.BrokenFileName);
            File.WriteAllText(main, "first");
            SaveStore.MoveAsideBroken(dir);
            Assert.IsFalse(File.Exists(main));
            Assert.AreEqual("first", File.ReadAllText(broken));

            File.WriteAllText(main, "second");
            SaveStore.MoveAsideBroken(dir);
            Assert.AreEqual("second", File.ReadAllText(broken));
        }
    }
}
