using System.Collections.Generic;
using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    [TestFixture]
    public class GameSessionReportTests
    {
        // 철검 10개를 매대에 올리고 약초 5개를 사서 영업까지 간다. 결산 단계에서 돌려준다.
        static Rig TradedDayRig(out long goldAtStart, out long purchaseCost)
        {
            var rig = SessionTestFactory.NewRig(startAtShopOps: false);
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 10);
            var s = rig.Session;
            Assert.IsTrue(s.Continue().Ok);
            goldAtStart = s.Shop.Gold;

            Assert.IsTrue(s.SetBuy(ItemId.Herb, 5).Ok);
            purchaseCost = s.BuyDraft.TotalCost;
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.IsTrue(s.SetDisplayMax(ItemId.IronSword).Ok);
            Assert.IsTrue(s.ConfirmDisplay().Ok);
            Assert.IsTrue(s.OpenBusiness().Ok);
            return rig;
        }

        // ── 영업 · 결산 ──────────────────────────────────────────

        [Test]
        public void Settlement_numbers_follow_the_net_profit_identity()
        {
            var rig = TradedDayRig(out long goldAtStart, out long purchaseCost);
            var s = rig.Session;
            Assert.IsTrue(s.Continue().Ok);
            var report = s.Settlement;
            var domain = rig.Sim.LastBusiness;

            Assert.AreEqual(1, report.Day);
            Assert.AreEqual(domain.Purchase.PlayerRevenue, report.Revenue);
            Assert.Greater(report.Revenue, 0, "빈 슬롯이 있는 모험가가 매대의 철검을 산다");
            Assert.AreEqual(purchaseCost, report.PurchaseCost);
            Assert.AreEqual(domain.UpkeepPaid, report.UpkeepPaid);
            Assert.AreEqual(domain.UpkeepUnpaid, report.UpkeepUnpaid);
            Assert.AreEqual(report.Revenue - report.PurchaseCost - report.UpkeepPaid, report.NetProfit);
            Assert.AreEqual(goldAtStart + report.NetProfit, report.GoldNow, "확장·연구·수리가 없었다면 골드는 순수익만큼만 변한다");
            Assert.AreEqual(s.Shop.Gold, report.GoldNow);
            Assert.AreEqual(0, report.Overflow);

            Assert.AreEqual(1, report.Crafted.Count);
            Assert.AreEqual(ItemId.Potion, report.Crafted[0].Product);
            Assert.AreEqual(5, report.Crafted[0].Quantity);
            Assert.AreEqual(5, report.Crafted[0].ToCounter + report.Crafted[0].ToWarehouse);
        }

        [Test]
        public void Purchase_cost_accumulates_over_several_confirmed_buys_and_resets_each_day()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            s.SetBuy(ItemId.Herb, 2); long first = s.BuyDraft.TotalCost; s.ConfirmBuy();
            s.SetBuy(ItemId.Leather, 3); long second = s.BuyDraft.TotalCost; s.ConfirmBuy();
            s.OpenBusiness();
            s.Continue();
            Assert.AreEqual(first + second, s.Settlement.PurchaseCost);

            s.Continue();
            s.Continue();
            s.Continue();
            s.Continue(); // → ShopOps 2일차
            Assert.AreEqual(GamePhase.ShopOps, s.Phase);
            s.OpenBusiness();
            s.Continue();
            Assert.AreEqual(0, s.Settlement.PurchaseCost);
        }

        [Test]
        public void Business_report_lists_only_the_players_own_sales_and_lives_until_the_next_shop_phase()
        {
            var rig = TradedDayRig(out _, out _);
            var s = rig.Session;

            var report = s.Business;
            Assert.IsNotNull(report);
            Assert.AreEqual(ItemIds.Products.Length, report.PlayerSold.Count);
            long sum = 0;
            foreach (var row in report.PlayerSold)
            {
                Assert.AreEqual(rig.Sim.LastBusiness.Purchase.PlayerSold[row.Product], row.Quantity);
                sum += row.Revenue;
            }
            Assert.AreEqual(sum, report.TotalRevenue);
            Assert.AreEqual(rig.Sim.LastBusiness.Purchase.PlayerRevenue, report.TotalRevenue);
            Assert.Greater(report.SoldOf(ItemId.IronSword).Quantity, 0);

            // Business → Settlement → Night → Morning → Quote 동안 유지되고, 다음 ShopOps에서 사라진다.
            for (int i = 0; i < 4; i++)
            {
                Assert.AreSame(report, s.Business, $"{s.Phase}");
                if (s.Phase == GamePhase.Settlement) SessionTestFactory.ClearOverflow(s);
                Assert.IsTrue(s.Continue().Ok);
            }
            Assert.AreEqual(GamePhase.Quote, s.Phase);
            Assert.AreSame(report, s.Business);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.ShopOps, s.Phase);
            Assert.IsNull(s.Business);
        }

        [Test]
        public void Business_is_null_before_the_first_business()
        {
            var rig = SessionTestFactory.NewRig();
            Assert.IsNull(rig.Session.Business);
            Assert.IsNull(rig.Session.Settlement);
            Assert.IsNull(rig.Session.Night);
        }

        // ── 밤 · 아침 ────────────────────────────────────────────

        [Test]
        public void Night_report_carries_the_grade_and_the_combat_rounds_only_during_the_night()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            s.OpenBusiness();
            s.Continue();
            Assert.IsNull(s.Night);
            s.Continue();

            var night = s.Night;
            var domain = rig.Sim.LastNight;
            Assert.IsNotNull(night);
            Assert.AreEqual(1, night.Day);
            Assert.AreEqual(domain.Combat.Grade, night.Grade);
            Assert.AreEqual(domain.Combat.Log.Count, night.Rounds.Count);
            for (int i = 0; i < night.Rounds.Count; i++)
            {
                var expected = domain.Combat.Log.Rounds[i];
                Assert.AreEqual(expected.Round, night.Rounds[i].Round);
                Assert.AreEqual(expected.AdventurerHp, night.Rounds[i].AdventurerHp);
                Assert.AreEqual(expected.MonsterHp, night.Rounds[i].MonsterHp);
                Assert.AreEqual(expected.PotionUsed, night.Rounds[i].PotionUsed);
            }

            s.Continue(); // → Morning
            Assert.IsNull(s.Night);
        }

        [Test]
        public void Morning_report_appears_from_day_two_and_previous_rumours_shift()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            Assert.IsNull(s.Morning, "1일차에는 어젯밤이 없다");

            SessionTestFactory.FinishDay(s);      // → Quote@2
            var day2 = s.Morning;
            Assert.IsNotNull(day2);
            Assert.AreEqual(2, day2.Day);
            Assert.AreEqual(rig.Sim.LastNight.Combat.Grade, day2.Grade);
            Assert.IsEmpty(day2.PreviousRumours, "1일차 아침에는 소문이 없었다");
            Assert.AreEqual(rig.Sim.TodayRumours.Count, day2.Rumours.Count);
            Assert.Greater(day2.Rumours.Count, 0);
            for (int i = 0; i < day2.Rumours.Count; i++)
            {
                Assert.AreEqual(rig.Sim.TodayRumours[i].PhraseId, day2.Rumours[i].PhraseId);
                Assert.AreEqual(rig.Sim.TodayRumours[i].Source, day2.Rumours[i].Source);
                Assert.IsTrue(day2.Rumours[i].IsNew);
            }

            // 같은 날 안에서는 (밤 포함) 같은 보고가 유지된다.
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreSame(day2, s.Morning);
            SessionTestFactory.ClearOverflow(s);
            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            Assert.IsTrue(s.Continue().Ok);
            Assert.AreEqual(GamePhase.Night, s.Phase);
            Assert.AreSame(day2, s.Morning, "밤에도 정보 게시판은 그날 아침 것을 보여 준다");
            Assert.IsTrue(s.Continue().Ok);

            var day3 = s.Morning;
            Assert.AreNotSame(day2, day3);
            Assert.AreEqual(3, day3.Day);
            Assert.AreEqual(day2.Rumours.Count, day3.PreviousRumours.Count);
            for (int i = 0; i < day3.PreviousRumours.Count; i++)
            {
                Assert.AreEqual(day2.Rumours[i].PhraseId, day3.PreviousRumours[i].PhraseId);
                Assert.AreEqual(day2.Rumours[i].Source, day3.PreviousRumours[i].Source);
                Assert.IsFalse(day3.PreviousRumours[i].IsNew);
            }
            foreach (var rumour in day3.Rumours) Assert.IsTrue(rumour.IsNew);
        }

        [Test]
        public void Snapshots_show_the_state_from_before_the_night_until_the_morning_reveals_the_raid()
        {
            var rig = SessionTestFactory.NewRig(p: SessionTestFactory.Hostile());
            var s = rig.Session;
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 50);
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 20);

            bool raided = false;
            for (int day = 1; day <= 60 && !raided; day++)
            {
                SessionTestFactory.ClearOverflow(s);
                Assert.IsTrue(s.OpenBusiness().Ok);
                Assert.IsTrue(s.Continue().Ok);
                SessionTestFactory.ClearOverflow(s);
                var settledShop = s.Shop;
                var settledQuote = s.Quote;
                Assert.IsTrue(s.Continue().Ok); // → Night

                var nightShop = s.Shop;
                foreach (var item in SessionTestFactory.AllItems)
                    Assert.AreEqual(settledShop.ItemOf(item).InWarehouse, nightShop.ItemOf(item).InWarehouse, $"밤에는 {item} 재고가 아직 그대로다");
                Assert.AreEqual(settledShop.Warehouse.Damaged, nightShop.Warehouse.Damaged);
                Assert.AreEqual(settledShop.Warehouse.EffectiveCapacity, nightShop.Warehouse.EffectiveCapacity);
                Assert.AreEqual(day, s.Quote.Day, "밤에는 그날 영업에 쓴 시세를 그대로 보여 준다");
                Assert.AreEqual(settledQuote.RowOf(ItemId.IronSword).Price, s.Quote.RowOf(ItemId.IronSword).Price);

                Assert.IsTrue(s.Continue().Ok); // → Morning
                var morning = s.Morning;
                var morningShop = s.Shop;
                Assert.AreEqual(day + 1, s.Quote.Day);

                if (morning.Raid.Occurred)
                {
                    raided = true;
                    Assert.Greater(morning.Raid.TotalLost, 0);
                    int sum = 0;
                    foreach (var loss in morning.Raid.Losses)
                    {
                        Assert.Greater(loss.Quantity, 0);
                        Assert.AreEqual(nightShop.ItemOf(loss.Item).InWarehouse - loss.Quantity, morningShop.ItemOf(loss.Item).InWarehouse,
                            $"{loss.Item}: 손실 보고가 정확한 수량이다");
                        sum += loss.Quantity;
                    }
                    Assert.AreEqual(sum, morning.Raid.TotalLost);
                    foreach (var item in SessionTestFactory.AllItems)
                    {
                        bool listed = false;
                        foreach (var loss in morning.Raid.Losses) listed |= loss.Item == item;
                        if (!listed) Assert.AreEqual(nightShop.ItemOf(item).InWarehouse, morningShop.ItemOf(item).InWarehouse);
                    }
                    Assert.AreEqual(morning.Raid.WarehouseNewlyDamaged, morningShop.Warehouse.Damaged && !nightShop.Warehouse.Damaged);
                    Assert.IsTrue(morningShop.Warehouse.Damaged);
                }
                else
                {
                    Assert.AreEqual(0, morning.Raid.TotalLost);
                    Assert.IsEmpty(morning.Raid.Losses);
                }

                Assert.IsTrue(s.Continue().Ok); // → Quote
                Assert.IsTrue(s.Continue().Ok); // → ShopOps
            }
            Assert.IsTrue(raided, "적대적인 세계에서 60일 안에 습격이 한 번은 있어야 한다");
        }

        // ── 업그레이드 · 디버그 ──────────────────────────────────

        [Test]
        public void Upgrade_board_reports_costs_and_the_commands_charge_exactly_that()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;

            foreach (ExpansionZone zone in System.Enum.GetValues(typeof(ExpansionZone)))
            {
                var row = s.Upgrades.ZoneOf(zone);
                Assert.AreEqual(rig.Sim.QuoteExpansion(zone, row.Step), row.NextCost);
                long gold = s.Shop.Gold;
                Assert.IsTrue(s.Expand(zone).Ok);
                Assert.AreEqual(gold - row.NextCost, s.Shop.Gold);
                Assert.AreEqual(row.Capacity + row.Step, s.Upgrades.ZoneOf(zone).Capacity);
                Assert.Greater(s.Upgrades.ZoneOf(zone).NextCost, row.NextCost, "용량이 클수록 단가가 오른다");
            }

            var research = s.Upgrades.ResearchOf(ItemId.IronSword);
            Assert.AreEqual(0, research.Level);
            Assert.AreEqual(1000, research.NextCost);
            long before = s.Shop.Gold;
            Assert.IsTrue(s.Research(ItemId.IronSword).Ok);
            Assert.AreEqual(before - 1000, s.Shop.Gold);
            Assert.AreEqual(1, s.Upgrades.ResearchOf(ItemId.IronSword).Level);
            Assert.AreEqual(4000, s.Upgrades.ResearchOf(ItemId.IronSword).NextCost);
            Assert.AreEqual(DomainError.NotAProduct, s.Research(ItemId.Herb).Error);
        }

        [Test]
        public void Commands_that_cost_gold_report_NotEnoughGold_and_change_nothing()
        {
            var rig = SessionTestFactory.NewRig(p: new SimulationParameters { InitialPlayerGold = 100 });
            var s = rig.Session;
            Assert.IsFalse(s.Upgrades.ZoneOf(ExpansionZone.Workshop).CanAfford);
            Assert.IsFalse(s.Upgrades.ResearchOf(ItemId.Potion).CanAfford);

            string before = SessionTestFactory.Fingerprint(rig);
            Assert.AreEqual(DomainError.NotEnoughGold, s.Expand(ExpansionZone.Workshop).Error);
            Assert.AreEqual(DomainError.NotEnoughGold, s.Research(ItemId.Potion).Error);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));
            Assert.AreEqual(0, rig.ChangedCount);
            Assert.AreEqual(DomainError.NothingToRepair, s.RepairWarehouse().Error);
            Assert.IsFalse(s.Upgrades.Repair.Damaged);
        }

        [Test]
        public void Repair_is_scheduled_once_and_charged()
        {
            var rig = SessionTestFactory.NewRig(p: SessionTestFactory.Hostile());
            var s = rig.Session;

            // 창고가 손상될 때까지 하루씩 넘긴다(적대적 세계는 자주 습격당한다).
            for (int day = 1; day <= 60 && !s.Shop.Warehouse.Damaged; day++)
            {
                rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 10);
                SessionTestFactory.FinishDayAndOpenShop(s);
            }
            Assert.IsTrue(s.Shop.Warehouse.Damaged, "이 시드에서 60일 안에 습격이 있어야 한다");
            var repair = s.Upgrades.Repair;
            Assert.IsTrue(repair.Damaged);
            Assert.IsFalse(repair.Scheduled);

            long gold = s.Shop.Gold;
            Assert.IsTrue(s.RepairWarehouse().Ok);
            Assert.AreEqual(gold - repair.Cost, s.Shop.Gold);
            Assert.IsTrue(s.Upgrades.Repair.Scheduled);
            Assert.IsTrue(s.Shop.Warehouse.RepairScheduled);
            Assert.AreEqual(DomainError.AlreadyScheduled, s.RepairWarehouse().Error);
        }

        [Test]
        public void Debug_snapshot_exposes_the_hidden_state_for_balancing()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;

            var d = s.Debug;
            Assert.AreEqual(rig.Sim.Dungeon.Danger, d.Danger);
            Assert.AreEqual(rig.Sim.Adventurers.Population, d.Population);
            Assert.AreEqual(rig.Sim.Adventurers.EquippedWeapons, d.EquippedWeapons);
            Assert.AreEqual(rig.Sim.Adventurers.EquippedArmors, d.EquippedArmors);
            Assert.AreEqual(rig.Sim.Adventurers.Cash, d.AdventurerCash);
            Assert.AreEqual(rig.Sim.Competitor.Cash, d.CompetitorCash);
            Assert.AreEqual(rig.Sim.EquipmentBaselineCp, d.EquipmentBaselineCp);
            Assert.IsFalse(d.HasLastCombat);
            Assert.AreEqual(EventScheduler.NoEvent, d.FiredEventId);
            Assert.AreEqual(rig.Sim.TotalGold, d.TotalGold);
            Assert.AreEqual(rig.Sim.ExpectedTotalGold, d.ExpectedTotalGold);

            SessionTestFactory.FinishDay(s);
            d = s.Debug;
            var combat = rig.Sim.LastNight.Combat;
            Assert.IsTrue(d.HasLastCombat);
            Assert.AreEqual(combat.FailChance, d.FailChance);
            Assert.AreEqual(combat.Ratio, d.Ratio);
            Assert.AreEqual(combat.CpTotal, d.CpTotal);
            Assert.AreEqual(combat.EffectiveDanger, d.EffectiveDanger);
            Assert.AreEqual(rig.Sim.LastNight.FiredEventId, d.FiredEventId);
            Assert.AreEqual(d.ExpectedTotalGold, d.TotalGold, "골드 보존");
        }
    }
}
