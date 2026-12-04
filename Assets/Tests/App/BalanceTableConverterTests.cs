using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using NUnit.Framework;
using UnityEngine;

namespace InfiniteSupplyDungeon.Tests.App
{
    // BalanceTable(Data) ↔ SimulationParameters(Domain) 짝을 지키는 테스트. 스칼라 필드는 리플렉션으로 전수 검사한다 —
    // 새 프로퍼티를 Domain에 추가하고 Data/컨버터에 옮기지 않으면 여기서 빨개진다.
    public class BalanceTableConverterTests
    {
        const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        BalanceTable NewTable()
        {
            var table = ScriptableObject.CreateInstance<BalanceTable>();
            created.Add(table);
            return table;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            created.Clear();
        }

        // ── 리플렉션 도우미 ──────────────────────────────────────

        static bool IsScalar(Type type) => type == typeof(int) || type == typeof(long) || type == typeof(double) || type == typeof(bool);

        // init 설정자가 있는 int/long/double/bool 프로퍼티(배열·계산 프로퍼티는 빠진다).
        static List<PropertyInfo> ScalarParameterProperties() =>
            typeof(SimulationParameters).GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => p.SetMethod != null && p.SetMethod.IsPublic && IsScalar(p.PropertyType))
                .ToList();

        static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);

        static FieldInfo FieldFor(PropertyInfo property) => typeof(BalanceTable).GetField(CamelCase(property.Name), AnyInstance);

        static List<T> RowList<T>(BalanceTable table, string field) =>
            (List<T>)typeof(BalanceTable).GetField(field, AnyInstance).GetValue(table);

        // ── a) 기본 표 = Domain 기본값 ──────────────────────────

        [Test]
        public void DefaultTable_ConvertsTo_DomainDefaults()
        {
            var expected = SimulationParameters.Default;
            var actual = BalanceTableConverter.ToParameters(NewTable());

            foreach (var property in typeof(SimulationParameters).GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (property.GetIndexParameters().Length > 0) continue;

                var e = property.GetValue(expected);
                var a = property.GetValue(actual);

                if (property.PropertyType.IsArray)
                    AssertSameArray(property.Name, (Array)e, (Array)a);
                else
                    Assert.AreEqual(e, a, property.Name);
            }
        }

        static void AssertSameArray(string name, Array expected, Array actual)
        {
            Assert.AreEqual(expected.Length, actual.Length, $"{name}.Length");
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected.GetValue(i), actual.GetValue(i), $"{name}[{i}]");
        }

        // ── b) 프로퍼티 ↔ 필드 짝 ───────────────────────────────

        [Test]
        public void EveryScalarParameter_HasAMatchingField()
        {
            var properties = ScalarParameterProperties();
            Assert.Greater(properties.Count, 30, "스칼라 프로퍼티를 못 찾았다 — 리플렉션 필터가 어긋났다.");

            foreach (var property in properties)
            {
                var field = FieldFor(property);
                Assert.IsNotNull(field, $"BalanceTable에 {CamelCase(property.Name)} 필드가 없다 (SimulationParameters.{property.Name}).");
                Assert.AreEqual(property.PropertyType, field.FieldType, $"{field.Name}의 자료형이 SimulationParameters.{property.Name}과 다르다.");
            }
        }

        [Test]
        public void EveryScalarField_HasAMatchingParameter()
        {
            var names = new HashSet<string>(ScalarParameterProperties().Select(p => CamelCase(p.Name)));
            foreach (var field in typeof(BalanceTable).GetFields(AnyInstance).Where(f => IsScalar(f.FieldType)))
                Assert.IsTrue(names.Contains(field.Name), $"BalanceTable.{field.Name}에 짝인 SimulationParameters 프로퍼티가 없다.");
        }

        // ── c) 필드 → 프로퍼티 매핑 ─────────────────────────────

        [Test]
        public void EveryScalarField_IsMappedToItsParameter()
        {
            var properties = ScalarParameterProperties();
            var defaults = BalanceTableConverter.ToParameters(NewTable());

            foreach (var property in properties)
            {
                var table = NewTable();
                var field = FieldFor(property);
                object original = field.GetValue(table);
                object changed = Shift(original);
                Assert.AreNotEqual(original, changed, field.Name);
                field.SetValue(table, changed);

                var result = BalanceTableConverter.ToParameters(table);

                Assert.AreEqual(changed, property.GetValue(result), $"{field.Name} → {property.Name} 매핑이 어긋났다.");
                // 다른 프로퍼티는 그대로여야 한다(한 필드가 두 프로퍼티에 새거나 엉뚱한 곳으로 가면 여기서 잡힌다).
                foreach (var other in properties.Where(o => o != property))
                    Assert.AreEqual(other.GetValue(defaults), other.GetValue(result), $"{field.Name}을(를) 바꿨더니 {other.Name}도 바뀌었다.");
            }
        }

        static object Shift(object value)
        {
            if (value is int i) return i + 7;
            if (value is long l) return l + 7;
            if (value is double d) return d + 0.123;
            if (value is bool flag) return !flag;
            throw new InvalidOperationException(value.GetType().Name);
        }

        // ── d) 행 ───────────────────────────────────────────────

        [Test]
        public void RowValues_LandInTheRightArraySlots()
        {
            var table = NewTable();
            var materials = RowList<MaterialBalance>(table, "materials");
            materials.Single(m => m.id == ItemId.Leather).baseBuyPrice = 77;
            materials.Single(m => m.id == ItemId.Leather).ratio = 0.5;
            materials.Single(m => m.id == ItemId.Foodstuff).baseBuyPrice = 9;
            materials.Single(m => m.id == ItemId.ManaStone).baseBuyPrice = 333;

            var products = RowList<ProductBalance>(table, "products");
            products.Single(p => p.id == ItemId.Potion).baseValue = 33;
            products.Single(p => p.id == ItemId.Rations).initialGuildStock = 9;
            products.Single(p => p.id == ItemId.Potion).initialPlayerStock = 6;
            products.Single(p => p.id == ItemId.IronSword).buyWeight = 2.5;

            var result = BalanceTableConverter.ToParameters(table);

            Assert.AreEqual(77, result.BaseBuyPrice[(int)ItemId.Leather]);
            Assert.AreEqual(9, result.BaseBuyPrice[(int)ItemId.Foodstuff]);
            Assert.AreEqual(333, result.BaseBuyPrice[(int)ItemId.ManaStone]);
            Assert.AreEqual(150, result.BaseBuyPrice[(int)ItemId.IronOre]);
            Assert.AreEqual(0, result.BaseBuyPrice[(int)ItemId.IronSword], "완제품 칸의 매입가는 0이다.");
            Assert.AreEqual(0.5, result.MaterialRatio[(int)ItemId.Leather]);
            Assert.AreEqual(0.20, result.MaterialRatio[(int)ItemId.IronOre]);
            Assert.AreEqual(0.60, result.MaterialRatio[(int)ItemId.ManaStone]);
            Assert.AreEqual(0.0, result.MaterialRatio[(int)ItemId.Potion], "원재료가 아닌 칸의 배분율은 0이다.");
            Assert.AreEqual(33, result.BaseValue[(int)ItemId.Potion]);
            Assert.AreEqual(0, result.BaseValue[(int)ItemId.IronOre], "원재료 칸의 가치는 0이다.");
            Assert.AreEqual(9, result.InitialGuildProductStock[(int)ItemId.Rations]);
            Assert.AreEqual(12, result.InitialGuildProductStock[(int)ItemId.IronSword]);
            Assert.AreEqual(0, result.InitialGuildProductStock[(int)ItemId.IronOre]);
            Assert.AreEqual(6, result.InitialPlayerStock[(int)ItemId.Potion]);
            Assert.AreEqual(8, result.InitialPlayerStock[(int)ItemId.Rations]);
            Assert.AreEqual(4, result.InitialPlayerStock[(int)ItemId.IronSword]);
            Assert.AreEqual(0, result.InitialPlayerStock[(int)ItemId.IronOre], "원재료 칸의 플레이어 시작 재고는 0이다.");
            Assert.AreEqual(2.5, result.BuyWeight[(int)ItemId.IronSword]);
            Assert.AreEqual(4.0, result.BuyWeight[(int)ItemId.Rations]);
            Assert.AreEqual(0.0, result.BuyWeight[(int)ItemId.Herb], "원재료 칸의 구매 가중치는 0이다.");
        }

        [Test]
        public void EventCountWeights_AreCopiedNotShared()
        {
            var table = NewTable();
            typeof(BalanceTable).GetField("eventCountWeights", AnyInstance).SetValue(table, new[] { 0.1, 0.2, 0.3, 0.4 });

            var result = BalanceTableConverter.ToParameters(table);

            CollectionAssert.AreEqual(new[] { 0.1, 0.2, 0.3, 0.4 }, result.EventCountWeights);
            result.EventCountWeights[0] = 9;
            Assert.AreEqual(0.1, table.EventCountWeights[0], "도메인 쪽 배열을 고쳐도 SO가 바뀌지 않는다.");
        }

        [Test]
        public void DefaultTable_PassesDomainValidation()
        {
            Assert.DoesNotThrow(() => BalanceTableConverter.ToParameters(NewTable()).Validate());
        }

        [Test]
        public void RowOrder_DoesNotMatter()
        {
            var table = NewTable();
            RowList<MaterialBalance>(table, "materials").Reverse();
            RowList<ProductBalance>(table, "products").Reverse();

            var result = BalanceTableConverter.ToParameters(table);
            AssertSameArray("BaseBuyPrice", SimulationParameters.Default.BaseBuyPrice, result.BaseBuyPrice);
            AssertSameArray("BaseValue", SimulationParameters.Default.BaseValue, result.BaseValue);
        }

        [Test]
        public void MissingMaterialRow_Throws()
        {
            var table = NewTable();
            RowList<MaterialBalance>(table, "materials").RemoveAll(m => m.id == ItemId.Herb);

            var e = Assert.Throws<ArgumentException>(() => BalanceTableConverter.ToParameters(table));
            StringAssert.Contains("Herb", e.Message);
        }

        [Test]
        public void MissingProductRow_Throws()
        {
            var table = NewTable();
            RowList<ProductBalance>(table, "products").RemoveAll(p => p.id == ItemId.Rations);

            var e = Assert.Throws<ArgumentException>(() => BalanceTableConverter.ToParameters(table));
            StringAssert.Contains("Rations", e.Message);
        }

        [Test]
        public void DuplicateMaterialRow_Throws()
        {
            var table = NewTable();
            RowList<MaterialBalance>(table, "materials").Add(new MaterialBalance { id = ItemId.IronOre, baseBuyPrice = 1 });

            var e = Assert.Throws<ArgumentException>(() => BalanceTableConverter.ToParameters(table));
            StringAssert.Contains("IronOre", e.Message);
        }

        [Test]
        public void WrongKindOfRow_Throws()
        {
            var table = NewTable();
            RowList<MaterialBalance>(table, "materials").Add(new MaterialBalance { id = ItemId.IronSword, baseBuyPrice = 1 });

            Assert.Throws<ArgumentException>(() => BalanceTableConverter.ToParameters(table));
        }

        [Test]
        public void NullTable_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => BalanceTableConverter.ToParameters(null));
        }
    }
}
