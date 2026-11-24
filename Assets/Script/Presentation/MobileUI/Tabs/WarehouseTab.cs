using System;
using System.Collections.Generic;
using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 창고 탭: 위쪽 초과·손상 안내 줄과 품목 표(전체/창고/매대/공방/평단가), 아래 요약 줄.
    /// 표의 행은 재료 4종 → 완제품 4종 순서이고, 재료는 매대 "-", 완제품은 공방 "-"로 보여 준다.
    /// 요약 줄: 왼쪽 수리비 · 가운데 사용량 게이지 · CTA [창고 수리](손상됐을 때만). 창고가 넘치면 초과 안내 줄의 [정리하기]로 창고 정리 창을 연다.
    /// </summary>
    public sealed class WarehouseTab : ShopTabView
    {
        [Serializable]
        public class Row
        {
            public SkinImage icon;
            public TMP_Text itemName;
            public TMP_Text total;
            public TMP_Text warehouse;
            public TMP_Text counter;
            public TMP_Text workshop;
            public TMP_Text averageCost;
        }

        [Header("안내 줄")]
        [SerializeField] TMP_Text overflowText;
        [SerializeField] TMP_Text damagedText;
        [Tooltip("초과 안내 줄 오른쪽의 [정리하기] — 창고 정리 창을 연다")]
        [SerializeField] Button cleanupButton;

        [Header("요약 줄(왼쪽 수리비 · 가운데 사용량 · CTA [창고 수리])")]
        [SerializeField] SummaryBar summary;
        [Tooltip("요약 줄 CTA 칸의 고양이 — 수리가 필요 없을 때만 보이고, 손상되면 [창고 수리]에 자리를 내준다")]
        [SerializeField] GameObject repairCat;
        [SerializeField] SkinFrameLoop repairCatLoop;

        [Tooltip("품목 표 틀(튜토리얼 하이라이트용)")]
        [SerializeField] RectTransform tableRect;

        [Header("표(재료 5 → 완제품 4)")]
        [SerializeField] Row[] rows;

        GameSession session;
        ItemTable items;
        bool wired;

        public RectTransform TableRect => tableRect;
        public SummaryBar Summary => summary;

        public override string IllustrationKey => SkinKeys.IllustWarehouse;

        // 창고 배경 + 바닥을 그루밍하는 고양이(8프레임 루프, 프레임 시간은 ANIMATION.json).
        public override string[] IllustrationLayerKeys { get; } =
            new[] { SkinKeys.IllustWarehouseBack, SkinKeys.IllustWarehouseCat[0] };

        // 배경 위 고양이와 수리 칸의 고양이가 같은 프레임 시간을 쓴다.
        static readonly float[] CatFrameSeconds = { 0.25f, 0.2f, 0.16f, 0.16f, 0.18f, 0.16f, 0.18f, 0.25f };

        static readonly LayerActor[] CatActors =
        {
            new LayerActor
            {
                layer = 1,
                mode = LayerActorMode.Loop,
                poses = new[] { SkinKeys.IllustWarehouseCat },
                frameSeconds = CatFrameSeconds,
            },
        };

        public override LayerActor[] IllustrationActors => CatActors;

        // 고양이 프레임은 96x96(3배 도트)이고 발밑이 위에서 87px(아래에서 9/96)다. 픽셀 배율 1.04 = 배경 3.125px / 논리 도트 3.
        // 배경은 정보·거래 탭과 같은 도트 밀도가 되게 화면 폭의 1.4배로 키우고, 고양이가 햇빛 든 바닥에 앉도록 아래쪽을 보인다.
        protected override LayerAdjust[] DefaultLayerAdjust() => new[]
        {
            new LayerAdjust { coverStage = true, stageFocusY = 0.2f, scale = 1.4f }, // 0.2: 아이패드처럼 일러스트가 낮아도(보이는 높이 ~230) 고양이가 화면 안에 남는다
            new LayerAdjust { onStage = true, stagePos = new Vector2(0.67f, 0.43f), stagePivot = new Vector2(0.5f, 9f / 96f), stagePixelScale = 1.04f },
        };

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (cleanupButton != null) cleanupButton.onClick.AddListener(OnCleanup);
            if (summary != null) summary.CtaButton.onClick.AddListener(OnRepair);
            if (repairCatLoop != null) repairCatLoop.Setup(SkinKeys.IllustWarehouseCat, CatFrameSeconds);
        }

        // 수리: 확인 창 → RepairWarehouse. 골드가 모자라면 세션이 거절하고 사유를 토스트로 보인다.
        void OnRepair()
        {
            var popup = ConfirmPopup.Instance;
            if (popup == null || session == null) return;
            var s = session;
            popup.Show("창고 수리", "수리비 " + UiText.Gold(s.Shop.Warehouse.RepairCost) + "를 내고 창고를 수리할까요?", () =>
            {
                var result = s.RepairWarehouse();
                if (result.Ok) Toast.Show("창고를 수리했습니다");
                else Toast.Show(UiText.ErrorText(result.Error));
            });
        }

        void OnCleanup() => OpenCleanup();

        void OpenCleanup()
        {
            var popup = CleanupPopup.Instance;
            if (popup != null && session != null) popup.Open(session, items);
        }

        public override void Refresh(GameSession session, ItemTable items)
        {
            Wire();
            this.session = session;
            this.items = items;
            if (session == null) return;
            var shop = session.Shop;
            var warehouse = shop.Warehouse;

            float fill = warehouse.EffectiveCapacity > 0 ? warehouse.Used / (float)warehouse.EffectiveCapacity : 0f;
            bool red = warehouse.Overflow > 0 || fill >= 0.9f;

            if (overflowText != null)
            {
                overflowText.gameObject.SetActive(warehouse.Overflow > 0);
                overflowText.text = "창고 초과 " + warehouse.Overflow + "개 — 영업 개시 전에 정리";
            }
            if (damagedText != null)
            {
                damagedText.gameObject.SetActive(warehouse.Damaged);
                if (warehouse.Damaged)
                {
                    int percent = warehouse.BaseCapacity > 0 ? Mathf.RoundToInt(warehouse.EffectiveCapacity * 100f / warehouse.BaseCapacity) : 0;
                    damagedText.text = "습격으로 손상됨: 용량 " + percent + "%";
                }
            }

            RefreshSummary(shop, warehouse, fill, red);

            for (int i = 0; i < rows.Length; i++)
            {
                var id = i < ShopCatalog.TradeMaterials.Count ? ShopCatalog.TradeMaterials[i] : ItemIds.Products[i - ShopCatalog.TradeMaterials.Count];
                bool material = i < ShopCatalog.TradeMaterials.Count;
                var data = shop.ItemOf(id);
                var row = rows[i];
                int held = data.InWarehouse + data.OnCounter + data.InWorkshop;

                if (row.icon != null) row.icon.SetKey(SkinKeys.Icon(id));
                Set(row.itemName, NameOf(items, id));
                Set(row.total, held.ToString());
                Set(row.warehouse, data.InWarehouse.ToString());
                Set(row.counter, material ? "-" : data.OnCounter.ToString());
                Set(row.workshop, material ? data.InWorkshop.ToString() : "-");
                Set(row.averageCost, held > 0 ? data.AverageCost + "G" : "-");
            }
        }

        void RefreshSummary(ShopSnapshot shop, WarehouseView warehouse, float fill, bool red)
        {
            if (summary == null) return;
            summary.SetMiddle(SkinKeys.IconTopbarWarehouse, "창고 사용량", warehouse.Used + " / " + warehouse.EffectiveCapacity, fill, red);
            // 수리비·[창고 수리]는 손상됐을 때만 보인다. 골드 부족은 누른 뒤 세션이 거절하고 토스트로 알린다.
            // CTA 칸은 번갈아 쓴다: 멀쩡하면 고양이, 손상되면 수리 버튼.
            if (repairCat != null) repairCat.SetActive(!warehouse.Damaged);
            if (warehouse.Damaged)
            {
                summary.SetLeft("수리비", UiText.Gold(warehouse.RepairCost), true);
                summary.SetCta("창고 수리 →");
                summary.SetCtaInteractable(true);
            }
            else
            {
                summary.HideLeft();
                summary.HideCta();
            }
        }

        static void Set(TMP_Text label, string text)
        {
            if (label != null) label.text = text;
        }
    }
}
