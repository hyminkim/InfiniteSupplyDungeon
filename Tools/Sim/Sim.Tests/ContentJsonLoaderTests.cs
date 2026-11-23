using System.IO;
using System.Linq;
using InfiniteSupplyDungeon.Domain;
using NUnit.Framework;
using Sim.Runner;

namespace Sim.Tests
{
    /// <summary>
    /// 헤드리스 로더가 출하된 content.json에서 Unity의 ContentTableConverter와 같은 결과를 내는지 확인한다(어긋남 감지).
    /// </summary>
    public class ContentJsonLoaderTests
    {
        [Test]
        public void ShippedContentJson_LoadsExpectedCounts()
        {
            string path = ContentJsonLoader.DefaultPath();
            Assert.IsNotNull(path, "repo root not found");
            Assert.IsTrue(File.Exists(path), path);
            var c = ContentJsonLoader.LoadFile(path);

            Assert.AreEqual(171, c.Events.Length);
            Assert.AreEqual(49, c.Rumours.Length);
            Assert.IsTrue(c.Events.All(e => e.Priority == EventPriority.High));

            var evt1 = c.Effects.Where(e => e.EventId == "EVT-001").ToArray();
            Assert.AreEqual(1, evt1.Length);
            Assert.AreEqual(EffectKind.MiningYield, evt1[0].Kind);
            Assert.AreEqual(EffectTarget.OfItem(ItemId.IronOre), evt1[0].Target);
            Assert.AreEqual(EffectDirection.Decrease, evt1[0].Direction);
            Assert.AreEqual(2, evt1[0].DurationDays);
            Assert.AreEqual(-0.50f, evt1[0].Value, 1e-6f); // 기간형 효과 크기는 ±0.5로 통일(경제 개편)
        }

        [Test]
        public void ShippedContentJson_BuildsADirector()
        {
            var c = ContentJsonLoader.LoadFile(ContentJsonLoader.DefaultPath());
            Assert.DoesNotThrow(() => c.CreateDirector(new SimulationParameters()));
        }
    }
}
