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
            var rig = SessionTestFactory.NewRig();
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 10);
            var s = rig.Session;
            goldAtStart = s.Shop.Gold;

            Assert.IsTrue(s.SetBuy(ItemId.Herb, 5).Ok);
            purchaseCost = s.BuyDraft.TotalCost;
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.IsTrue(s.SetCraftMax(ItemId.Herb).Ok);
            Assert.IsTrue(s.ConfirmCraft().Ok);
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
            Assert.AreEqual(domain.Market.PlayerRevenue, report.Revenue);
            Assert.Greater(report.Revenue, 0, "빈 슬롯이 있는 모험가가 매대의 철검을 산다");
            Assert.AreEqual(purchaseCost, report.PurchaseCost);
            Assert.AreEqual(domain.MaintPaid, report.UpkeepPaid);
            Assert.AreEqual(domain.MaintUnpaid, report.UpkeepUnpaid);
            Assert.AreEqual(0, report.OtherCost);
            Assert.AreEqual(report.Revenue - report.PurchaseCost - report.UpkeepPaid - report.OtherCost, report.NetProfit);
            Assert.AreEqual(goldAtStart + report.NetProfit, report.GoldNow, "수리가 없었다면 골드는 순수익만큼만 변한다");
            Assert.AreEqual(s.Shop.Gold, report.GoldNow);
            Assert.AreEqual(0, report.Overflow);

            Assert.AreEqual(1, report.Crafted.Count);
            Assert.AreEqual(ItemId.Potion, report.Crafted[0].Product);
            Assert.AreEqual(10, report.Crafted[0].Quantity, "약초 5회 → 포션 2개씩");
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

            s.Continue(); // → Night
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
                Assert.AreEqual(rig.Sim.LastBusiness.Market.SoldPlayer[(int)row.Product], row.Quantity);
                sum += row.Revenue;
            }
            Assert.AreEqual(sum, report.TotalRevenue);
            Assert.AreEqual(rig.Sim.LastBusiness.Market.PlayerRevenue, report.TotalRevenue);
            Assert.Greater(report.SoldOf(ItemId.IronSword).Quantity, 0);

            // Business → Settlement → Night 동안 유지되고, 다음 ShopOps에서 사라진다.
            for (int i = 0; i < 3; i++)
            {
                Assert.AreSame(report, s.Business, $"{s.Phase}");
                if (s.Phase == GamePhase.Settlement) SessionTestFactory.ClearOverflow(s);
                Assert.IsTrue(s.Continue().Ok);
            }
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
        public void Night_report_carries_the_grade_only_during_the_night_and_has_no_combat_rounds()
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
            Assert.AreEqual(domain.Day, night.Day);
            Assert.AreEqual(domain.Grade, night.Grade);
            Assert.Greater(night.Turns.Count, 0, "턴 기록이 밤 연출로 넘어온다");
            Assert.AreEqual(domain.TurnLog.Count, night.Turns.Count);
            Assert.AreEqual(domain.Turns, night.Turns.Count);
            Assert.AreEqual((float)domain.Progress, night.Turns[night.Turns.Count - 1].Advance, 1e-4f, "마지막 턴 진격률 = 원정 진격률");

            s.Continue(); // → ShopOps
            Assert.IsNull(s.Night);
        }

        [Test]
        public void Morning_report_appears_from_day_two_and_previous_rumours_shift()
        {
            var rig = SessionTestFactory.NewEventRig();
            var s = rig.Session;
            Assert.IsNull(s.Morning, "1일차에는 어젯밤이 없다");

            SessionTestFactory.FinishDay(s);      // → ShopOps@2
            var day2 = s.Morning;
            Assert.IsNotNull(day2);
            Assert.AreEqual(2, day2.Day);
            Assert.AreEqual(rig.Sim.LastNight.Grade, day2.Grade);
            Assert.AreEqual(rig.Sim.LastNight.Raided, day2.Raid.Occurred);
            Assert.AreEqual(1, day2.PreviousRumours.Count, "1일차 아침의 환영 소문이 어제 소문이다");
            Assert.AreEqual("RUM-000", day2.PreviousRumours[0].Id);
            Assert.IsFalse(day2.PreviousRumours[0].IsNew);
            Assert.AreEqual(rig.Sim.TodayRumourSpecs.Count, day2.Rumours.Count);
            Assert.Greater(day2.Rumours.Count, 0, "픽스처는 매일 사건이 정확히 하나 터진다");
            for (int i = 0; i < day2.Rumours.Count; i++)
            {
                Assert.AreEqual(rig.Sim.TodayRumourSpecs[i].Id, day2.Rumours[i].Id);
                StringAssert.DoesNotContain("{마을 이름}", day2.Rumours[i].Text);
                Assert.IsTrue(day2.Rumours[i].IsNew);
            }

            // 같은 날 안에서는 (밤 포함) 같은 보고가 유지된다.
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
                Assert.AreEqual(day2.Rumours[i].Id, day3.PreviousRumours[i].Id);
                Assert.AreEqual(day2.Rumours[i].Text, day3.PreviousRumours[i].Text);
                Assert.IsFalse(day3.PreviousRumours[i].IsNew);
            }
            foreach (var rumour in day3.Rumours) Assert.IsTrue(rumour.IsNew);
        }

        [Test]
        public void Snapshots_show_the_state_from_before_the_night_until_the_morning_reveals_the_raid()
        {
            // 소지금 100G라 습격 뒤 수리비(500G)를 못 낸다 — 창고가 손상된 채 아침 보고가 공개되는 경로를 본다.
            var rig = SessionTestFactory.NewRig(p: SessionTestFactory.Raided(100));
            var s = rig.Session;
            rig.Sim.Shop.AddToWarehouse(ItemId.IronSword, 30);
            rig.Sim.Shop.AddToWarehouse(ItemId.Potion, 10);

            bool raided = false;
            for (int day = 1; day <= 10 && !raided; day++)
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

                Assert.IsTrue(s.Continue().Ok); // → 다음 날 ShopOps (아침 보고가 공개된다)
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

            }
            Assert.IsTrue(raided, "환경 피로도가 큰 세계(Raided)의 1일 차 원정은 실패하고 P_raid = 1이라 첫 밤에 습격이 있다");
        }

        // ── 업그레이드 · 디버그 ──────────────────────────────────

        [Test]
        public void Upgrade_board_reports_the_repair_row_and_RepairWarehouse_charges_exactly_that()
        {
            var rig = SessionTestFactory.NewRig(p: SessionTestFactory.Raided(300));
            var s = rig.Session;
            var board = s.Upgrades;
            Assert.IsFalse(board.Repair.Damaged, "1일 차에는 손상이 없다");
            Assert.AreEqual(500, board.Repair.Cost, "RepairFeeBase 10 x 창고 기본 용량 50");
            Assert.IsFalse(board.Repair.CanAfford, "소지금 300G < 500G");
            Assert.AreEqual(DomainError.NothingToRepair, s.RepairWarehouse().Error);

            // 환경 피로도가 큰 세계(Raided)의 1일 차 원정은 실패하고 반드시 습격당한다 → 수리비를 못 내 둘째 날 아침 창고가 손상돼 있다.
            SessionTestFactory.FinishDay(s);
            Assert.IsTrue(s.Upgrades.Repair.Damaged);
            Assert.AreEqual(rig.Sim.Shop.RepairCost, s.Upgrades.Repair.Cost);
            rig.Sim.Shop.Earn(800); // 테스트 설정: 외부에서 돈이 생겼다
            long gold = s.Shop.Gold;
            Assert.IsTrue(s.RepairWarehouse().Ok);
            Assert.AreEqual(gold - 500, s.Shop.Gold);
            Assert.IsFalse(s.Upgrades.Repair.Damaged, "수리는 즉시 반영된다");
            Assert.IsFalse(s.Shop.Warehouse.Damaged);
            Assert.AreEqual(DomainError.NothingToRepair, s.RepairWarehouse().Error);
        }

        [Test]
        public void Repair_reports_NotEnoughGold_and_changes_nothing()
        {
            var rig = SessionTestFactory.NewRig(p: SessionTestFactory.Raided(100));
            var s = rig.Session;
            SessionTestFactory.FinishDay(s);
            Assert.IsTrue(s.Shop.Warehouse.Damaged);
            Assert.IsFalse(s.Upgrades.Repair.CanAfford);

            string before = SessionTestFactory.Fingerprint(rig);
            int events = rig.ChangedCount;
            Assert.AreEqual(DomainError.NotEnoughGold, s.RepairWarehouse().Error);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));
            Assert.AreEqual(events, rig.ChangedCount);
            Assert.IsTrue(s.Shop.Warehouse.Damaged);
        }

        [Test]
        public void Debug_snapshot_exposes_the_hidden_state_for_balancing()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;

            var d = s.Debug;
            Assert.AreEqual(rig.Sim.Dungeon.Danger, d.Danger);
            Assert.AreEqual(250.0, d.Danger);
            Assert.AreEqual(rig.Sim.Adventurers.Population, d.Population);
            Assert.AreEqual(rig.Sim.Adventurers.EquippedWeapons, d.EquippedWeapons);
            Assert.AreEqual(rig.Sim.Adventurers.EquippedArmors, d.EquippedArmors);
            Assert.AreEqual(rig.Sim.Adventurers.HeldPotion, d.HeldPotions);
            Assert.AreEqual(rig.Sim.Adventurers.Cash, d.MarketCash);
            Assert.AreEqual(rig.Sim.Guild.Gold, d.GuildGold);
            for (int i = 0; i < ItemIds.Count; i++)
            {
                Assert.AreEqual(rig.Sim.Guild.ProductStock[i], d.GuildProductStock[i]);
                Assert.AreEqual(rig.Sim.Guild.RawStock[i], d.GuildRawStock[i]);
                Assert.AreEqual(rig.Sim.Guild.Backlog[i], d.GuildBacklog[i]);
                Assert.AreEqual(rig.Sim.PrevRawCR[i], d.PrevRawCR[i]);
                Assert.AreEqual(rig.Sim.PrevProductCR[i], d.PrevProductCR[i]);
            }
            Assert.IsFalse(d.HasLastNight);
            Assert.AreEqual(rig.Sim.TotalGold, d.TotalGold);
            Assert.AreEqual(rig.Sim.ExpectedTotalGold, d.ExpectedTotalGold);
            Assert.AreEqual(rig.Sim.InitialTotalGold, d.InitialTotalGold);

            SessionTestFactory.FinishDay(s);
            d = s.Debug;
            var night = rig.Sim.LastNight;
            Assert.IsTrue(d.HasLastNight);
            Assert.AreEqual(night.Grade, d.LastGrade);
            Assert.AreEqual(night.Progress, d.LastProgress);
            Assert.AreEqual(night.DangerBefore, d.LastDangerBefore);
            Assert.AreEqual(night.DangerAfter, d.LastDangerAfter);
            Assert.AreEqual(rig.Sim.Dungeon.Danger, d.LastDangerAfter);
            Assert.AreEqual(night.Raided, d.LastRaided);
            Assert.AreEqual(d.ExpectedTotalGold, d.TotalGold, "골드 보존");
            Assert.AreEqual(rig.Sim.MagicIssuedTotal, d.MagicIssuedTotal);
        }
    }
}
