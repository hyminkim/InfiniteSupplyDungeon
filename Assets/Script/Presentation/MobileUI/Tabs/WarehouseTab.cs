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
    /// 요약 줄의 CTA가 하루의 마지막 단계다: 창고가 넘치는 동안은 "정리하기 →"(창고 정리 창), 아니면 "영업 개시 →"(확인 창 뒤 <c>OpenBusiness</c>).
    /// 확정하지 않은 매입·가공·진열 초안은 영업 개시 때 버려진다 — 확인 창이 그 사실을 알려 준다.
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

        [Header("요약 줄")]
        [SerializeField] SummaryBar summary;

        [Header("표(재료 4 → 완제품 4)")]
        [SerializeField] Row[] rows;

        GameSession session;
        ItemTable items;
        bool wired;

        public override string IllustrationKey => SkinKeys.IllustWarehouse;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (cleanupButton != null) cleanupButton.onClick.AddListener(OnCleanup);
            if (summary != null) summary.CtaButton.onClick.AddListener(OnCta);
        }

        void OnCleanup() => OpenCleanup();

        void OpenCleanup()
        {
            var popup = CleanupPopup.Instance;
            if (popup != null && session != null) popup.Open(session, items);
        }

        void OnCta()
        {
            if (session == null) return;
            if (session.Shop.Warehouse.Overflow > 0)
            {
                OpenCleanup();
                return;
            }
            var check = session.CanOpenBusiness();
            if (!check.Ok)
            {
                Toast.Show(UiText.ErrorText(check.Error));
                return;
            }

            var popup = ConfirmPopup.Instance;
            if (popup == null) return;
            popup.Show("영업 개시", BuildSummary(), OpenBusiness, "영업 개시");
        }

        // 영업 개시 확인 창의 본문: 지금 창고·공방·매대(확정된 것만)와, 버려질 초안에 대한 안내.
        string BuildSummary()
        {
            var shop = session.Shop;
            var sb = new StringBuilder();

            // 창고: 재료 + 완제품 중 0이 아닌 것
            sb.Append("<b>창고</b>  ").Append(shop.Warehouse.Used).Append(" / ").Append(shop.Warehouse.EffectiveCapacity).Append('\n');
            AppendList(sb, shop.Items, row => row.InWarehouse);

            // 공방: 재료별 투입된 수량
            sb.Append("\n<b>공방</b>  ").Append(shop.Workshop.Used).Append(" / ").Append(shop.Workshop.Capacity).Append('\n');
            AppendList(sb, shop.Items, row => row.InWorkshop);

            // 매대: 지금 진열된 것(확정한 것만)
            sb.Append("\n<b>매대</b>  ").Append(shop.Counter.Used).Append(" / ").Append(shop.Counter.Capacity).Append('\n');
            AppendList(sb, shop.Items, row => row.OnCounter);

            if (HasUnconfirmedBuyOrCraft())
                sb.Append("\n확정하지 않은 매입·가공 수량은 취소됩니다.");
            if (HasUnconfirmedDisplay())
                sb.Append("\n확정하지 않은 매대 변경은 반영되지 않습니다.");
            return sb.ToString();
        }

        void AppendList(StringBuilder sb, IReadOnlyList<ShopItemRow> rows, Func<ShopItemRow, int> pick)
        {
            var parts = new List<string>();
            foreach (var row in rows)
            {
                int quantity = pick(row);
                if (quantity > 0) parts.Add(NameOf(items, row.Item) + " " + quantity);
            }
            sb.Append(parts.Count > 0 ? string.Join(" · ", parts) : "-").Append('\n');
        }

        bool HasUnconfirmedBuyOrCraft()
        {
            var buy = session.BuyDraft;
            if (buy != null)
                foreach (var line in buy.Lines)
                    if (line.Quantity > 0) return true;
            var craft = session.CraftDraft;
            if (craft != null)
                foreach (var line in craft.Lines)
                    if (line.Quantity > 0) return true;
            return false;
        }

        bool HasUnconfirmedDisplay()
        {
            var display = session.DisplayDraft;
            if (display == null) return false;
            foreach (var line in display.Lines)
                if (line.Target != line.OnCounter) return true;
            return false;
        }

        void OpenBusiness()
        {
            if (session == null) return;
            var result = session.OpenBusiness();
            if (result.Ok) return;
            Toast.Show(UiText.ErrorText(result.Error));
            if (result.Error == DomainError.OverflowNotCleared) OpenCleanup();
        }

        public override void Refresh(GameSession session, ItemTable items, EventTable events)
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
                    damagedText.text = "습격으로 손상됨: 용량 " + percent + "%" + (warehouse.RepairScheduled ? " · 수리 예약됨" : "");
                }
            }

            RefreshSummary(shop, warehouse, fill, red);

            for (int i = 0; i < rows.Length; i++)
            {
                var id = i < ItemIds.Materials.Length ? ItemIds.Materials[i] : ItemIds.Products[i - ItemIds.Materials.Length];
                bool material = i < ItemIds.Materials.Length;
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
            if (warehouse.Overflow > 0)
            {
                summary.SetCta("정리하기 →");
                summary.SetCtaInteractable(true);
            }
            else
            {
                summary.SetCta("영업 개시 →");
                summary.SetCtaInteractable(session.CanOpenBusiness().Ok);
            }
        }

        static void Set(TMP_Text label, string text)
        {
            if (label != null) label.text = text;
        }
    }
}
