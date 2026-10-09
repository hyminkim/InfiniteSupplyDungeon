using System;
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

        EventTable events;

        GameSession BuildSession()
        {
            var balance = AssetDatabase.LoadAssetAtPath<BalanceTable>(Folder + "BalanceTable.asset");
            var recipes = AssetDatabase.LoadAssetAtPath<RecipeTable>(Folder + "RecipeTable.asset");
            events = AssetDatabase.LoadAssetAtPath<EventTable>(Folder + "EventTable.asset");
            Assert.IsNotNull(balance);
            Assert.IsNotNull(recipes);
            Assert.IsNotNull(events);

            var simulation = new EconomySimulation(
                BalanceTableConverter.ToParameters(balance),
                new System.Random(Seed),
                RecipeTableConverter.ToRecipeBook(recipes),
                EventTableConverter.ToNewsPhrases(events),
                EventTableConverter.ToEventDefinitions(events));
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
                Assert.GreaterOrEqual(morning.Rumours.Count, 1, $"{tag}: 소문이 하나도 없다.");
                foreach (var rumour in morning.Rumours)
                {
                    Assert.That(rumour.PhraseId, Is.InRange(0, events.Phrases.Count - 1), $"{tag}: 소문 PhraseId가 EventTable 밖이다.");
                    Assert.IsFalse(events.PhraseTextOf(rumour.PhraseId).StartsWith("#"), $"{tag}: 소문 문구를 못 찾았다.");
                }

            }

            Assert.AreEqual(4, session.Day);
            Assert.AreEqual(GamePhase.ShopOps, session.Phase);
            Assert.AreEqual(3, session.RumourBoard.Days.Count, "밤이 세 번 지나 소문 게시판에 세 날이 쌓였다.");
            Assert.AreEqual(3, session.QuoteHistory.Days.Count);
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
            foreach (var rumour in morning.Rumours) text += ":" + rumour.PhraseId;
            return text;
        }
    }
}
