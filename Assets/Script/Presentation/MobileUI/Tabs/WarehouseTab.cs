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
    /// 창고 탭: 위쪽 "창고 현황" 상자(게이지·초과·손상 안내)와 품목 표(전체/창고/매대/공방/평단가/비고), 아래 요약 줄.
    /// 표의 행은 재료 4종 → 완제품 4종 순서이고, 재료는 매대 "-", 완제품은 공방 "-"로 보여 준다.
    /// 요약 줄에는 CTA가 없다 — 영업 개시는 매대 탭이 맡는다. 창고가 넘치면 현황 상자의 [정리하기]로 창고 정리 창을 연다.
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
            public TMP_Text note;
        }

        [Header("현황 상자")]
        [SerializeField] TMP_Text usageText;
        [SerializeField] Image gaugeFill;
        [SerializeField] SkinImage gaugeFillSkin;
        [SerializeField] TMP_Text overflowText;
        [SerializeField] TMP_Text damagedText;
        [Tooltip("초과 안내 줄 오른쪽의 [정리하기] — 창고 정리 창을 연다")]
        [SerializeField] Button cleanupButton;

        [Tooltip("현황 상자 아래 [창고 수리 (수리비 N G)] — 창고가 손상됐을 때만 보인다")]
        [SerializeField] Button repairButton;
        [SerializeField] TMP_Text repairLabel;
        [Tooltip("수리 버튼 자리에 손상되지 않았을 때 대신 보이는 고양이(같은 칸)")]
        [SerializeField] GameObject repairCat;
        [SerializeField] SkinFrameLoop repairCatLoop;

        [Header("요약 줄")]
        [SerializeField] SummaryBar summary;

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
            if (repairButton != null) repairButton.onClick.AddListener(OnRepair);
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

            if (usageText != null) usageText.text = warehouse.Used + " / " + warehouse.EffectiveCapacity;
            float fill = warehouse.EffectiveCapacity > 0 ? warehouse.Used / (float)warehouse.EffectiveCapacity : 0f;
            bool red = warehouse.Overflow > 0 || fill >= 0.9f;
            if (gaugeFill != null) gaugeFill.fillAmount = Mathf.Clamp01(fill);
            if (gaugeFillSkin != null) gaugeFillSkin.SetKey(red ? SkinKeys.GaugeFillRed : SkinKeys.GaugeFillYellow);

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

            if (repairButton != null) repairButton.gameObject.SetActive(warehouse.Damaged);
            if (repairCat != null) repairCat.SetActive(!warehouse.Damaged); // 같은 칸을 번갈아 쓴다: 멀쩡하면 고양이, 손상되면 수리 버튼
            if (repairLabel != null && warehouse.Damaged) repairLabel.text = "창고 수리 (수리비 " + UiText.Gold(warehouse.RepairCost).Replace("G", " G") + ")";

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
                Set(row.note, material ? "원재료" : "제품");
            }
        }

        void RefreshSummary(ShopSnapshot shop, WarehouseView warehouse, float fill, bool red)
        {
            if (summary == null) return;
            summary.SetLeft("매대 진열", shop.Counter.Used + " / " + shop.Counter.Capacity, false);
            summary.SetMiddle(SkinKeys.IconTopbarWarehouse, "창고 사용량", warehouse.Used + " / " + warehouse.EffectiveCapacity, fill, red);
            summary.HideCta(); // 영업 개시는 매대 탭의 CTA가 맡는다
        }

        static void Set(TMP_Text label, string text)
        {
            if (label != null) label.text = text;
        }
    }
}
