using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.MobileUI;
using InfiniteSupplyDungeon.Session;
using NUnit.Framework;
using UnityEditor;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 빌더가 만든 실제 프리팹이 코드와 맞는지, 연구소 문구 도우미가 기획서 예시와 같은지 본다.
    public class LabTabLayoutTests
    {
        [Test]
        public void ShopOpsScreenPrefab_HasSixNavCellsAndALabTabWithThreeSubTabs()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Prefabs/UI/ShopOpsScreen.prefab");
            Assert.IsNotNull(prefab, "ShopOpsScreen 프리팹이 없다. ISD/Build Game Scene을 실행하세요.");

            var nav = prefab.GetComponentInChildren<BottomNav>(true);
            Assert.IsNotNull(nav);
            var cells = new SerializedObject(nav).FindProperty("cells");
            Assert.AreEqual(6, cells.arraySize);
            Assert.AreEqual((int)ShopTab.Lab, cells.GetArrayElementAtIndex(5).FindPropertyRelative("tab").enumValueIndex);

            var lab = prefab.GetComponentInChildren<LabTab>(true);
            Assert.IsNotNull(lab);
            Assert.AreEqual(3, lab.SubTabButtons.Length);
            var cardPrefab = new SerializedObject(lab).FindProperty("cardPrefab").objectReferenceValue;
            Assert.IsNotNull(cardPrefab, "ResearchCard 프리팹이 배선되지 않았다.");

            var screen = new SerializedObject(prefab.GetComponent<ShopOpsScreen>());
            Assert.AreEqual(6, screen.FindProperty("tabPanels").arraySize);
        }

        [Test]
        public void TradeMaterialsHaveManaStoneLast_CraftMaterialsDoNot()
        {
            Assert.AreEqual(5, ShopCatalog.TradeMaterials.Count);
            Assert.AreEqual(ItemId.ManaStone, ShopCatalog.TradeMaterials[4]);
            Assert.AreEqual(4, ShopCatalog.CraftMaterials.Count);
            CollectionAssert.DoesNotContain(ShopCatalog.CraftMaterials, ItemId.ManaStone);
        }

        [Test]
        public void LabText_FormatsDescriptionsLikeTheSpec()
        {
            Assert.AreEqual("창고 최대 용량 +20칸 (50 → 70)", LabText.Description(ResearchId.Warehouse, 50, 70));
            Assert.AreEqual("매대 진열 용량 +2칸 (10 → 12)", LabText.Description(ResearchId.Counter, 10, 12));
            Assert.AreEqual("일일 가공 횟수 +1회 (3 → 4)", LabText.Description(ResearchId.Workshop, 3, 4));
            Assert.AreEqual("선물 거래 최대 배율 +1배율 (2 → 3배율) (기능 준비 중)", LabText.Description(ResearchId.FuturesLeverage, 2.0, 3.0));
            Assert.AreEqual("선물 거래 최대 배율 +0.5배율 (2 → 2.5배율) (기능 준비 중)", LabText.Description(ResearchId.FuturesLeverage, 2.0, 2.5));
            Assert.AreEqual("선물 거래 기능 해금 (기본 2배율) (기능 준비 중)", LabText.Description(ResearchId.FuturesUnlock, 0, 2));
            Assert.AreEqual("철검 공격력 +3 (10 → 13)", LabText.Description(ResearchId.Weapon, 10, 13));
        }

        [Test]
        public void LabText_TitleAndNumbers()
        {
            var repeatable = new ResearchRow(ResearchId.Warehouse, "RND-001", ResearchTab.Expansion, 3, true, false, 5, 50, 70, false, true, DomainError.None);
            var oneShot = new ResearchRow(ResearchId.FuturesUnlock, "RND-007", ResearchTab.Contract, 0, false, false, 5, 0, 2, false, true, DomainError.None);
            Assert.AreEqual("창고 확장 Lv.3", LabText.Title(repeatable));
            Assert.AreEqual("선물 거래 해금", LabText.Title(oneShot));
            Assert.AreEqual("2", LabText.Number(2.0));
            Assert.AreEqual("2.5", LabText.Number(2.5));
            Assert.IsNotNull(LabText.Note(ResearchId.Weapon));
            Assert.IsNull(LabText.Note(ResearchId.Warehouse));
            Assert.AreEqual("창고 최대 용량 +20칸 (50 → 70)\n마석 5개 소모 (보유 12 → 7)", LabText.ConfirmBody(repeatable, 12));
        }

        [Test]
        public void SortedForTab_PutsCompletedOneShotsLast()
        {
            var rows = new[]
            {
                new ResearchRow(ResearchId.FuturesUnlock, "RND-007", ResearchTab.Contract, 1, false, true, 0, 2, 2, false, false, DomainError.ResearchCompleted),
                new ResearchRow(ResearchId.FuturesLeverage, "RND-008", ResearchTab.Contract, 0, true, false, 5, 2, 3, false, true, DomainError.None),
            };
            var board = new ResearchBoard(10, true, 2, rows);
            var sorted = LabText.SortedForTab(board, ResearchTab.Contract);
            Assert.AreEqual(ResearchId.FuturesLeverage, sorted[0].Id);
            Assert.AreEqual(ResearchId.FuturesUnlock, sorted[1].Id);
        }
    }
}
