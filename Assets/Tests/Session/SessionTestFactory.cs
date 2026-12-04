using System;
using System.Text;
using System.Collections.Generic;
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
        public static Rig NewRig(int seed = 1, SimulationParameters p = null, int presentationSeed = 0, bool keepStartStock = false)
        {
            var sim = new EconomySimulation(p ?? NoiseFree(), new Random(seed));
            sim.Initialize();
            if (!keepStartStock) DomainClearStartStock(sim);
            var session = new GameSession(sim, presentationSeed);
            return new Rig(session, sim);
        }

        // 기본 파라미터에서 전투 노이즈·거짓 소문만 끈 것 — 옛 검증은 "정해진 입력 → 정해진 결과"를 전제로 쓰였다.
        // 던전 노르마의 게임 오버(기한 멸망·수리비 패배 종료)도 꺼 둔다 — 이 테스트들은 며칠이든 진행할 수 있어야 한다.
        public static SimulationParameters NoiseFree() => new SimulationParameters { CombatNoise = 0, RumourFalseRate = 0, DungeonDeadlineDays = 100000, RepairDefeatEndsGame = false };

        // 플레이어 시작 재고를 버려 빈 창고에서 시작하게 한다(통화는 움직이지 않는다).
        static void DomainClearStartStock(EconomySimulation sim)
        {
            foreach (var product in ItemIds.Products)
            {
                int held = sim.Shop.WarehouseOf(product);
                if (held > 0) sim.Discard(product, held);
            }
        }

        // 사건·소문 픽스처: 1일차는 EVT-000/RUM-000, 2일차부터는 매일 정확히 사건 E1 하나가 터지고(기간 1일이라 매일 다시 후보가 된다) 그 소문 R1이 올라온다.
        // 소문 글에 자리표시자를 일부러 두 번씩 넣어 치환을 확인한다.
        public const string FixtureRumourTemplate = "{마을 이름}의 광산에서 소란이 있다더라. {가게 이름}도 조심해라. {마을 이름} 만세. {알 수 없음}";

        public static EventDirector FixtureDirector()
        {
            var events = new[]
            {
                new EventSpec("EVT-000", EventPriority.High, new[] { new EventCondition(ConditionVariable.Day, ConditionOp.Equal, 1, "일차 = 1") }),
                new EventSpec("E1", EventPriority.High, new EventCondition[0]),
            };
            var effects = new[]
            {
                new EffectSpec("EVT-000", EffectKind.None, EffectTarget.OfScope(EffectScope.None), EffectDirection.Increase, 0, 0f, ""),
                new EffectSpec("E1", EffectKind.MiningYield, EffectTarget.OfItem(ItemId.IronOre), EffectDirection.Decrease, 1, -0.1f, ""),
            };
            var rumours = new[]
            {
                new RumourSpec("RUM-000", "환영한다, {가게 이름} 주인. {마을 이름}에 온 것을.", RumourKind.Fixed, new[] { "EVT-000" }),
                new RumourSpec("R1", FixtureRumourTemplate, RumourKind.Basic, new[] { "E1" }),
            };
            return new EventDirector(events, effects, rumours, new SimulationParameters { EventCountWeights = new[] { 0.0, 1.0, 0.0, 0.0 } });
        }

        // 사건 레이어가 붙은 세션. 사건 픽스처는 FixtureDirector.
        public static Rig NewEventRig(int seed = 1, string villageName = null, string shopName = null)
        {
            var sim = new EconomySimulation(NoiseFree(), new Random(seed), null, null, FixtureDirector());
            sim.Initialize();
            DomainClearStartStock(sim);
            var session = new GameSession(sim, 0, villageName, shopName);
            return new Rig(session, sim);
        }

        // 매일 원정이 실패하고 습격이 나는 세계(P_raid 기본 1.0). 위험도만 키우면 목표 심도만 멀어질 뿐 20턴을 버티면 성공이라
        // (새 밸런스: 환경 피로도 0.04, 방어 흡수 3.75N/(3.75N+DEF)) 환경 피로도를 키워 기력이 바닥나게 한다.
        public static SimulationParameters Hostile(long playerGold = 2000) =>
            new SimulationParameters { InitialDanger = 100000, EnvFatigueRate = 0.2, InitialPlayerGold = playerGold, CombatNoise = 0, RumourFalseRate = 0, DungeonDeadlineDays = 100000, RepairDefeatEndsGame = false };

        // 위험도는 기본값 그대로 두고 환경 피로도만 키워 1일 차 원정이 기력 탈진으로 실패하고 습격이 나는 세계. 시세·물량은 기본 세계와 같은 규모다.
        public static SimulationParameters Raided(long playerGold = 2000) =>
            new SimulationParameters { EnvFatigueRate = 0.2, InitialPlayerGold = playerGold, CombatNoise = 0, RumourFalseRate = 0, DungeonDeadlineDays = 100000, RepairDefeatEndsGame = false };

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
