using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class ItemTallyTests
    {
        [Test]
        public void Empty_HasZeroTotalAndIsEmpty()
        {
            Assert.AreEqual(0, ItemTally.Empty.Total);
            Assert.IsTrue(ItemTally.Empty.IsEmpty);
        }

        // ★ default(ItemTally)는 counts 배열이 null인 상태다. 인덱서가 이걸 방어하지 않으면
        // NRE가 나므로, 방어가 실제로 동작하는지 직접 확인한다.
        [Test]
        public void Default_ReadsZeroWithoutThrowing()
        {
            ItemTally tally = default;

            Assert.AreEqual(0, tally.Total);
            Assert.IsTrue(tally.IsEmpty);
            Assert.DoesNotThrow(() => { _ = tally[ItemId.IronOre]; });
            Assert.AreEqual(0, tally[ItemId.IronOre]);
        }

        [Test]
        public void Builder_AddsAndBuildsCorrectCounts()
        {
            var builder = new ItemTally.Builder();
            builder.Add(ItemId.IronOre, 3);
            builder.Add(ItemId.Leather, 2);
            builder.Add(ItemId.IronOre, 1);

            var tally = builder.Build();

            Assert.AreEqual(4, tally[ItemId.IronOre]);
            Assert.AreEqual(2, tally[ItemId.Leather]);
            Assert.AreEqual(0, tally[ItemId.Herb], "손대지 않은 품목은 0이어야 한다.");
            Assert.AreEqual(6, tally.Total);
            Assert.IsFalse(tally.IsEmpty);
        }

        [Test]
        public void Builder_EmptyBuild_IsEmpty()
        {
            var builder = new ItemTally.Builder();

            var tally = builder.Build();

            Assert.AreEqual(0, tally.Total);
            Assert.IsTrue(tally.IsEmpty);
        }

        // ★ Build() 이후 배열을 복사해 넘기므로, Builder를 재사용해도 이미 나눠 준 결과는 안전해야 한다.
        [Test]
        public void Builder_ClearAndReuse_DoesNotAffectPreviouslyBuiltTally()
        {
            var builder = new ItemTally.Builder();
            builder.Add(ItemId.IronOre, 5);
            var first = builder.Build();

            builder.Clear();
            builder.Add(ItemId.Leather, 2);
            var second = builder.Build();

            Assert.AreEqual(5, first[ItemId.IronOre], "이전 Build 결과는 그 뒤의 Clear/Add에 영향받지 않아야 한다.");
            Assert.AreEqual(0, second[ItemId.IronOre]);
            Assert.AreEqual(2, second[ItemId.Leather]);
        }
    }
}
