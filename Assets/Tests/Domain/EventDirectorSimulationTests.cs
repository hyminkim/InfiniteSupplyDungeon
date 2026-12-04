using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Tests.Domain
{
    // EventDirector를 EconomySimulation에 꽂아, 효과 훅 5곳이 실제 하루 순환에서 기대한 방향으로 움직이는지와
    // 명세 §5.12-3 적용 기간 표를 확인한다. 통제군은 '값이 0인 같은 사건'을 쓴다 — 난수 소비가 같아서 한 곳만 다르다.
    [TestFixture]
    public class EventDirectorSimulationTests
    {
        const int Seed = 5;

        // 2일 차에만 발생하는 사건 하나(조건 '일차 = 2', 발생 수는 항상 1). 효과는 value 배율, 통제군이면 value = 0.
        static EventDirector OneShot(int days, params (EffectKind kind, EffectTarget target, double value)[] effects)
        {
            var list = effects.Select(e => EventDirectorTests.Eff("E1", e.kind, e.target, e.value, days)).ToArray();
            return EventDirectorTests.Director(
                new[] { EventDirectorTests.Ev("E1", EventDirectorTests.DayIs(2)) },
                list,
                new[] { EventDirectorTests.Rum("R1", "E1") },
                0, 1, 0, 0);
        }

        static EconomySimulation SimWith(EventDirector director)
        {
            var sim = new EconomySimulation(NoFalseRumours(), new Random(Seed), null, null, director);
            sim.Initialize();
            return sim;
        }

        // 거짓 소문(기본 10%)은 효과 등록을 건너뛰어 이 파일의 훅 검증을 흔드니 끈다.
        static SimulationParameters NoFalseRumours()
        {
            var p = new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, RumourFalseRate = 0 };
            p.Validate();
            return p;
        }

        static int FloorQty(double x) => (int)Math.Floor(x + 1e-9);

        static EffectTarget Item(ItemId id) => EffectTarget.OfItem(id);

        // SimBots.IdleDay와 같은 하루지만, 영업 개시 직후 상태(착용 수 등)를 보고 싶을 때 쓰도록 한 걸음씩 푼다.
        static NightResult IdleDayCapturing(EconomySimulation sim, out int weaponsBeforeNight, out int armorsBeforeNight)
        {
            SimBots.ClearOverflow(sim);
            sim.OpenBusiness();
            SimBots.ClearOverflow(sim);
            weaponsBeforeNight = sim.Adventurers.EquippedWeapons;
            armorsBeforeNight = sim.Adventurers.EquippedArmors;
            return sim.EndDay();
        }

        [Test]
        public void Wiring_EventsAndEffectsTogether_IsRejected()
        {
            var director = OneShot(2, (EffectKind.MiningYield, Item(ItemId.IronOre), -0.5));

            Assert.Throws<ArgumentException>(() => new EconomySimulation(DomainTestFactory.Params(), new Random(1), null, new StubEffects(), director));
        }

        [Test]
        public void Wiring_DirectorIsTheSimulationsEffects()
        {
            var director = OneShot(2, (EffectKind.MiningYield, Item(ItemId.IronOre), -0.5));
            var sim = SimWith(director);

            Assert.AreSame(director, sim.Effects);
            Assert.AreSame(director, sim.Events);
        }

        [Test]
        public void Wiring_WithoutDirector_NothingIsAnnounced()
        {
            var sim = DomainTestFactory.Sim();
            SimBots.IdleDay(sim);

            Assert.IsNull(sim.Events);
            Assert.AreEqual(0, sim.TodayRumourSpecs.Count);
            Assert.AreEqual(0, sim.TodayEventIds.Count);
        }

        [Test]
        public void Day1_AnnouncesTheFixedEventAndRumour_AndNoEventIsActive()
        {
            var events = new[] { EventDirectorTests.Ev("EVT-000", EventDirectorTests.DayIs(1)), EventDirectorTests.Ev("E1") };
            var effects = new[]
            {
                EventDirectorTests.Eff("EVT-000", EffectKind.None, EffectTarget.OfScope(EffectScope.None), 0, 0),
                EventDirectorTests.Mine("E1", ItemId.IronOre, -0.5),
            };
            var rumours = new[] { EventDirectorTests.Rum("RUM-000", "EVT-000"), EventDirectorTests.Rum("R1", "E1") };
            var sim = SimWith(EventDirectorTests.Director(events, effects, rumours, 0, 1, 0, 0));

            CollectionAssert.AreEqual(new[] { "EVT-000" }, sim.TodayEventIds);
            CollectionAssert.AreEqual(new[] { "RUM-000" }, sim.TodayRumourSpecs.Select(r => r.Id));
            Assert.AreEqual(0, sim.Events.ActiveEvents.Count);

            SimBots.IdleDay(sim); // 2일 차 아침: 이제 선정이 돈다. EVT-000은 다시 나오지 않는다.
            CollectionAssert.AreEqual(new[] { "E1" }, sim.TodayEventIds);
            CollectionAssert.AreEqual(new[] { "R1" }, sim.TodayRumourSpecs.Select(r => r.Id));
        }

        [Test]
        public void TodayRumourSpecs_NeverCarryTwoRumoursOfEventsThatShareARumour()
        {
            // E1~E3은 R12/R23으로 이어져 있고 E4는 독립이다. 발생 수는 항상 3이라 풀이 마르지 않는 한 매일 둘 이상 뽑힌다.
            var events = new[] { EventDirectorTests.Ev("E1"), EventDirectorTests.Ev("E2"), EventDirectorTests.Ev("E3"), EventDirectorTests.Ev("E4") };
            var effects = events.Select(e => EventDirectorTests.Mine(e.Id, ItemId.IronOre, -0.1, 1)).ToArray();
            var rumours = new[]
            {
                EventDirectorTests.Rum("R12", "E1", "E2"), EventDirectorTests.Rum("R23", "E2", "E3"), EventDirectorTests.Rum("R4", "E4"),
            };
            var sim = SimWith(EventDirectorTests.Director(events, effects, rumours, 0, 0, 0, 1));

            for (int day = 2; day < 120; day++)
            {
                SimBots.IdleDay(sim);
                var picked = sim.TodayEventIds;
                var today = sim.TodayRumourSpecs;
                Assert.AreEqual(picked.Count, today.Count, $"day {day}: 사건마다 소문 하나");
                Assert.AreEqual(today.Count, today.Select(r => r.Id).Distinct().Count(), $"day {day}: 같은 소문이 두 번 올랐다");
                foreach (var rumour in today)
                    Assert.IsTrue(rumour.LinkedEventIds.Any(picked.Contains), $"day {day}: {rumour.Id}는 오늘 사건과 이어지지 않는다");
                for (int i = 0; i < picked.Count; i++)
                    for (int j = i + 1; j < picked.Count; j++)
                        Assert.IsFalse(rumours.Any(r => r.LinkedEventIds.Contains(picked[i]) && r.LinkedEventIds.Contains(picked[j])),
                            $"day {day}: {picked[i]} / {picked[j]}가 소문을 공유한다");
            }
        }

        // ── §5.12-3 적용 기간 표: L = 2 ──────────────────────────

        [Test]
        public void Duration_TwoDays_AppliesFromTheNextDay_ForExactlyTwoDays()
        {
            var test = SimWith(OneShot(2, (EffectKind.MiningYield, Item(ItemId.IronOre), -0.5)));
            var director = test.Events;

            // 하루씩 돌며 ⑤ 직후(⑦⑧⑩⑪가 읽는) 시점의 배율을 기록한다.
            var afterSelection = new Dictionary<int, double>();
            for (int day = 1; day <= 5; day++)
            {
                Assert.AreEqual(day, test.Day);
                afterSelection[day] = director.Mining(ItemId.IronOre);
                SimBots.IdleDay(test);
            }

            Assert.AreEqual(1.0, afterSelection[1], 1e-12, "1일 차 EVT-000 없음/효과 없음");
            Assert.AreEqual(1.0, afterSelection[2], 1e-12, "t: 뽑은 날은 효과가 대기 중이라 ⑦⑧⑩⑪에 적용되지 않는다");
            Assert.AreEqual(0.5, afterSelection[3], 1e-12, "t+1: 아침에 개시, 영업·야간까지 적용");
            Assert.AreEqual(0.5, afterSelection[4], 1e-12, "t+2: 차감 후 남은 기간 1, 영업·야간까지 적용");
            Assert.AreEqual(1.0, afterSelection[5], 1e-12, "t+3: 아침 차감에서 사라진다");
        }

        [Test]
        public void Duration_TwoDays_MorningMiningIsHalvedExactlyOnDaysTPlus1AndTPlus2()
        {
            var p = DomainTestFactory.Params();
            var ctrl = SimWith(OneShot(2, (EffectKind.MiningYield, Item(ItemId.IronOre), 0.0)));
            var test = SimWith(OneShot(2, (EffectKind.MiningYield, Item(ItemId.IronOre), -0.5)));
            int iron = (int)ItemId.IronOre;

            var expectedE = new Dictionary<int, double> { { 1, 1.0 }, { 2, 1.0 }, { 3, 0.5 }, { 4, 0.5 }, { 5, 1.0 } };
            for (int day = 1; day <= 5; day++)
            {
                var m = test.TodayMining;
                int expected = FloorQty(m.SupplyValue * p.MaterialRatio[iron] / p.BaseBuyPrice[iron] * expectedE[day]);
                Assert.AreEqual(expected, m.Total[iron], $"{day}일 차 아침 철광석 채굴량 (E = {expectedE[day]})");

                if (day <= 3) // 3일 차 아침까지는 두 시뮬레이션의 Supply_value가 같다(채굴량 효과는 3일 차 ①에서 처음 읽힌다).
                    Assert.AreEqual(ctrl.TodayMining.SupplyValue, m.SupplyValue, 1e-9, $"{day}일 차 Supply_value");
                if (day == 3)
                    Assert.Less(m.Total[iron], ctrl.TodayMining.Total[iron], "3일 차: 반감되어 통제군보다 적다");
                if (day <= 2)
                    Assert.AreEqual(ctrl.TodayMining.Total[iron], m.Total[iron], $"{day}일 차: 아직 영향 없음");

                SimBots.IdleDay(ctrl);
                SimBots.IdleDay(test);
            }
        }

        // ── 훅 5곳 ───────────────────────────────────────────────

        [Test]
        public void Hook_GuildOutput_ScalesTheGuildTargetStock_ThroughTheEffectsInterface()
        {
            // 원재료가 넘치게(α 크게) 해서 길드 가공이 목표 재고에만 막히게 한 뒤, 철광석 계열(철검) 목표를 2배로 올리는 효과를 비교한다.
            // 1일 차 길드 철검 재고는 전부 팔려 0이므로 필요량 = 목표 = ⌊수요 × GuildStockRatio × E^output⌋.
            var rich = new SimulationParameters { DungeonDeadlineDays = DomainTestFactory.NoDeadline, RepairDefeatEndsGame = false, RumourFalseRate = 0, CombatNoise = 0, SupplyValueAlpha = 2000.0, InitialGuildGold = 2_000_000_000L };
            var fx = new StubEffects();
            var ctrl = DomainTestFactory.Sim(1, rich, new StubEffects());
            fx.OutputBy[(int)ItemId.IronOre] = 2.0;
            var test = DomainTestFactory.Sim(1, rich, fx);

            var ctrlBusiness = ctrl.OpenBusiness();
            var testBusiness = test.OpenBusiness();

            int demand = ctrlBusiness.Market.Demand[(int)ItemId.IronSword];
            Assert.AreEqual(demand, ctrlBusiness.GuildCrafted[ItemId.IronSword], "통제군: 목표 = 수요");
            Assert.AreEqual(demand * 2, testBusiness.GuildCrafted[ItemId.IronSword], "목표 재고 ×2");
            Assert.AreEqual(ctrlBusiness.GuildCrafted[ItemId.Potion], testBusiness.GuildCrafted[ItemId.Potion], "다른 품목은 그대로");
        }

        [Test]
        public void Hook_Fatigue_MakesTheExpeditionWorseThatSameNight()
        {
            var ctrl = SimWith(OneShot(1, (EffectKind.ExpeditionFatigue, EffectTarget.OfScope(EffectScope.Expedition), 0.0)));
            var test = SimWith(OneShot(1, (EffectKind.ExpeditionFatigue, EffectTarget.OfScope(EffectScope.Expedition), 50.0))); // 피로도 ×51
            SimBots.IdleDay(ctrl);
            SimBots.IdleDay(test);

            // 2일 차에 뽑은 효과는 3일 차 아침부터 켜진다 — 2일 차 밤(⑩)에는 아직 없고 3일 차 밤에 적용된다.
            SimBots.IdleDay(ctrl);
            SimBots.IdleDay(test);
            var nightCtrl = SimBots.IdleDay(ctrl);
            var nightTest = SimBots.IdleDay(test);

            Assert.AreEqual(3, nightTest.Day);
            Assert.LessOrEqual(nightTest.Progress, nightCtrl.Progress);
            Assert.IsTrue(nightTest.Progress < nightCtrl.Progress || nightTest.PotionsUsed > nightCtrl.PotionsUsed || nightTest.Turns != nightCtrl.Turns,
                $"피로도 ×51인데 원정이 그대로다 (진격률 {nightTest.Progress} vs {nightCtrl.Progress})");
        }

        [Test]
        public void Hook_Break_BreaksEveryWornSwordThatSameNight()
        {
            var ctrl = SimWith(OneShot(1, (EffectKind.EquipmentBreakRate, Item(ItemId.IronSword), 0.0)));
            var test = SimWith(OneShot(1, (EffectKind.EquipmentBreakRate, Item(ItemId.IronSword), 100.0))); // 0.08 × 101 -> 상한 1.0
            SimBots.IdleDay(ctrl);
            SimBots.IdleDay(test);
            SimBots.IdleDay(ctrl);
            SimBots.IdleDay(test); // 3일 차 아침에 효과가 켜진다

            var nightCtrl = IdleDayCapturing(ctrl, out int ctrlWeapons, out _);
            var nightTest = IdleDayCapturing(test, out int testWeapons, out _);

            Assert.Greater(testWeapons, 0, "전제: 착용 철검이 있다");
            Assert.AreEqual(testWeapons, nightTest.WeaponsBroken, "파손율 상한 1.0 -> 전부 부서진다");
            Assert.Less(nightCtrl.WeaponsBroken, ctrlWeapons);
            Assert.Greater(nightTest.WeaponsBroken, nightCtrl.WeaponsBroken);
        }

        [Test]
        public void Hook_Inflow_RaisesTheGuildCraftingOutputThatSameDay()
        {
            var up = ItemIds.Products.Select(prod => (EffectKind.ProductInflow, Item(prod), 1.0)).ToArray();
            var zero = ItemIds.Products.Select(prod => (EffectKind.ProductInflow, Item(prod), 0.0)).ToArray();
            var ctrl = SimWith(OneShot(1, zero));
            var test = SimWith(OneShot(1, up));
            SimBots.IdleDay(ctrl);
            SimBots.IdleDay(test);
            SimBots.IdleDay(ctrl);
            SimBots.IdleDay(test);
            SimBots.IdleDay(ctrl);
            SimBots.IdleDay(test); // 3일 차 영업(효과 켜진 첫 날)

            Assert.AreEqual(3, test.LastBusiness.Day);
            Assert.Greater(ctrl.LastBusiness.GuildCrafted.Total, 0, "전제: 길드가 오늘 가공한 것이 있다");
            Assert.Greater(test.LastBusiness.GuildCrafted.Total, ctrl.LastBusiness.GuildCrafted.Total);
        }

        [Test]
        public void Ledger_StaysBalanced_WithEffectsOfEveryImplementedKindFlyingAround()
        {
            // 매일 2~3건이 끊임없이 겹치는 극단 구성으로 통화 원장 불변식을 확인한다.
            var events = new List<EventSpec>();
            var effects = new List<EffectSpec>();
            var rumours = new List<RumourSpec>();
            var specs = new (EffectKind kind, EffectTarget target, double value)[]
            {
                (EffectKind.MiningYield, Item(ItemId.IronOre), -0.5),
                (EffectKind.MiningYield, Item(ItemId.ManaStone), 1.0),
                (EffectKind.GuildOutput, Item(ItemId.Herb), 0.8),
                (EffectKind.GuildOutput, Item(ItemId.Leather), -1.0),
                (EffectKind.EquipmentBreakRate, Item(ItemId.LeatherArmor), 3.0),
                (EffectKind.ExpeditionFatigue, EffectTarget.OfScope(EffectScope.Expedition), 1.0),
                (EffectKind.ProductInflow, Item(ItemId.Potion), 2.0),
                (EffectKind.ProductInflow, Item(ItemId.Rations), -1.0),
            };
            for (int i = 0; i < specs.Length; i++)
            {
                events.Add(EventDirectorTests.Ev("E" + i));
                effects.Add(EventDirectorTests.Eff("E" + i, specs[i].kind, specs[i].target, specs[i].value, 1 + i % 3));
                rumours.Add(EventDirectorTests.Rum("R" + i, "E" + i));
            }
            var sim = SimWith(EventDirectorTests.Director(events.ToArray(), effects.ToArray(), rumours.ToArray(), 0, 0.3, 0.4, 0.3));

            for (int day = 1; day <= 150; day++)
            {
                SimBots.BuyCraftDisplayDay(sim);
                Assert.AreEqual(sim.ExpectedTotalGold, sim.TotalGold, $"{day}일 차");
            }
        }
    }
}
