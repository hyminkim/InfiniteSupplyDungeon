using System.Collections.Generic;
using System.Linq;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using NUnit.Framework;
using UnityEditor;

namespace InfiniteSupplyDungeon.Tests.App
{
    /// <summary>출하된 ContentTable.asset(content.json 임포트 결과)을 변환해 건수와 표본을 확인한다.</summary>
    public class ContentTableConverterTests
    {
        const string AssetPath = "Assets/Script/Data/ContentTable.asset";

        ContentTable table;
        ContentSpecs specs;

        [SetUp]
        public void SetUp()
        {
            table = AssetDatabase.LoadAssetAtPath<ContentTable>(AssetPath);
            Assert.IsNotNull(table, $"{AssetPath}가 없다. 메뉴 ISD/Content/Import content.json 을 실행한다.");
            specs = ContentTableConverter.Convert(table);
        }

        [Test]
        public void ShippedAsset_HoldsAllRows()
        {
            Assert.AreEqual(281, table.Events.Count);
            Assert.AreEqual(171, table.Events.Count(e => e.priority == "높음"));
            Assert.AreEqual(281, table.Effects.Count);
            Assert.AreEqual(49, table.Rumours.Count);
        }

        [Test]
        public void Convert_PassesOnlyHighPriority()
        {
            Assert.AreEqual(171, specs.Events.Length);
            Assert.AreEqual(171, specs.Effects.Length);
            Assert.AreEqual(49, specs.Rumours.Length);
            Assert.IsTrue(specs.Events.All(e => e.Priority == ContentTableConverter.ImplementedPriority));
        }

        [Test]
        public void KeptRumours_LinkOnlyKeptEvents()
        {
            var ids = new HashSet<string>(specs.Events.Select(e => e.Id));
            foreach (var r in specs.Rumours)
            {
                Assert.Greater(r.LinkedEventIds.Count, 0, r.Id);
                foreach (var id in r.LinkedEventIds) Assert.IsTrue(ids.Contains(id), $"{r.Id} -> {id}");
            }
        }

        [Test]
        public void EveryKeptEvent_IsLinkedByARumour()
        {
            var linked = new HashSet<string>(specs.Rumours.SelectMany(r => r.LinkedEventIds));
            foreach (var e in specs.Events) Assert.IsTrue(linked.Contains(e.Id), e.Id);
        }

        [Test]
        public void EveryKeptEvent_HasExactlyOneEffect()
        {
            foreach (var e in specs.Events)
                Assert.AreEqual(1, specs.Effects.Count(f => f.EventId == e.Id), e.Id);
        }

        [Test]
        public void Evt000_IsDayOneNoEffect()
        {
            var e = specs.Events.Single(x => x.Id == "EVT-000");
            Assert.AreEqual(1, e.Conditions.Count);
            Assert.IsTrue(e.Conditions[0].IsSatisfied(1, 0));
            Assert.IsFalse(e.Conditions[0].IsSatisfied(2, 0));
            Assert.AreEqual(EffectKind.None, specs.Effects.Single(f => f.EventId == "EVT-000").Kind);
        }

        [Test]
        public void Evt001_IronOreMiningDown()
        {
            var f = specs.Effects.Single(x => x.EventId == "EVT-001");
            Assert.AreEqual(EffectKind.MiningYield, f.Kind);
            Assert.AreEqual(EffectScope.Item, f.Target.Scope);
            Assert.AreEqual(ItemId.IronOre, f.Target.Item);
            Assert.AreEqual(EffectDirection.Decrease, f.Direction);
            Assert.AreEqual(-0.10f, f.Value, 1e-6f);
            Assert.AreEqual(2, f.DurationDays);
        }

        [Test]
        public void Evt170_RationsInflowUp()
        {
            var f = specs.Effects.Single(x => x.EventId == "EVT-170");
            Assert.AreEqual(EffectKind.ProductInflow, f.Kind);
            Assert.AreEqual(ItemId.Rations, f.Target.Item);
            Assert.AreEqual(EffectDirection.Increase, f.Direction);
            Assert.AreEqual(0.50f, f.Value, 1e-6f);
            Assert.AreEqual(2, f.DurationDays);
        }

        [Test]
        public void Rum035_LinksTwoBundles()
        {
            var r = specs.Rumours.Single(x => x.Id == "RUM-035");
            Assert.AreEqual(10, r.LinkedEventIds.Count);
            for (int n = 1; n <= 5; n++) Assert.Contains($"EVT-{n:000}", r.LinkedEventIds.ToList());
            for (int n = 41; n <= 45; n++) Assert.Contains($"EVT-{n:000}", r.LinkedEventIds.ToList());
        }

        [Test]
        public void RumourText_KeepsPlaceholders()
        {
            Assert.IsTrue(specs.Rumours.Single(x => x.Id == "RUM-000").Text.Contains("{마을 이름}"));
        }

        [Test]
        public void UnknownKind_Throws()
        {
            var bad = UnityEngine.ScriptableObject.CreateInstance<ContentTable>();
            try
            {
                bad.SetRows(
                    new List<ContentEventRow> { new ContentEventRow { id = "EVT-X", priority = "높음", condition = "" } },
                    new List<ContentEffectRow> { new ContentEffectRow { eventId = "EVT-X", kind = "없는종류", target = "-", direction = "-" } },
                    new List<ContentRumourRow>());
                var ex = Assert.Throws<System.ArgumentException>(() => ContentTableConverter.Convert(bad));
                StringAssert.Contains("없는종류", ex.Message);
            }
            finally { UnityEngine.Object.DestroyImmediate(bad); }
        }
    }
}
