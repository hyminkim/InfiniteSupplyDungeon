using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 정보공개: 오늘의 예상 수익, 주요 상품 현황(매대/보유), 상인들의 소문(3개씩 페이지).
    /// 예상 수익은 <c>DisplayDraft.TotalExpectedRevenue</c>이고, 어제 대비 증감은 어제 매출(Morning.YesterdayRevenue)이 있을 때만 계산한다.
    /// 소문은 오늘 아침 것(Morning.Day == 오늘)만 보여 준다.
    /// </summary>
    public sealed class DisclosurePanel : InfoPanel
    {
        const int PageSize = 3;

        [Serializable]
        public class ProductRow
        {
            public SkinImage icon;
            public TMP_Text itemName;
            public TMP_Text count;
            public Image gaugeFill;
        }

        [Serializable]
        public class RumourRow
        {
            public GameObject root;
            public SkinImage icon;
            public TMP_Text text;
        }

        [SerializeField] TMP_Text headerText;
        [SerializeField] TMP_Text revenueValue;
        [SerializeField] TMP_Text revenueNote;
        [Tooltip("ItemIds.Products 순서")]
        [SerializeField] ProductRow[] productRows;
        [SerializeField] TMP_Text pageText;
        [SerializeField] Button prevButton;
        [SerializeField] Button nextButton;
        [SerializeField] RumourRow[] rumourRows;
        [SerializeField] TMP_Text emptyText;

        int page;
        int pageCount = 1;
        GameSession session;
        ItemTable items;
        EventTable events;
        bool wired;

        public int Page => page;
        public int PageCount => pageCount;
        public Button PrevButton => prevButton;
        public Button NextButton => nextButton;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (prevButton != null) prevButton.onClick.AddListener(() => Turn(-1));
            if (nextButton != null) nextButton.onClick.AddListener(() => Turn(1));
        }

        void Turn(int delta)
        {
            page = Mathf.Clamp(page + delta, 0, Mathf.Max(0, pageCount - 1));
            if (session != null) Draw();
        }

        public override void Refresh(GameSession s, ItemTable itemTable, EventTable eventTable)
        {
            Wire();
            session = s;
            items = itemTable;
            events = eventTable;
            Draw();
        }

        void Draw()
        {
            if (session == null) return;
            if (headerText != null) headerText.text = "오늘 공개된 정보입니다.";

            DrawRevenue();
            DrawProducts();
            DrawRumours();
        }

        void DrawRevenue()
        {
            var draft = session.DisplayDraft;
            long expected = draft != null ? draft.TotalExpectedRevenue : 0;
            if (revenueValue != null) revenueValue.text = UiText.Gold(expected);
            if (revenueNote == null) return;

            var morning = session.Morning;
            if (morning == null)
            {
                revenueNote.text = "(첫 영업)";
            }
            else if (morning.YesterdayRevenue <= 0)
            {
                revenueNote.text = "(어제 매출 없음)";
            }
            else
            {
                long y = morning.YesterdayRevenue;
                int percent = Mathf.RoundToInt((float)((expected - y) * 100.0 / y));
                revenueNote.text = "(어제 대비 " + (percent > 0 ? "+" : percent < 0 ? "-" : "") + Math.Abs(percent) + "%)";
            }
        }

        void DrawProducts()
        {
            var shop = session.Shop;
            for (int i = 0; i < productRows.Length && i < ItemIds.Products.Length; i++)
            {
                var id = ItemIds.Products[i];
                var data = shop.ItemOf(id);
                int owned = data.OnCounter + data.InWarehouse;
                var row = productRows[i];
                if (row.icon != null) row.icon.SetKey(SkinKeys.Icon(id));
                if (row.itemName != null) row.itemName.text = NameOf(id);
                if (row.count != null) row.count.text = data.OnCounter + " / " + owned;
                if (row.gaugeFill != null) row.gaugeFill.fillAmount = owned > 0 ? Mathf.Clamp01(data.OnCounter / (float)owned) : 0f;
            }
        }

        void DrawRumours()
        {
            var morning = session.Morning;
            IReadOnlyList<RumourView> rumours = null;
            if (morning != null && morning.Day == session.Day) rumours = morning.Rumours;
            int total = rumours != null ? rumours.Count : 0;

            pageCount = Mathf.Max(1, (total + PageSize - 1) / PageSize);
            page = Mathf.Clamp(page, 0, pageCount - 1);

            if (pageText != null) pageText.text = (page + 1) + " / " + pageCount;
            if (prevButton != null) prevButton.interactable = page > 0;
            if (nextButton != null) nextButton.interactable = page < pageCount - 1;
            if (emptyText != null) emptyText.gameObject.SetActive(total == 0);

            for (int i = 0; i < rumourRows.Length; i++)
            {
                int index = page * PageSize + i;
                var row = rumourRows[i];
                bool has = index < total;
                if (row.root != null) row.root.SetActive(has);
                if (!has) continue;

                var rumour = rumours[index];
                if (row.icon != null) row.icon.SetKey(RumourBoardPanel.IconKey(rumour.Source));
                if (row.text != null) row.text.text = events != null ? events.PhraseTextOf(rumour.PhraseId) : "";
            }
        }

        string NameOf(ItemId id) => items != null ? items.DisplayNameOf(id) : id.ToString();
    }
}
