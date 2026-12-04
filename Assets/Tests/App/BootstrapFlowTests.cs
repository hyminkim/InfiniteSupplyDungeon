using System;
using System.Linq;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using NUnit.Framework;
using UnityEditor;

namespace InfiniteSupplyDungeon.Tests.App
{
    // GameBootstrap이 하는 조립(에셋 → 변환 → 시뮬레이션 → 세션)을 씬 없이 그대로 재현하고, GameSession 명령만으로 사흘을 끝까지 돌린다.
    public class BootstrapFlowTests
    {
        const string Folder = "Assets/Script/Data/";
        const int Seed = 20260911;

        GameSession BuildSession()
        {
            var balance = AssetDatabase.LoadAssetAtPath<BalanceTable>(Folder + "BalanceTable.asset");
            var recipes = AssetDatabase.LoadAssetAtPath<RecipeTable>(Folder + "RecipeTable.asset");
            Assert.IsNotNull(balance);
            Assert.IsNotNull(recipes);

            var content = AssetDatabase.LoadAssetAtPath<ContentTable>(Folder + "ContentTable.asset");
            Assert.IsNotNull(content);

            // GameBootstrap과 같은 조립: ContentTable -> 변환 -> EventDirector(사건·소문 선정 + 효과 배율).
            var parameters = EndlessParameters(balance);
            var specs = ContentTableConverter.Convert(content);
            var simulation = new EconomySimulation(
                parameters,
                new System.Random(Seed),
                RecipeTableConverter.ToRecipeBook(recipes),
                null,
                new EventDirector(specs.Events, specs.Effects, specs.Rumours, parameters));
            return new GameSession(simulation, Seed);
        }

        static void Ok(CommandResult result, string step)
        {
            Assert.IsTrue(result.Ok, $"{step} 거절됨: {result.Error}");
        }

        // 창고 과적이 풀릴 때까지 초과분만큼 버린다(재고가 있는 품목부터).
        static void ClearOverflow(GameSession session, string where)
        {
            for (int guard = 0; session.Shop.Warehouse.Overflow > 0; guard++)
            {
                Assert.Less(guard, 20, $"{where}: 과적이 안 풀린다.");
                int overflow = session.Shop.Warehouse.Overflow;
                foreach (var row in session.Shop.Items)
                {
                    if (row.InWarehouse <= 0) continue;
                    Ok(session.Discard(row.Item, Math.Min(overflow, row.InWarehouse)), $"{where}: Discard {row.Item}");
                    break;
                }
            }
        }

        [Test]
        public void ThreeFullDays_PlayThroughSessionCommandsOnly()
        {
            var session = BuildSession();
            Assert.AreEqual(GamePhase.ShopOps, session.Phase, "1일차는 ShopOps에서 시작한다.");
            Assert.AreEqual(1, session.Day);
            Assert.IsNull(session.Morning, "1일차에는 아침 보고가 없다.");

            for (int day = 1; day <= 3; day++)
            {
                string tag = $"Day {day}";
                Assert.AreEqual(day, session.Day, tag);

                Assert.AreEqual(GamePhase.ShopOps, session.Phase, tag);

                // 매입: 할당이 남은 재료마다 살 수 있는 만큼(창고 빈 자리가 한도다).
                foreach (var line in session.BuyDraft.Lines)
                    if (line.AvailableToBuy > 0) Ok(session.SetBuyMax(line.Material), $"{tag}: SetBuyMax {line.Material}");
                if (session.BuyDraft.CanConfirm.Ok) Ok(session.ConfirmBuy(), $"{tag}: ConfirmBuy");

                // 제작: 창고의 재료를 작업장에 넣을 수 있는 만큼.
                foreach (var line in session.CraftDraft.Lines)
                    Ok(session.SetCraftMax(line.Material), $"{tag}: SetCraftMax {line.Material}");
                if (session.CraftDraft.CanConfirm.Ok) Ok(session.ConfirmCraft(), $"{tag}: ConfirmCraft");

                // 진열: 매대를 채울 수 있는 만큼.
                foreach (var line in session.DisplayDraft.Lines)
                    Ok(session.SetDisplayMax(line.Product), $"{tag}: SetDisplayMax {line.Product}");
                if (session.DisplayDraft.CanConfirm.Ok) Ok(session.ConfirmDisplay(), $"{tag}: ConfirmDisplay");

                // 영업 개시(과적이 남았으면 거절되므로 먼저 비운다).
                ClearOverflow(session, $"{tag} ShopOps");
                Ok(session.OpenBusiness(), $"{tag}: OpenBusiness");
                Assert.AreEqual(GamePhase.Business, session.Phase, tag);
                Assert.IsNotNull(session.Business, tag);

                // Business → Settlement
                Ok(session.Continue(), $"{tag}: Business Continue");
                Assert.AreEqual(GamePhase.Settlement, session.Phase, tag);
                Assert.IsNotNull(session.Settlement, tag);

                // Settlement → Night(과적이 있으면 먼저 비운다)
                ClearOverflow(session, $"{tag} Settlement");
                Ok(session.Continue(), $"{tag}: Settlement Continue");
                Assert.AreEqual(GamePhase.Night, session.Phase, tag);
                Assert.IsNotNull(session.Night, tag);

                // Night → 다음 날 ShopOps (아침 보고는 ShopOps 안에서 읽는다)
                Ok(session.Continue(), $"{tag}: Night Continue");
                Assert.AreEqual(GamePhase.ShopOps, session.Phase, tag);
                Assert.AreEqual(day + 1, session.Day, tag);

                var morning = session.Morning;
                Assert.IsNotNull(morning, $"{tag}: 아침 보고가 없다.");
                // 하루 사건 수는 0~3개라 조용한 날(소문 0개)도 있다. 있는 소문은 텍스트가 풀려 있고 전부 새 소문이다.
                foreach (var rumour in morning.Rumours)
                {
                    Assert.IsTrue(rumour.IsNew, $"{tag}: 아침 보고의 소문은 새 소문이다.");
                    AssertResolved(rumour, tag);
                }
                Assert.AreEqual(day + 1, session.RumourBoard.Days.Count, $"{tag}: 게시판 날짜 수 = 지나간 날 + 1일차.");
            }

            Assert.AreEqual(4, session.Day);
            Assert.AreEqual(GamePhase.ShopOps, session.Phase);
            Assert.AreEqual(4, session.RumourBoard.Days.Count, "1일차 환영 소문 + 밤이 세 번 지나 쌓인 세 날.");
            Assert.AreEqual(3, session.QuoteHistory.Days.Count);
        }

        static void AssertResolved(RumourView rumour, string tag)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(rumour.Id), tag);
            Assert.IsFalse(string.IsNullOrWhiteSpace(rumour.Text), $"{tag}: {rumour.Id} 텍스트가 비었다.");
            StringAssert.DoesNotContain("{", rumour.Text, $"{tag}: {rumour.Id}에 풀리지 않은 자리표시자가 남았다.");
        }

        [Test]
        public void SixtyDays_SeededRun_BoardRumoursAreResolvedAndOnlyTheNewestDayIsNew()
        {
            var session = BuildSession();
            var board = session.RumourBoard;
            Assert.AreEqual(1, board.Days.Count, "1일차 게시판은 환영 소문 하루치다.");
            Assert.AreEqual("RUM-000", board.Days[0].Rumours.Single().Id);
            AssertResolved(board.Days[0].Rumours[0], "day 1");

            int rumourCount = 0, quietDays = 0;
            for (int day = 1; day <= 60; day++)
            {
                ClearOverflow(session, $"day {day} ShopOps");
                Ok(session.OpenBusiness(), $"day {day}: OpenBusiness");
                Ok(session.Continue(), $"day {day}: Business Continue");
                ClearOverflow(session, $"day {day} Settlement");
                Ok(session.Continue(), $"day {day}: Settlement Continue");
                Ok(session.Continue(), $"day {day}: Night Continue");

                board = session.RumourBoard;
                Assert.AreEqual(day + 1, board.Days.Count, $"day {day}: 게시판 날짜 수 = 지나간 날 + 1일차.");
                for (int i = 0; i < board.Days.Count; i++)
                {
                    bool newest = i == board.Days.Count - 1;
                    foreach (var rumour in board.Days[i].Rumours)
                    {
                        AssertResolved(rumour, $"day {day} board {i}");
                        Assert.AreEqual(newest, rumour.IsNew, $"day {day} board {i}");
                    }
                }
                var today = board.Days[board.Days.Count - 1];
                rumourCount += today.Rumours.Count;
                if (today.Rumours.Count == 0) quietDays++;
                Assert.LessOrEqual(today.Rumours.Count, 3, $"day {day}: 하루 사건은 최대 3개다.");
                CollectionAssert.AreEqual(today.Rumours.Select(r => r.Id), session.Morning.Rumours.Select(r => r.Id), $"day {day}: 아침 보고와 게시판의 오늘 소문이 같다.");
            }

            Assert.Greater(rumourCount, 0, "60일 동안 소문이 한 번도 안 올랐다.");
            Assert.Less(quietDays, 60);
        }

        [Test]
        public void SameSeed_GivesTheSameFirstMorning()
        {
            string first = PlayOneDayAndDescribeMorning();
            string second = PlayOneDayAndDescribeMorning();

            Assert.AreEqual(first, second);
        }

        string PlayOneDayAndDescribeMorning()
        {
            var session = BuildSession();
            foreach (var line in session.BuyDraft.Lines)
                if (line.AvailableToBuy > 0) Ok(session.SetBuyMax(line.Material), "SetBuyMax");
            if (session.BuyDraft.CanConfirm.Ok) Ok(session.ConfirmBuy(), "ConfirmBuy");
            ClearOverflow(session, "ShopOps");
            Ok(session.OpenBusiness(), "OpenBusiness");
            Ok(session.Continue(), "Business Continue");
            ClearOverflow(session, "Settlement");
            Ok(session.Continue(), "Settlement Continue");
            Ok(session.Continue(), "Night Continue");

            var morning = session.Morning;
            var text = morning.Grade + ":" + morning.Raid.TotalLost;
            text += ":" + string.Join("+", morning.Rumours.Select(r => r.Id + "=" + r.Text));
            return text;
        }

        // 판단: 출하 수치로 수십~수천 일을 도는 테스트라 던전 기한·수리비 패배로 게임이 끝나지 않게 복제본에서만 끈다(출하 자산은 건드리지 않는다).
        static SimulationParameters EndlessParameters(BalanceTable balance)
        {
            var copy = UnityEngine.Object.Instantiate(balance);
            var so = new SerializedObject(copy);
            so.FindProperty("dungeonDeadlineDays").intValue = 100000;
            so.FindProperty("repairDefeatEndsGame").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            var parameters = BalanceTableConverter.ToParameters(copy);
            UnityEngine.Object.DestroyImmediate(copy);
            return parameters;
        }
    }
}
