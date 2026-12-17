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
    /// 요약 줄: 왼쪽 사용량 · 가운데 사용량 게이지 · 오른쪽 칸은 비어 있다(습격 수리비는 습격 직후 자동 결제되고, 못 내면 패배라 손상된 채 남지 않는다). 창고가 넘치면 초과 안내 줄의 [정리하기]로 창고 정리 창을 연다.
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

        [Header("요약 줄(왼쪽 사용량 · 가운데 사용량 게이지 · 오른쪽 비어 있음)")]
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

        // 배경 위 고양이 프레임 시간.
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

        public override float IllustrationFocusY => 0.5f;

        // 배경(Warehouse_main_1500, 1500x1042)은 공방과 같이 0번 레이어 기본값: 일러스트 영역 전체(상단 바 포함)를 비율 유지한 채 꽉 덮고(cover, 넘치는 쪽은 잘림) 중앙 피벗이다.
        // 고양이 프레임은 96x96(3배 도트)이고 발밑이 위에서 87px(아래에서 9/96)다. 픽셀 배율 1.04 = 배경 3.125px / 논리 도트 3.
        // 고양이는 창문 아래 나무 상자 위(아트 좌하단 기준 0.67, 0.43)에 앉고, 배경 배율을 따라 같이 커지고 작아진다. 아트 세로 가운데 근처라 중앙 cover에서 잘리지 않는다.
        protected override LayerAdjust[] DefaultLayerAdjust() => new[]
        {
            new LayerAdjust(),
            new LayerAdjust { onStage = true, stagePos = new Vector2(0.67f, 0.43f), stagePivot = new Vector2(0.5f, 9f / 96f), stagePixelScale = 1.04f },
        };

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (cleanupButton != null) cleanupButton.onClick.AddListener(OnCleanup);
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
                Set(row.averageCost, held > 0 ? UiText.GoldSpaced(data.AverageCost) : "-");
            }
        }

        void RefreshSummary(ShopSnapshot shop, WarehouseView warehouse, float fill, bool red)
        {
            if (summary == null) return;
            // UI-022: 다른 탭과 같은 3분할. 왼쪽 = 사용량 캡션 + 값(큰 수치), 가운데 = 사용량 게이지(아이콘 + 막대), 오른쪽 = 비어 있음.
            // 습격 수리비는 습격 직후 자동 결제되고 못 내면 패배라, 창고가 손상된 채 남지 않으므로 오른쪽 칸에 수리 버튼이 없다.
            summary.SetLeft("창고 사용량", warehouse.Used + " / " + warehouse.EffectiveCapacity, false);
            summary.SetMiddle(SkinKeys.IconTopbarWarehouse, "", "", fill, red);
            summary.HideExtra();
            summary.HideCta();
        }

        static void Set(TMP_Text label, string text)
        {
            if (label != null) label.text = text;
        }
    }
}
