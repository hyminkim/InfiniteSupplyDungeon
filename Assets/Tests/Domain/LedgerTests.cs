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
            SimulationParameters.Default,
            // 수리비가 실제로 나가도록 플레이어 금고를 넉넉히, 유지비도 켠다(§5.7-3, §5.9-2).
            new SimulationParameters { InitialPlayerGold = 60000, MaintBase = 20, MaintPerSlot = 1 },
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
            // 마석 매입이 전부 막히면(쿼터 0) 발행도 없다 — 총량은 초기값 이하로만 움직인다.
            var p = new SimulationParameters { GuildQuotaRatio = 0.0, MaintBase = 10 };
            var sim = DomainTestFactory.Sim(2, p);
            for (int day = 0; day < 30; day++)
            {
                SimBots.BuyCraftDisplayDay(sim);
                Assert.AreEqual(0, sim.MagicIssuedTotal);
                Assert.LessOrEqual(sim.TotalGold, sim.InitialTotalGold);
            }
        }

        [Test]
        public void Repair_DestroysMoney_AndIsRecordedInTheLedger()
        {
            var sim = DomainTestFactory.Sim(1, new SimulationParameters { InitialMarketCash = 0, InitialGuildGold = 0 });
            sim.OpenBusiness();
            sim.EndDay(); // 장비 0 → 실패 → 습격

            Assert.IsTrue(sim.Shop.WarehouseDamaged);
            long total = sim.TotalGold;

            long cost = sim.Repair();

            Assert.AreEqual(200, cost);
            Assert.AreEqual(200, sim.RepairSpentTotal);
            Assert.AreEqual(total - 200, sim.TotalGold);
            Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold);
            Assert.IsFalse(sim.Shop.WarehouseDamaged);
        }
    }
}
