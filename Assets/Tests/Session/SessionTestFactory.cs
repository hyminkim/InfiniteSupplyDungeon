using System;
using System.Text;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // Session 테스트의 공용 픽스처.
    // 세션과 시뮬레이션을 같이 돌려준다: 세션은 sim을 노출하지 않지만, 테스트는 "도메인 쪽에서 세계를 미리 차려 놓기"(창고에 재고 넣기 등)와
    // "세션 밖에서 값이 바뀌어도 스냅샷이 그대로인가" 검증에 sim이 필요하다.
    internal sealed class Rig
    {
        public readonly GameSession Session;
        public readonly EconomySimulation Sim;
        public int ChangedCount;

        public Rig(GameSession session, EconomySimulation sim)
        {
            Session = session;
            Sim = sim;
            session.Changed += () => ChangedCount++;
        }
    }

    internal static class SessionTestFactory
    {
        public static readonly ItemId[] AllItems = (ItemId[])Enum.GetValues(typeof(ItemId));

        // 세션은 1일차 ShopOps에서 바로 시작한다(아침 보고·시세표는 ShopOps 안에서 읽는다).
        public static Rig NewRig(int seed = 1, SimulationParameters p = null, int presentationSeed = 0)
        {
            var sim = new EconomySimulation(p ?? SimulationParameters.Default, new Random(seed));
            var session = new GameSession(sim, presentationSeed);
            return new Rig(session, sim);
        }

        // 장비 없이 위험도만 큰 세계 — 매일 원정이 실패하고 습격이 난다(P_raid 기본 1.0).
        public static SimulationParameters Hostile() =>
            new SimulationParameters { InitialDanger = 100000 };

        // 창고 과적이 풀릴 때까지 아무 품목이나 버린다(정확히 필요한 만큼만).
        public static void ClearOverflow(GameSession session)
        {
            foreach (var item in AllItems)
            {
                int over = session.Shop.Warehouse.Overflow;
                if (over <= 0) break;
                int n = Math.Min(over, session.Shop.ItemOf(item).InWarehouse);
                if (n > 0) Assert.IsTrue(session.Discard(item, n).Ok);
            }
            Assert.AreEqual(0, session.Shop.Warehouse.Overflow);
        }

        // ShopOps에서 시작해 다음 날 ShopOps까지 아무것도 안 하고(과적만 비우고) 하루를 보낸다.
        public static void FinishDay(GameSession session)
        {
            Assert.AreEqual(GamePhase.ShopOps, session.Phase);
            ClearOverflow(session);
            Assert.IsTrue(session.OpenBusiness().Ok);
            Assert.IsTrue(session.Continue().Ok); // Business → Settlement
            ClearOverflow(session);
            Assert.IsTrue(session.Continue().Ok); // → Night
            Assert.IsTrue(session.Continue().Ok); // → 다음 날 ShopOps
        }

        public static void FinishDayAndOpenShop(GameSession session) => FinishDay(session);

        // 세션이 밖으로 내보내는 상태를 한 줄 문자열로 굳힌다 — "아무것도 안 바뀌었다"를 비교하는 데 쓴다.
        public static string Fingerprint(Rig rig)
        {
            var s = rig.Session;
            var sb = new StringBuilder();
            sb.Append(s.Phase).Append('|').Append(s.Day).Append('|');

            var shop = s.Shop;
            sb.Append(shop.Gold).Append('|')
              .Append(shop.Warehouse.Used).Append('/').Append(shop.Warehouse.EffectiveCapacity).Append('/').Append(shop.Warehouse.BaseCapacity)
              .Append(shop.Warehouse.Damaged).Append('|')
              .Append(shop.Counter.Used).Append('/').Append(shop.Counter.Capacity).Append('|')
              .Append(shop.Workshop.Used).Append('/').Append(shop.Workshop.Capacity).Append('|');
            foreach (var row in shop.Items) sb.Append(row.InWarehouse).Append(',').Append(row.OnCounter).Append(',').Append(row.InWorkshop).Append(',').Append(row.AverageCost).Append(';');

            foreach (var row in s.Quote.Rows) sb.Append(row.Price).Append(',').Append(row.AvailableToBuy).Append(';');

            var up = s.Upgrades;
            sb.Append(up.Repair.Damaged).Append(',').Append(up.Repair.Cost).Append(';');

            var buy = s.BuyDraft;
            if (buy != null) foreach (var l in buy.Lines) sb.Append(l.Quantity).Append(';');
            var craft = s.CraftDraft;
            if (craft != null) foreach (var l in craft.Lines) sb.Append(l.Quantity).Append(';');
            var display = s.DisplayDraft;
            if (display != null) foreach (var l in display.Lines) sb.Append(l.Target).Append(';');

            // 숨은 값도 같이 본다: 명령이 세계를 몰래 움직이지 않았는지.
            var d = s.Debug;
            sb.Append('|').Append(d.Danger).Append(',').Append(d.Population).Append(',').Append(d.MarketCash).Append(',')
              .Append(d.GuildGold).Append(',').Append(d.TotalGold);
            sb.Append('|').Append(rig.Sim.Day).Append(rig.Sim.Stage);
            return sb.ToString();
        }
    }
}
