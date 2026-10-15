using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // 제작(작업장 투입) 초안: 투입 수량의 배수 내림, 줄 사이의 작업장 공유, 전부 아니면 전무의 확정, 수동 제작의 결과.
    // 기본 작업장은 가공 20회(재료 개수가 아니라 가공 횟수 단위)이고 레시피(명세 v1.1 §4.2)는 철광석 2→철검 1, 가죽 3→갑옷 1, 약초 1→포션 2, 식재료 1→식량 3이다.
    [TestFixture]
    public class GameSessionCraftTests
    {
        static Rig RigWithStock(int ore = 0, int leather = 0, int herb = 0)
        {
            var rig = SessionTestFactory.NewRig();
            if (ore > 0) rig.Sim.Shop.AddToWarehouse(ItemId.IronOre, ore);
            if (leather > 0) rig.Sim.Shop.AddToWarehouse(ItemId.Leather, leather);
            if (herb > 0) rig.Sim.Shop.AddToWarehouse(ItemId.Herb, herb);
            return rig;
        }

        [Test]
        public void Craft_draft_starts_empty_with_one_line_per_recipe()
        {
            var rig = RigWithStock(ore: 7);
            var draft = rig.Session.CraftDraft;

            Assert.AreEqual(4, draft.Lines.Count, "레시피가 있는 원재료 4종(마석은 레시피가 없다)");
            foreach (var line in draft.Lines) Assert.AreEqual(0, line.Quantity);
            var ore = draft.LineOf(ItemId.IronOre);
            Assert.AreEqual(ItemId.IronSword, ore.Product);
            Assert.AreEqual(2, ore.InputCount);
            Assert.AreEqual(7, ore.InWarehouse);
            Assert.AreEqual(0, ore.InWorkshop);
            Assert.AreEqual(6, ore.MaxQuantity, "창고 7개를 2의 배수로 내림");
            Assert.AreEqual(0, draft.WorkshopUsedAfter);
            Assert.AreEqual(rig.Session.Shop.Workshop.Capacity, draft.WorkshopCapacity);
            Assert.AreEqual(DomainError.InvalidQuantity, draft.CanConfirm.Error, "빈 초안은 확정할 수 없다");
        }

        [Test]
        public void SetCraft_rounds_down_to_a_multiple_of_the_input_count_and_clamps_to_the_maximum()
        {
            var rig = RigWithStock(ore: 7, leather: 10);
            var s = rig.Session;

            Assert.IsTrue(s.SetCraft(ItemId.IronOre, 7).Ok);
            Assert.AreEqual(6, s.CraftDraft.LineOf(ItemId.IronOre).Quantity);
            Assert.AreEqual(3, s.CraftDraft.LineOf(ItemId.IronOre).ExpectedProducts);

            Assert.IsTrue(s.SetCraft(ItemId.IronOre, 5).Ok);
            Assert.AreEqual(4, s.CraftDraft.LineOf(ItemId.IronOre).Quantity);

            Assert.IsTrue(s.SetCraft(ItemId.Leather, 100).Ok);
            Assert.AreEqual(9, s.CraftDraft.LineOf(ItemId.Leather).Quantity, "가죽 10개 → 3의 배수 9");
            Assert.AreEqual(3, s.CraftDraft.LineOf(ItemId.Leather).ExpectedProducts);

            Assert.IsTrue(s.SetCraft(ItemId.Leather, 2).Ok);
            Assert.AreEqual(0, s.CraftDraft.LineOf(ItemId.Leather).Quantity, "3개 미만은 0");
        }

        [Test]
        public void SetCraft_rejects_negatives_and_non_materials()
        {
            var rig = RigWithStock(ore: 4);
            var s = rig.Session;
            string before = SessionTestFactory.Fingerprint(rig);

            Assert.AreEqual(DomainError.InvalidQuantity, s.SetCraft(ItemId.IronOre, -1).Error);
            Assert.AreEqual(DomainError.NotAMaterial, s.SetCraft(ItemId.IronSword, 2).Error);
            Assert.AreEqual(DomainError.NotAMaterial, s.SetCraft((ItemId)99, 2).Error);
            Assert.AreEqual(DomainError.NotAMaterial, s.SetCraftMax(ItemId.Potion).Error);
            Assert.AreEqual(0, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));
        }

        [Test]
        public void Craft_lines_share_the_workshop_space()
        {
            var rig = RigWithStock(ore: 50, leather: 30);
            var s = rig.Session;
            Assert.AreEqual(20, s.Shop.Workshop.Capacity);

            Assert.IsTrue(s.SetCraftMax(ItemId.IronOre).Ok);
            Assert.AreEqual(40, s.CraftDraft.LineOf(ItemId.IronOre).Quantity, "작업장 20회를 철광석(2개/회)이 다 쓴다");
            Assert.IsTrue(s.SetCraftMax(ItemId.Leather).Ok);
            Assert.AreEqual(0, s.CraftDraft.LineOf(ItemId.Leather).Quantity, "남은 자리가 없다");

            Assert.IsTrue(s.SetCraft(ItemId.IronOre, 12).Ok); // 6회
            Assert.IsTrue(s.SetCraftMax(ItemId.Leather).Ok);
            var draft = s.CraftDraft;
            Assert.AreEqual(30, draft.LineOf(ItemId.Leather).Quantity, "가죽 30개 = 10회, 남은 14회 안에 든다");
            Assert.AreEqual(20, draft.LineOf(ItemId.IronOre).MaxQuantity, "가죽 10회를 빼고 남은 10회 → 철광석 20개");
            Assert.AreEqual(16, draft.WorkshopUsedAfter, "철광석 6회 + 가죽 10회");
            Assert.AreEqual(6, draft.LineOf(ItemId.IronOre).ExpectedProducts);
            Assert.IsTrue(draft.CanConfirm.Ok);
        }

        [Test]
        public void The_workshop_space_already_in_use_counts_against_the_maximum()
        {
            var rig = RigWithStock(ore: 30);
            rig.Sim.Shop.AddToWarehouse(ItemId.Leather, 15);
            rig.Sim.LoadWorkshop(ItemId.Leather, 5); // 세션 밖에서 이미 5회(가죽 15개) 사용
            var s = rig.Session;

            Assert.AreEqual(15, s.CraftDraft.LineOf(ItemId.Leather).InWorkshop);
            Assert.IsTrue(s.SetCraftMax(ItemId.IronOre).Ok);
            Assert.AreEqual(30, s.CraftDraft.LineOf(ItemId.IronOre).Quantity, "남은 15회 → 철광석 30개");
            Assert.AreEqual(20, s.CraftDraft.WorkshopUsedAfter);
        }

        [Test]
        public void ConfirmCraft_moves_the_draft_into_the_workshop_and_clears_it()
        {
            var rig = RigWithStock(ore: 10, leather: 9);
            var s = rig.Session;
            s.SetCraft(ItemId.IronOre, 6);
            s.SetCraft(ItemId.Leather, 9);
            rig.ChangedCount = 0;

            Assert.IsTrue(s.ConfirmCraft().Ok);
            Assert.AreEqual(1, rig.ChangedCount);
            Assert.AreEqual(6, s.Shop.ItemOf(ItemId.IronOre).InWorkshop);
            Assert.AreEqual(4, s.Shop.ItemOf(ItemId.IronOre).InWarehouse);
            Assert.AreEqual(9, s.Shop.ItemOf(ItemId.Leather).InWorkshop);
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.Leather).InWarehouse);
            Assert.AreEqual(6, s.Shop.Workshop.Used, "철광석 3회 + 가죽 3회");
            foreach (var line in s.CraftDraft.Lines) Assert.AreEqual(0, line.Quantity, "확정하면 초안은 0으로 돌아간다");
            Assert.AreEqual(15, s.CraftDraft.LineOf(ItemId.IronOre).InWorkshop + s.CraftDraft.LineOf(ItemId.Leather).InWorkshop);
        }

        [Test]
        public void ConfirmCraft_is_all_or_nothing()
        {
            var rig = RigWithStock(ore: 30, leather: 15);
            var s = rig.Session;
            s.SetCraft(ItemId.IronOre, 10);
            s.SetCraft(ItemId.Leather, 9);

            // 세션 밖에서 철광석 재고가 줄었다 — 초안은 그대로인데 재고가 모자란다.
            rig.Sim.Discard(ItemId.IronOre, 25);
            string before = SessionTestFactory.Fingerprint(rig);
            int events = rig.ChangedCount;
            Assert.AreEqual(DomainError.NotEnoughStock, s.CraftDraft.CanConfirm.Error);
            Assert.AreEqual(DomainError.NotEnoughStock, s.ConfirmCraft().Error);
            Assert.AreEqual(events, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig), "가죽도 옮기지 않았다");
            Assert.AreEqual(0, s.Shop.Workshop.Used);
        }

        [Test]
        public void ConfirmCraft_reports_WorkshopFull_when_the_space_was_taken_elsewhere()
        {
            var rig = RigWithStock(ore: 30, leather: 48);
            var s = rig.Session;
            s.SetCraft(ItemId.IronOre, 10); // 5회

            rig.Sim.LoadWorkshop(ItemId.Leather, 16); // 세션 밖에서 작업장이 16회 찼다(빈 자리 4 < 초안 5)
            string before = SessionTestFactory.Fingerprint(rig);
            int events = rig.ChangedCount;
            Assert.AreEqual(DomainError.WorkshopFull, s.CraftDraft.CanConfirm.Error);
            Assert.AreEqual(DomainError.WorkshopFull, s.ConfirmCraft().Error);
            Assert.AreEqual(events, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));
        }

        [Test]
        public void ClearCraft_and_stock_changes_pull_the_draft_back()
        {
            var rig = RigWithStock(ore: 30);
            var s = rig.Session;
            s.SetCraftMax(ItemId.IronOre);
            Assert.AreEqual(30, s.CraftDraft.LineOf(ItemId.IronOre).Quantity);

            Assert.IsTrue(s.Discard(ItemId.IronOre, 25).Ok);
            Assert.AreEqual(4, s.CraftDraft.LineOf(ItemId.IronOre).Quantity, "재고 5개 → 2의 배수 4");

            Assert.IsTrue(s.ClearCraft().Ok);
            Assert.AreEqual(0, s.CraftDraft.LineOf(ItemId.IronOre).Quantity);
        }

        [Test]
        public void Crafted_goods_arrive_in_the_warehouse_and_unloaded_stock_is_not_crafted()
        {
            var rig = RigWithStock(ore: 7, herb: 5);
            var s = rig.Session;
            s.SetCraftMax(ItemId.IronOre);   // 6개만(7의 내림)
            s.ConfirmCraft();
            Assert.AreEqual(1, s.Shop.ItemOf(ItemId.IronOre).InWarehouse);

            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            var report = s.Settlement;
            Assert.AreEqual(1, report.Crafted.Count, "약초 5개는 작업장에 넣지 않아 만들어지지 않는다");
            Assert.AreEqual(ItemId.IronSword, report.Crafted[0].Product);
            Assert.AreEqual(3, report.Crafted[0].Quantity);
            Assert.AreEqual(3, s.Shop.ItemOf(ItemId.IronSword).InWarehouse);
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.IronSword).OnCounter);
            Assert.AreEqual(5, s.Shop.ItemOf(ItemId.Herb).InWarehouse);
            Assert.AreEqual(0, s.Shop.ItemOf(ItemId.Potion).InWarehouse);
            Assert.AreEqual(0, s.Shop.Workshop.Used, "작업장은 제작으로 비워진다");
            Assert.AreEqual(1, s.Shop.ItemOf(ItemId.IronOre).InWarehouse, "투입하지 않은 1개는 그대로");
        }

        [Test]
        public void Output_count_multiplies_expected_and_crafted_products()
        {
            var rig = SessionTestFactory.NewRig();
            rig.Sim.Shop.AddToWarehouse(ItemId.Herb, 4);
            rig.Sim.Shop.AddToWarehouse(ItemId.Foodstuff, 3);
            var s = rig.Session;

            s.SetCraftMax(ItemId.Herb);
            s.SetCraftMax(ItemId.Foodstuff);
            Assert.AreEqual(4, s.CraftDraft.LineOf(ItemId.Herb).Quantity);
            Assert.AreEqual(8, s.CraftDraft.LineOf(ItemId.Herb).ExpectedProducts, "약초 1회 → 포션 2");
            Assert.AreEqual(9, s.CraftDraft.LineOf(ItemId.Foodstuff).ExpectedProducts, "식재료 1회 → 식량 3");
            Assert.AreEqual(7, s.CraftDraft.WorkshopUsedAfter, "작업장 자리는 가공 횟수(4 + 3)다");
            Assert.IsTrue(s.ConfirmCraft().Ok);

            Assert.IsTrue(s.OpenBusiness().Ok);
            Assert.IsTrue(s.Continue().Ok);
            var crafted = s.Settlement.Crafted;
            Assert.AreEqual(2, crafted.Count);
            Assert.AreEqual(8, s.Shop.ItemOf(ItemId.Potion).InWarehouse + s.Shop.ItemOf(ItemId.Potion).OnCounter);
            Assert.AreEqual(9, s.Shop.ItemOf(ItemId.Rations).InWarehouse + s.Shop.ItemOf(ItemId.Rations).OnCounter);
        }
    }
}
