using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // 정보 비대칭 규칙(기획서 §4.2-5, §6.1; v1.1 §4.3.2 길드 정보 비공개)의 지킴이. 스냅샷은 플레이어가 봐도 되는 것만 담아야 하고, 숨겨야 할 값은
    // DebugSnapshot에만 있어야 한다. 새 스냅샷 필드를 만들다 실수로 위험도·인구·확률 같은 값을 꺼내면 여기서 빨개진다.
    [TestFixture]
    public class InformationRuleTests
    {
        // 이 이름을 포함하는(대소문자 무시) 공개 멤버는 DebugSnapshot 밖에 있으면 안 된다.
        static readonly string[] Forbidden =
        {
            "Danger", "Population", "MarketCash", "EquippedWeapons", "EquippedArmors", "HeldPotion",
            "Guild", "Backlog", "Quota", "PrevRawCR", "PrevProductCR", "Progress", "Depth", "RaidChance",
            "TotalSupply", "ExpectedTotalGold", "MagicIssued", "RepairSpentTotal", "MaintPaidTotal", "InitialTotalGold",
            "EventId",
        };

        // Domain의 변경 가능한 객체가 스냅샷을 통해 새어 나가지 않는지 볼 때 허용하는 Domain 타입: 열거형만.
        static IEnumerable<Type> SessionPublicTypes()
        {
            string ns = typeof(GameSession).Namespace;
            foreach (var type in typeof(GameSession).Assembly.GetTypes())
                if (type.IsPublic && type.Namespace == ns) yield return type;
        }

        static IEnumerable<Type> Unwrap(Type type)
        {
            if (type.HasElementType) foreach (var t in Unwrap(type.GetElementType())) yield return t;
            if (type.IsGenericType) foreach (var arg in type.GetGenericArguments()) foreach (var t in Unwrap(arg)) yield return t;
            yield return type;
        }

        [Test]
        public void No_public_session_type_except_DebugSnapshot_exposes_a_hidden_value_by_name()
        {
            var scanned = new List<Type>();
            foreach (var type in SessionPublicTypes())
            {
                if (type == typeof(DebugSnapshot)) continue;
                scanned.Add(type);

                const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
                var names = new List<string>();
                foreach (var p in type.GetProperties(flags)) names.Add(p.Name);
                foreach (var f in type.GetFields(flags)) names.Add(f.Name);
                foreach (var m in type.GetMethods(flags)) names.Add(m.Name);
                foreach (var e in type.GetEvents(flags)) names.Add(e.Name);

                foreach (string name in names)
                    foreach (string banned in Forbidden)
                        Assert.IsFalse(name.IndexOf(banned, StringComparison.OrdinalIgnoreCase) >= 0,
                            $"{type.Name}.{name}은(는) 숨겨야 할 값({banned})을 드러낸다 — DebugSnapshot으로 옮겨라");
            }

            // 검사가 헛돌지 않는다는 보증: 핵심 스냅샷들이 실제로 훑였다.
            CollectionAssert.IsSubsetOf(
                new[] { typeof(GameSession), typeof(MorningReport), typeof(QuoteBoard), typeof(ShopSnapshot), typeof(BuyPreview),
                        typeof(DisplayPreview), typeof(BusinessReport), typeof(SettlementReport), typeof(NightReport), typeof(UpgradeBoard),
                        typeof(CraftPreview), typeof(RumourBoard), typeof(QuoteHistory), typeof(FuturesBoard), typeof(FuturesContractsBoard),
                        typeof(FuturesMorningNotice), typeof(FuturesReceipt) },
                scanned);
        }

        // 소문 스냅샷은 숨겨진 사건의 단서를 하나도 담지 않는다: RumourBoard/MorningReport/RumourView에서 닿는 모든 Session 타입의
        // 공개 멤버 이름과 멤버 타입 이름에 "Event"/"Linked"가 없고, RumourView는 Id/Text/IsNew뿐이다.
        [Test]
        public void Rumour_snapshots_expose_nothing_that_identifies_the_hidden_event()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            string ns = typeof(GameSession).Namespace;
            var banned = new[] { "Event", "Linked" };
            var seen = new HashSet<Type>();
            var queue = new Queue<Type>(new[] { typeof(RumourBoard), typeof(MorningReport), typeof(RumourView) });

            while (queue.Count > 0)
            {
                var type = queue.Dequeue();
                if (!seen.Add(type)) continue;

                var members = new List<KeyValuePair<string, Type>>();
                foreach (var p in type.GetProperties(flags)) members.Add(new KeyValuePair<string, Type>(p.Name, p.PropertyType));
                foreach (var f in type.GetFields(flags)) members.Add(new KeyValuePair<string, Type>(f.Name, f.FieldType));

                foreach (var member in members)
                {
                    foreach (string word in banned)
                        Assert.IsFalse(member.Key.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0, $"{type.Name}.{member.Key}은(는) 사건 단서({word})를 드러낸다");
                    foreach (var t in Unwrap(member.Value))
                    {
                        foreach (string word in banned)
                            Assert.IsFalse(t.Name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0, $"{type.Name}.{member.Key}의 타입 {t.Name}이(가) 사건 단서({word})를 드러낸다");
                        if (t.Namespace == ns) queue.Enqueue(t);
                    }
                }
            }

            Assert.IsTrue(seen.Contains(typeof(RumourDay)), "게시판 하루치까지 훑었다");
            Assert.IsTrue(seen.Contains(typeof(RaidReport)), "아침 보고의 하위 타입까지 훑었다");

            var view = new HashSet<string>();
            foreach (var p in typeof(RumourView).GetProperties(BindingFlags.Public | BindingFlags.Instance)) view.Add(p.Name + ":" + p.PropertyType.Name);
            foreach (var f in typeof(RumourView).GetFields(BindingFlags.Public | BindingFlags.Instance)) view.Add(f.Name + ":" + f.FieldType.Name);
            CollectionAssert.AreEquivalent(new[] { "Id:String", "Text:String", "IsNew:Boolean" }, view);
        }

        [Test]
        public void The_forbidden_names_really_do_exist_on_DebugSnapshot()
        {
            foreach (string name in new[] { "Danger", "Population", "MarketCash", "EquippedWeapons", "EquippedArmors", "HeldPotions",
                                            "GuildGold", "GuildProductStock", "GuildRawStock", "GuildBacklog", "PrevRawCR", "PrevProductCR",
                                            "LastProgress", "ExpectedTotalGold" })
                Assert.IsNotNull(typeof(DebugSnapshot).GetProperty(name), name);
        }

        [Test]
        public void Snapshot_members_never_carry_mutable_domain_objects()
        {
            foreach (var type in SessionPublicTypes())
            {
                const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
                var memberTypes = new List<KeyValuePair<string, Type>>();
                foreach (var p in type.GetProperties(flags)) memberTypes.Add(new KeyValuePair<string, Type>(p.Name, p.PropertyType));
                foreach (var f in type.GetFields(flags)) memberTypes.Add(new KeyValuePair<string, Type>(f.Name, f.FieldType));

                foreach (var member in memberTypes)
                    foreach (var t in Unwrap(member.Value))
                        if (t.Namespace == typeof(EconomySimulation).Namespace)
                            Assert.IsTrue(t.IsEnum, $"{type.Name}.{member.Key}이(가) Domain 타입 {t.Name}을(를) 그대로 내보낸다(열거형만 허용)");
            }
        }

        [Test]
        public void GameSession_does_not_hand_out_the_simulation()
        {
            foreach (var p in typeof(GameSession).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                Assert.AreNotEqual(typeof(EconomySimulation), p.PropertyType, p.Name);
            foreach (var f in typeof(GameSession).GetFields(BindingFlags.Public | BindingFlags.Instance))
                Assert.AreNotEqual(typeof(EconomySimulation), f.FieldType, f.Name);
        }

        [Test]
        public void Session_assembly_does_not_reference_UnityEngine()
        {
            foreach (var reference in typeof(GameSession).Assembly.GetReferencedAssemblies())
                StringAssert.DoesNotStartWith("UnityEngine", reference.Name);
        }
    }
}
