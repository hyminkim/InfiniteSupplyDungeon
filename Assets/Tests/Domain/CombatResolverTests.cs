using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    [TestFixture]
    public class CombatResolverTests
    {
        static ItemTally Equipment(int ironSword = 0, int leatherArmor = 0, int potion = 0)
        {
            var builder = new ItemTally.Builder();
            builder.Add(ItemId.IronSword, ironSword);
            builder.Add(ItemId.LeatherArmor, leatherArmor);
            builder.Add(ItemId.Potion, potion);
            return builder.Build();
        }

        [Test]
        public void Resolve_MoreEquipment_RaisesSuccessChance()
        {
            // 위험도를 파티 기본 전투력과 비슷하게 맞춰서 성공률이 상한(95)에 바로 붙지 않게 한다 —
            // 그래야 장비 보정이 실제로 성공률을 밀어 올리는지 구분할 수 있다.
            var p = DomainTestFactory.Params(dungeonInitialRisk: 1000);
            var resolver = new CombatResolver(p);

            var dungeonA = new DungeonState(p);
            var partyA = new AdventurerParty(p);
            var outcomeA = resolver.Resolve(dungeonA, partyA, ItemTally.Empty, new Random(1));

            var dungeonB = new DungeonState(p);
            var partyB = new AdventurerParty(p);
            var outcomeB = resolver.Resolve(dungeonB, partyB, Equipment(ironSword: 5), new Random(1));

            Assert.Greater(outcomeB.SuccessChancePercent, outcomeA.SuccessChancePercent);
        }

        [Test]
        public void Resolve_Casualties_NeverExceedPopulationBeforeCombat()
        {
            var p = DomainTestFactory.Params();
            var resolver = new CombatResolver(p);
            var dungeon = new DungeonState(p);
            var party = new AdventurerParty(p);
            int populationBefore = party.Population;

            var outcome = resolver.Resolve(dungeon, party, ItemTally.Empty, new Random(42));

            Assert.LessOrEqual(outcome.Casualties, populationBefore);
        }

        [Test]
        public void Resolve_ResourceInflow_NeverExceedsDungeonResources()
        {
            var p = DomainTestFactory.Params(dungeonInitialResources: 5);
            var resolver = new CombatResolver(p);
            var dungeon = new DungeonState(p);
            var party = new AdventurerParty(p);

            var outcome = resolver.Resolve(dungeon, party, ItemTally.Empty, new Random(7));

            Assert.LessOrEqual(outcome.TotalResourceInflow, 5);
        }

        [Test]
        public void Resolve_ResourceInflowTotal_ExactlyMatchesDungeonExtraction()
        {
            var p = DomainTestFactory.Params();
            var resolver = new CombatResolver(p);
            var dungeon = new DungeonState(p);
            var party = new AdventurerParty(p);
            int resourcesBefore = dungeon.Resources;

            var outcome = resolver.Resolve(dungeon, party, ItemTally.Empty, new Random(99));

            int actualExtracted = resourcesBefore - dungeon.Resources;
            Assert.AreEqual(actualExtracted, outcome.TotalResourceInflow);
        }

        [Test]
        public void Resolve_ResourceInflow_ProductSlotsAreZero()
        {
            var p = DomainTestFactory.Params();
            var resolver = new CombatResolver(p);
            var dungeon = new DungeonState(p);
            var party = new AdventurerParty(p);

            var outcome = resolver.Resolve(dungeon, party, ItemTally.Empty, new Random(3));

            foreach (var product in ItemIds.Products)
                Assert.AreEqual(0, outcome.ResourceInflow[product], $"{product} 칸에 채취량이 들어갔다.");
        }

        [Test]
        public void Resolve_OnFailure_RaidIsTriggered()
        {
            var p = DomainTestFactory.Params();
            var resolver = new CombatResolver(p);
            var dungeon = new DungeonState(p);
            var party = new AdventurerParty(p);

            var outcome = resolver.Resolve(dungeon, party, ItemTally.Empty, FixedRandom.AlwaysRoll(99));

            Assert.IsFalse(outcome.Succeeded);
            Assert.IsTrue(outcome.RaidTriggered);
        }

        [Test]
        public void Resolve_WipedOutParty_NoExceptionZeroCasualtiesZeroYield()
        {
            var p = DomainTestFactory.Params();
            var resolver = new CombatResolver(p);
            var dungeon = new DungeonState(p);
            var party = new AdventurerParty(0, 100, 0);

            CombatOutcome outcome = default;
            Assert.DoesNotThrow(() => outcome = resolver.Resolve(dungeon, party, ItemTally.Empty, new Random(1)));
            Assert.AreEqual(0, outcome.Casualties);
            Assert.AreEqual(0, outcome.TotalResourceInflow);
        }

        [Test]
        public void Resolve_SameSeedTwice_ProducesIdenticalResults()
        {
            var p = DomainTestFactory.Params();

            var resolverA = new CombatResolver(p);
            var dungeonA = new DungeonState(p);
            var partyA = new AdventurerParty(p);
            var outcomeA = resolverA.Resolve(dungeonA, partyA, ItemTally.Empty, new Random(2026));

            var resolverB = new CombatResolver(p);
            var dungeonB = new DungeonState(p);
            var partyB = new AdventurerParty(p);
            var outcomeB = resolverB.Resolve(dungeonB, partyB, ItemTally.Empty, new Random(2026));

            Assert.AreEqual(outcomeA.Succeeded, outcomeB.Succeeded);
            Assert.AreEqual(outcomeA.Casualties, outcomeB.Casualties);
            Assert.AreEqual(outcomeA.TotalResourceInflow, outcomeB.TotalResourceInflow);
            Assert.AreEqual(outcomeA.SuccessChancePercent, outcomeB.SuccessChancePercent);
            Assert.AreEqual(dungeonA.Resources, dungeonB.Resources);
            Assert.AreEqual(partyA.Population, partyB.Population);
        }

        [Test]
        public void Resolve_FixedSuccessVsFailure_AppliesDifferentCasualtyRate()
        {
            // 성공률을 상한(95)에 붙이지 않아야 (100 - chance) 항이 0이 아니게 남아
            // 성공/실패 계수 차이가 사상자 수 차이로 드러난다.
            var p = DomainTestFactory.Params(dungeonInitialRisk: 1000);
            var resolver = new CombatResolver(p);

            var dungeonSuccess = new DungeonState(p);
            var partySuccess = new AdventurerParty(p);
            var outcomeSuccess = resolver.Resolve(dungeonSuccess, partySuccess, ItemTally.Empty, FixedRandom.AlwaysRoll(0));

            var dungeonFailure = new DungeonState(p);
            var partyFailure = new AdventurerParty(p);
            var outcomeFailure = resolver.Resolve(dungeonFailure, partyFailure, ItemTally.Empty, FixedRandom.AlwaysRoll(99));

            Assert.IsTrue(outcomeSuccess.Succeeded);
            Assert.IsFalse(outcomeFailure.Succeeded);
            // 성공/실패 계수(CasualtyPercentOnSuccess=20 vs CasualtyPercentOnFailure=60)가 다르므로
            // 같은 조건에서 실패 쪽 사상자가 성공 쪽보다 많거나 같아야 한다.
            Assert.GreaterOrEqual(outcomeFailure.Casualties, outcomeSuccess.Casualties);
        }
    }
}
