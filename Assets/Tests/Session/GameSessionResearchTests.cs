using NUnit.Framework;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Tests.Session
{
    // R&D 명령(ShopOps 전용), 연구소 보드 스냅샷, 마석이 거래 표에 들어오는 카탈로그.
    [TestFixture]
    public class GameSessionResearchTests
    {
        static Rig RigWithStones(int stones)
        {
            var rig = SessionTestFactory.NewRig();
            if (stones > 0) rig.Sim.Shop.AddToWarehouse(ItemId.ManaStone, stones);
            return rig;
        }

        [Test]
        public void Research_succeeds_in_ShopOps_fires_Changed_once_and_spends_stones()
        {
            var rig = RigWithStones(3);
            rig.ChangedCount = 0;

            var result = rig.Session.Research(ResearchId.Warehouse);

            Assert.IsTrue(result.Ok);
            Assert.AreEqual(1, rig.ChangedCount);
            Assert.AreEqual(1, rig.Session.ResearchBoard.ManaStone);
            Assert.AreEqual(70, rig.Session.Shop.Warehouse.BaseCapacity);
            Assert.AreEqual(2, rig.Session.Debug.ManaStoneResearchTotal);
            Assert.AreEqual(1, rig.Session.Debug.ResearchLevels[(int)ResearchId.Warehouse]);
        }

        [Test]
        public void Rejected_research_changes_nothing_and_does_not_fire_Changed()
        {
            var rig = RigWithStones(0);
            rig.ChangedCount = 0;
            string before = SessionTestFactory.Fingerprint(rig);

            var result = rig.Session.Research(ResearchId.Warehouse);

            Assert.IsFalse(result.Ok);
            Assert.AreEqual(DomainError.NotEnoughManaStone, result.Error);
            Assert.AreEqual(0, rig.ChangedCount);
            Assert.AreEqual(before, SessionTestFactory.Fingerprint(rig));
        }

        [Test]
        public void Research_is_rejected_outside_ShopOps()
        {
            var rig = RigWithStones(10);
            Assert.IsTrue(rig.Session.OpenBusiness().Ok); // Business

            Assert.AreEqual(DomainError.WrongStage, rig.Session.Research(ResearchId.Warehouse).Error);
            Assert.AreEqual(DomainError.WrongStage, rig.Session.CanResearch(ResearchId.Warehouse).Error);
            Assert.IsFalse(rig.Session.ResearchBoard.Rows[0].CanResearch);

            Assert.IsTrue(rig.Session.Continue().Ok); // Settlement
            Assert.AreEqual(DomainError.WrongStage, rig.Session.Research(ResearchId.Warehouse).Error);
            Assert.AreEqual(10, rig.Session.ResearchBoard.ManaStone);
        }

        [Test]
        public void Research_rejects_an_unknown_id_without_throwing()
        {
            var rig = RigWithStones(10);
            Assert.IsFalse(rig.Session.Research((ResearchId)99).Ok);
        }

        [Test]
        public void Board_lists_eight_rows_in_RND_order_with_current_and_next_values()
        {
            var rig = RigWithStones(0);
            var board = rig.Session.ResearchBoard;

            Assert.AreEqual(8, board.Rows.Count);
            for (int i = 0; i < 8; i++)
            {
                Assert.AreEqual((ResearchId)i, board.Rows[i].Id);
                Assert.AreEqual("RND-00" + (i + 1), board.Rows[i].Code);
            }

            var warehouse = board.RowOf(ResearchId.Warehouse);
            Assert.AreEqual(ResearchTab.Expansion, warehouse.Tab);
            Assert.AreEqual(0, warehouse.Level);
            Assert.AreEqual(50, warehouse.Current);
            Assert.AreEqual(70, warehouse.Next);
            Assert.AreEqual(2, warehouse.Cost);
            Assert.IsTrue(warehouse.IsRepeatable);
            Assert.IsFalse(warehouse.IsCompleted);

            var weapon = board.RowOf(ResearchId.Weapon);
            Assert.AreEqual(10, weapon.Current);
            Assert.AreEqual(20, weapon.Next);
            Assert.AreEqual(3, weapon.Cost);

            Assert.AreEqual(55, board.RowOf(ResearchId.Potion).Next);
            Assert.AreEqual(0, board.RowOf(ResearchId.FuturesUnlock).Current);
            Assert.AreEqual(2.0, board.RowOf(ResearchId.FuturesUnlock).Next, 1e-9);
            Assert.IsFalse(board.IsFuturesUnlocked);
            Assert.AreEqual(0.0, board.FuturesMaxLeverage, 1e-9);
        }

        [Test]
        public void Board_without_stones_blocks_every_row_with_NotEnoughManaStone_except_locked_ones()
        {
            var board = RigWithStones(0).Session.ResearchBoard;
            Assert.AreEqual(0, board.ManaStone);

            foreach (var row in board.Rows)
            {
                Assert.IsFalse(row.CanResearch, row.Code);
                if (row.Id == ResearchId.FuturesLeverage)
                {
                    Assert.IsTrue(row.IsLocked);
                    Assert.AreEqual(DomainError.ResearchLocked, row.Reason);
                }
                else
                {
                    Assert.IsFalse(row.IsLocked, row.Code);
                    Assert.AreEqual(DomainError.NotEnoughManaStone, row.Reason, row.Code);
                }
            }
        }

        [Test]
        public void Board_tracks_levels_completion_and_the_futures_chain()
        {
            var rig = RigWithStones(20);
            var s = rig.Session;
            Assert.IsTrue(s.Research(ResearchId.Warehouse).Ok);
            Assert.IsTrue(s.Research(ResearchId.FuturesUnlock).Ok);

            var board = s.ResearchBoard;
            var warehouse = board.RowOf(ResearchId.Warehouse);
            Assert.AreEqual(1, warehouse.Level);
            Assert.AreEqual(70, warehouse.Current);
            Assert.AreEqual(90, warehouse.Next);
            Assert.AreEqual(4, warehouse.Cost);

            var unlock = board.RowOf(ResearchId.FuturesUnlock);
            Assert.IsTrue(unlock.IsCompleted);
            Assert.AreEqual(0, unlock.Cost);
            Assert.IsFalse(unlock.CanResearch);
            Assert.AreEqual(DomainError.ResearchCompleted, unlock.Reason);

            var leverage = board.RowOf(ResearchId.FuturesLeverage);
            Assert.IsFalse(leverage.IsLocked);
            Assert.IsTrue(leverage.CanResearch);
            Assert.AreEqual(DomainError.None, leverage.Reason);
            Assert.AreEqual(2.0, leverage.Current, 1e-9);
            Assert.AreEqual(3.0, leverage.Next, 1e-9);

            Assert.IsTrue(board.IsFuturesUnlocked);
            Assert.AreEqual(2.0, board.FuturesMaxLeverage, 1e-9);
            Assert.AreEqual(13, board.ManaStone, "20 - 2 - 5");
        }

        [Test]
        public void Board_snapshot_is_not_changed_by_later_commands()
        {
            var rig = RigWithStones(10);
            var before = rig.Session.ResearchBoard;
            Assert.IsTrue(rig.Session.Research(ResearchId.Counter).Ok);

            Assert.AreEqual(10, before.ManaStone);
            Assert.AreEqual(0, before.RowOf(ResearchId.Counter).Level);
            Assert.AreEqual(20, before.RowOf(ResearchId.Counter).Current);
        }

        [Test]
        public void Counter_and_workshop_research_show_up_in_the_shop_snapshot()
        {
            var rig = RigWithStones(10);
            Assert.IsTrue(rig.Session.Research(ResearchId.Counter).Ok);
            Assert.IsTrue(rig.Session.Research(ResearchId.Workshop).Ok);

            Assert.AreEqual(30, rig.Session.Shop.Counter.Capacity);
            Assert.AreEqual(30, rig.Session.Shop.Workshop.Capacity);
        }

        [Test]
        public void Catalog_puts_the_mana_stone_last_in_trade_and_leaves_it_out_of_crafting()
        {
            Assert.AreEqual(5, ShopCatalog.TradeMaterials.Count);
            Assert.AreEqual(ItemId.ManaStone, ShopCatalog.TradeMaterials[4]);

            Assert.AreEqual(4, ShopCatalog.CraftMaterials.Count);
            CollectionAssert.DoesNotContain(ShopCatalog.CraftMaterials, ItemId.ManaStone);
            for (int i = 0; i < 4; i++) Assert.AreEqual(ShopCatalog.CraftMaterials[i], ShopCatalog.TradeMaterials[i]);
        }

        [Test]
        public void Mana_stone_can_be_bought_through_the_buy_draft_and_then_researched()
        {
            var rig = SessionTestFactory.NewRig();
            var s = rig.Session;
            var line = s.BuyDraft.Lines[4];
            Assert.AreEqual(ItemId.ManaStone, line.Material);
            Assert.Greater(line.AvailableToBuy, 1, "1일 차 시장에는 마석이 풀린다");

            Assert.IsTrue(s.SetBuy(ItemId.ManaStone, 2).Ok);
            Assert.IsTrue(s.ConfirmBuy().Ok);
            Assert.AreEqual(2, s.ResearchBoard.ManaStone);
            Assert.IsTrue(s.ResearchBoard.RowOf(ResearchId.Warehouse).CanResearch);
            Assert.IsTrue(s.Research(ResearchId.Warehouse).Ok);
            Assert.AreEqual(0, s.ResearchBoard.ManaStone);
        }

        [Test]
        public void Settlement_purchase_table_includes_the_mana_stone_row()
        {
            var rig = RigWithStones(0);
            Assert.IsTrue(rig.Session.OpenBusiness().Ok);
            Assert.IsTrue(rig.Session.Continue().Ok);

            var purchases = rig.Session.Settlement.Purchases;
            Assert.AreEqual(5, purchases.Count);
            Assert.AreEqual(ItemId.ManaStone, purchases[4].Item);
        }
    }
}
