using System;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 명세 v1.1 §1.2 / §5.10 통화 원장: 새 통화의 유일한 발행원은 길드의 마석 납품이고, 소멸은 수리비·유지비뿐이다.
    // 그 밖의 모든 이동(매입·판매·길드 매입)은 세 주머니(플레이어·길드·모험가) 사이의 이동이라 총량이 변하면 안 된다.
    [TestFixture]
    public class LedgerTests
    {
        const int Days = 120;
        static readonly int[] Seeds = { 1, 2, 3, 4, 5 };

        static SimulationParameters[] Variants() => new[]
        {
            DomainTestFactory.Params(),
            // 수리비가 실제로 나가도록 플레이어 금고를 넉넉히, 유지비도 켠다(§5.7-3, §5.9-2).
            new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialPlayerGold = 60000, MaintBase = 20, MaintPerSlot = 1 },
        };

        static void AssertLedger(EconomySimulation sim, string where)
        {
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold,
                $"{where}: Day {sim.Day} Stage {sim.Stage} total={sim.TotalGold} expected={sim.ExpectedTotalGold} " +
                $"(initial={sim.InitialTotalGold} magic={sim.MagicIssuedTotal} repair={sim.RepairSpentTotal} maint={sim.MaintPaidTotal})");
        }

        [Test]
        public void TotalGold_EqualsExpected_AfterEveryCommand_BuyCraftDisplayBot()
        {
            long repairs = 0, maint = 0;
            foreach (var p in Variants())
            foreach (int seed in Seeds)
            {
                var sim = DomainTestFactory.Sim(seed, p);
                AssertLedger(sim, "Initialize");
                for (int day = 0; day < Days; day++)
                    SimBots.BuyCraftDisplayDay(sim, () => AssertLedger(sim, "bot command"));
                repairs += sim.RepairSpentTotal;
                maint += sim.MaintPaidTotal;
            }

            Assert.Greater(repairs, 0, "수리 경로(통화 소멸)가 실제로 굴러야 이 테스트가 그 경로를 덮는다");
            Assert.Greater(maint, 0, "유지비 경로도 마찬가지");
        }

        [Test]
        public void TotalGold_EqualsExpected_AfterEveryCommand_IdlePlayer()
        {
            foreach (int seed in Seeds)
            {
                var sim = DomainTestFactory.Sim(seed);
                for (int day = 0; day < Days; day++)
                    SimBots.IdleDay(sim, () => AssertLedger(sim, "idle command"));
            }
        }

        [Test]
        public void MagicDelivery_IsTheOnlySourceOfNewMoney()
        {
            // 수리·유지비를 끈 기본 설정에서 총 통화의 증가분은 정확히 마석 발행 누적이다.
            var sim = DomainTestFactory.Sim(3);
            long previousIssued = sim.MagicIssuedTotal;
            for (int day = 0; day < 60; day++)
            {
                SimBots.BuyCraftDisplayDay(sim);
                Assert.GreaterOrEqual(sim.MagicIssuedTotal, previousIssued, "발행은 줄지 않는다");
                previousIssued = sim.MagicIssuedTotal;
                Assert.AreEqual(sim.InitialTotalGold + sim.MagicIssuedTotal - sim.RepairSpentTotal - sim.MaintPaidTotal, sim.TotalGold);
            }
            Assert.Greater(sim.MagicIssuedTotal, 0);
        }

        [Test]
        public void NoMagicDelivered_MeansTotalGoldNeverGrows()
        {
            // 마석이 아예 채굴되지 않으면(배분율 0) 납품도 발행도 없다 — 총량은 초기값 이하로만 움직인다.
            var ratio = new double[ItemIds.Count];
            ratio[(int)ItemId.IronOre] = 0.3; ratio[(int)ItemId.Leather] = 0.25; ratio[(int)ItemId.Herb] = 0.25; ratio[(int)ItemId.Foodstuff] = 0.2;
            var p = new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, MaterialRatio = ratio, MaintBase = 10 };
            var sim = DomainTestFactory.Sim(2, p);
            for (int day = 0; day < 30; day++)
            {
                SimBots.BuyCraftDisplayDay(sim);
                Assert.AreEqual(0, sim.MagicIssuedTotal);
                Assert.LessOrEqual(sim.TotalGold, sim.InitialTotalGold);
            }
        }

        [Test]
        public void Repair_IsPaidAutomaticallyAfterTheRaid_DestroysMoney_AndIsRecordedInTheLedger()
        {
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialMarketCash = 0, InitialGuildGold = 0, CombatNoise = 0 });
            sim.OpenBusiness();
            long before = sim.TotalGold;

            var night = sim.EndDay(); // 장비 0 → 실패 → 습격 → 즉시 자동 수리

            Assert.IsTrue(night.Raided);
            long cost = 10L * sim.Shop.WarehouseBaseCapacity;
            Assert.AreEqual(500, cost, "수리비 = 10 × 창고 기본 용량 50");
            Assert.AreEqual(cost, night.RepairPaid);
            Assert.IsFalse(night.Defeated);
            Assert.IsFalse(sim.IsDefeated);
            Assert.IsFalse(sim.Shop.WarehouseDamaged, "습격 직후 수리가 끝나 창고는 멀쩡하다");
            Assert.AreEqual(cost, sim.RepairSpentTotal);
            Assert.AreEqual(before - cost, sim.TotalGold);
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }

        [Test]
        public void Repair_WithTooLittleGold_MeansDefeat_AndTheWarehouseStaysDamaged_LedgerStillBalances()
        {
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, InitialMarketCash = 0, InitialGuildGold = 0, InitialPlayerGold = 499, CombatNoise = 0 });
            sim.OpenBusiness();

            var night = sim.EndDay();

            Assert.IsTrue(night.Raided);
            Assert.IsTrue(night.Defeated);
            Assert.IsTrue(sim.IsDefeated);
            Assert.AreEqual(0, night.RepairPaid);
            Assert.IsTrue(sim.Shop.WarehouseDamaged);
            Assert.AreEqual(0, sim.RepairSpentTotal);
            Assert.AreEqual(499, sim.Shop.Gold, "못 낸 수리비는 빚으로 남지 않는다");
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
        }
    }
}
