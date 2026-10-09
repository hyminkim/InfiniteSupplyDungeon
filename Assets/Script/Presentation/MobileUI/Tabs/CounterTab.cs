using System.Collections.Generic;
using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 매대 탭: 완제품 4종 진열 카드. 슬라이더 범위는 (창고 재고 + 지금 매대 수량), 값은 세션이 매대 빈 자리로 붙잡은 목표 수량이다.
    /// 매대 용량을 넘기는 것은 불가능하다 — 세션이 붙잡으므로 요약 줄은 "가득 참"만 알려 준다. CTA는 영업 개시다.
    /// 창고가 넘친 동안(습격으로 용량이 줄었을 때)에는 CTA가 "정리하기 →"로 바뀌어 창고 정리 창을 연다.
    /// </summary>
    public sealed class CounterTab : ShopTabView
    {
        [Tooltip("ItemIds.Products 순서")]
        [SerializeField] QuantityCard[] cards;
        [SerializeField] SummaryBar summary;

        GameSession session;
        ItemTable items;
        bool wired;

        public override string IllustrationKey => SkinKeys.IllustCounter;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            for (int i = 0; i < cards.Length && i < ItemIds.Products.Length; i++)
            {
                var product = ItemIds.Products[i];
                cards[i].ValueRequested += v => OnValue(product, v);
                cards[i].MaxRequested += () => OnMax(product);
            }
            if (summary != null) summary.CtaButton.onClick.AddListener(OnCta);
        }

        void OnValue(ItemId product, int value)
        {
            if (session == null) return;
            var result = session.SetDisplay(product, value);
            if (!result.Ok) Fail(result);
        }

        void OnMax(ItemId product)
        {
            if (session == null) return;
            var result = session.SetDisplayMax(product);
            if (!result.Ok) Fail(result);
        }

        void Fail(CommandResult result)
        {
            Toast.Show(UiText.ErrorText(result.Error));
            Redraw();
        }

        public override void Refresh(GameSession s, ItemTable itemTable, EventTable events)
        {
            Wire();
            session = s;
            items = itemTable;
            Redraw();
        }

        void Redraw()
        {
            if (session == null) return;
            var draft = session.DisplayDraft;
            if (draft == null) return;

            for (int i = 0; i < cards.Length && i < ItemIds.Products.Length; i++)
            {
                var product = ItemIds.Products[i];
                var line = draft.LineOf(product);
                var card = cards[i];
                int owned = line.InWarehouse + line.OnCounter;

                card.Configure(SkinKeys.Tile(product), NameOf(items, product));
                card.SetDescription(DescriptionOf(items, product));
                card.SetMiddle(SkinKeys.IconTopbarWarehouse, "보유 수량", owned.ToString());
                card.SetCaption("진열 수량");
                card.SetRange(owned, 1);
                card.SetValue(line.Target);
                card.SetFooter("매대 최대", line.MaxTarget.ToString());
            }

            if (summary != null)
            {
                summary.SetLeft("선택된 진열 수량", draft.CounterUsedAfter + " / " + draft.CounterCapacity, false);

                var shop = session.Shop;
                if (shop.Warehouse.Overflow > 0)
                    summary.SetMiddle(SkinKeys.IconWarning, "창고 초과분을 먼저 정리하세요", "", -1f, false);
                else if (draft.CounterCapacity > 0 && draft.CounterUsedAfter >= draft.CounterCapacity)
                    summary.SetMiddle(SkinKeys.IconWarning, "매대가 가득 찼습니다", "", -1f, false);
                else
                    summary.HideMiddle();

                if (shop.Warehouse.Overflow > 0)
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

        string BuildSummary()
        {
            var shop = session.Shop;
            var display = session.DisplayDraft;
            var sb = new StringBuilder();

            // 창고: 재료 + 완제품 중 0이 아닌 것
            sb.Append("<b>창고</b>  ").Append(shop.Warehouse.Used).Append(" / ").Append(shop.Warehouse.EffectiveCapacity).Append('\n');
            AppendList(sb, shop.Items, row => row.InWarehouse);

            // 공방: 재료별 투입된 수량
            sb.Append("\n<b>공방</b>  ").Append(shop.Workshop.Used).Append(" / ").Append(shop.Workshop.Capacity).Append('\n');
            AppendList(sb, shop.Items, row => row.InWorkshop);

            // 매대: 진열 목표(초안 반영 후)
            sb.Append("\n<b>매대</b>  ").Append(display.CounterUsedAfter).Append(" / ").Append(display.CounterCapacity).Append('\n');
            var counter = new List<string>();
            foreach (var line in display.Lines)
                if (line.Target > 0) counter.Add(NameOf(items, line.Product) + " " + line.Target);
            sb.Append(counter.Count > 0 ? string.Join(" · ", counter) : "-").Append('\n');

            if (HasUnconfirmedDrafts())
                sb.Append("\n확정하지 않은 매입·가공 수량은 취소됩니다.");
            return sb.ToString();
        }

        void AppendList(StringBuilder sb, IReadOnlyList<ShopItemRow> rows, System.Func<ShopItemRow, int> pick)
        {
            var parts = new List<string>();
            foreach (var row in rows)
            {
                int quantity = pick(row);
                if (quantity > 0) parts.Add(NameOf(items, row.Item) + " " + quantity);
            }
            sb.Append(parts.Count > 0 ? string.Join(" · ", parts) : "-").Append('\n');
        }

        bool HasUnconfirmedDrafts()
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

        void OpenBusiness()
        {
            if (session == null) return;
            var result = session.OpenBusiness();
            if (result.Ok) return;
            Toast.Show(UiText.ErrorText(result.Error));
            if (result.Error == DomainError.OverflowNotCleared) OpenCleanup();
        }

        void OpenCleanup()
        {
            var popup = CleanupPopup.Instance;
            if (popup != null) popup.Open(session, items);
        }
    }
}
