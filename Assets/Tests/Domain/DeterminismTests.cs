using System;
using System.Text;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // 같은 시드 + 같은 명령열이면 같은 결과. 난수는 EndDay의 파손·습격 추첨에만 있다.
    [TestFixture]
    public class DeterminismTests
    {
        const int Days = 60;

        // 매일의 밤 결과와 아침 시세·주요 상태를 한 줄로 직렬화한다.
        static string Run(int seed, bool bot)
        {
            var sim = DomainTestFactory.Sim(seed);
            var sb = new StringBuilder();
            for (int day = 0; day < Days; day++)
            {
                var n = bot ? SimBots.BuyCraftDisplayDay(sim) : SimBots.IdleDay(sim);
                sb.Append(n.Day).Append(':').Append(n.Grade).Append(',').Append(n.Depth.ToString("R")).Append(',').Append(n.Progress.ToString("R"))
                  .Append(',').Append(n.Turns).Append(',').Append(n.PotionsUsed).Append(',').Append(n.WeaponsBroken).Append('/').Append(n.ArmorsBroken)
                  .Append(',').Append(n.Raided).Append(',').Append(n.Raid.TotalLooted).Append(',').Append(n.DangerAfter.ToString("R")).Append(" | ");
                var q = sim.CurrentQuote;
                for (int i = 0; i < ItemIds.Count; i++) sb.Append(q[(ItemId)i].Price).Append('/').Append(q[(ItemId)i].MarketStock).Append(' ');
                sb.Append("| ").Append(sim.Shop.Gold).Append(' ').Append(sim.Guild.Gold).Append(' ').Append(sim.Adventurers.Cash).Append('\n');
            }
            return sb.ToString();
        }

        [Test]
        public void SameSeed_GivesIdenticalNightsAndPrices_ForAnIdlePlayer()
        {
            Assert.AreEqual(Run(11, bot: false), Run(11, bot: false));
        }

        [Test]
        public void SameSeed_GivesIdenticalNightsAndPrices_ForAnActivePlayer()
        {
            Assert.AreEqual(Run(11, bot: true), Run(11, bot: true));
        }

        [Test]
        public void DifferentSeed_Differs()
        {
            Assert.AreNotEqual(Run(11, bot: true), Run(12, bot: true), "장비 파손 추첨이 달라 결과가 갈린다");
            Assert.AreNotEqual(Run(11, bot: false), Run(12, bot: false));
        }

        [Test]
        public void Rng_DoesNotAffectAnythingBeforeTheFirstNight()
        {
            var a = DomainTestFactory.Sim(1);
            var b = DomainTestFactory.Sim(999);
            a.Buy(ItemId.Herb, 3); b.Buy(ItemId.Herb, 3);
            var ra = a.OpenBusiness();
            var rb = b.OpenBusiness();

            Assert.AreEqual(ra.Market.PlayerRevenue, rb.Market.PlayerRevenue);
            Assert.AreEqual(a.Adventurers.Cash, b.Adventurers.Cash);
            Assert.AreEqual(a.Guild.Gold, b.Guild.Gold);
            Assert.AreEqual(a.Adventurers.EquippedWeapons, b.Adventurers.EquippedWeapons);
        }
    }
}
