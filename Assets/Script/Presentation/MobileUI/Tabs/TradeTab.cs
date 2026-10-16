using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 거래 탭: 재료 4종 매입 카드 + 총 매입 비용/창고 사용량 요약. <c>BuyDraft</c>의 줄을 그대로 그리고,
    /// 슬라이더 범위는 (오늘 이미 산 수량 + 더 살 수 있는 물량), 값은 (확정한 수량 + 세션이 골드·창고로 붙잡은 초안)이다.
    /// 확정한 매입은 되돌릴 수 없어 슬라이더가 그 아래로 내려가지 않고, 더 사는 것만 가능하다.
    /// </summary>
    public sealed class TradeTab : ShopTabView
    {
        [Tooltip("ShopCatalog.TradeMaterials 순서")]
        [SerializeField] QuantityCard[] cards;
        [SerializeField] SummaryBar summary;

        GameSession session;
        ItemTable items;
        bool wired;

        public override string IllustrationKey => SkinKeys.IllustTrade;

        public override string[] IllustrationLayerKeys { get; } =
            new[] { SkinKeys.IllustTradeBack, SkinKeys.IllustTradeMid, SkinKeys.IllustTradeFore };

        public override float IllustrationFocusY => 0.85f;

        // 전경만 가로로 1.5배 늘린다(세로는 그대로, 비율 값이라 화면 비율이 달라도 같은 모양).
        protected override LayerAdjust[] DefaultLayerAdjust() =>
            new[] { new LayerAdjust(), new LayerAdjust(), new LayerAdjust { scale = 2.5f, scaleX = 0.8f, offset = new Vector2(0, -0.03f) } };

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            for (int i = 0; i < cards.Length && i < ShopCatalog.TradeMaterials.Count; i++)
            {
                var material = ShopCatalog.TradeMaterials[i];
                cards[i].ValueRequested += v => OnValue(material, v);
                cards[i].MaxRequested += () => OnMax(material);
            }
            if (summary != null) summary.CtaButton.onClick.AddListener(OnCta);
        }

        void OnValue(ItemId material, int value)
        {
            if (session == null) return;
            // 카드 값 = 오늘 확정해 산 수량 + 더 사는 초안. 확정분은 되돌릴 수 없으므로 그 아래 요청은 "더 사지 않음"이다.
            var draft = session.BuyDraft;
            int confirmed = draft != null ? draft.LineOf(material).Confirmed : 0;
            var result = session.SetBuy(material, System.Math.Max(0, value - confirmed));
            if (!result.Ok) Fail(result);
        }

        void OnMax(ItemId material)
        {
            if (session == null) return;
            var result = session.SetBuyMax(material);
            if (!result.Ok) Fail(result);
        }

        void Fail(CommandResult result)
        {
            Toast.Show(UiText.ErrorText(result.Error));
            Redraw();
        }

        public override void Refresh(GameSession s, ItemTable itemTable)
        {
            Wire();
            session = s;
            items = itemTable;
            Redraw();
        }

        void Redraw()
        {
            if (session == null) return;
            var draft = session.BuyDraft;
            var quote = session.Quote;
            if (draft == null || quote == null) return;

            for (int i = 0; i < cards.Length && i < ShopCatalog.TradeMaterials.Count; i++)
            {
                var material = ShopCatalog.TradeMaterials[i];
                var line = draft.LineOf(material);
                var row = quote.RowOf(material);
                var card = cards[i];

                card.Configure(SkinKeys.Tile(material), NameOf(items, material));
                card.SetInfoLines("시장가", UiText.Gold(line.Price), "남은 물량", line.AvailableToBuy.ToString());
                card.SetDelta(row.Delta);
                card.HideMiddle();
                card.SetCaption(line.Confirmed > 0 ? "매입 수량 (확정 " + line.Confirmed + ")" : "매입 수량");
                card.SetRange(line.Confirmed + line.AvailableToBuy, 1);
                card.SetValue(line.Confirmed + line.Quantity);
                card.SetFooter("매입 비용", UiText.Gold(line.Cost));
            }

            if (summary != null)
            {
                float fill = draft.WarehouseCapacity > 0 ? draft.WarehouseUsedAfter / (float)draft.WarehouseCapacity : 0f;
                summary.SetLeft("총 매입 비용", UiText.Gold(draft.TotalCost), true);
                summary.SetMiddle(SkinKeys.IconTopbarWarehouse, "구매 후 창고 사용량",
                    draft.WarehouseUsedAfter + " / " + draft.WarehouseCapacity, fill, fill >= 0.9f);
                summary.SetCta("매입 확정 →");
                summary.SetCtaInteractable(draft.CanConfirm.Ok);
            }
        }

        void OnCta()
        {
            if (session == null) return;
            var draft = session.BuyDraft;
            if (draft == null || !draft.CanConfirm.Ok) return;

            var sb = new StringBuilder();
            foreach (var line in draft.Lines)
                if (line.Quantity > 0)
                    sb.Append(NameOf(items, line.Material)).Append(' ').Append(line.Quantity).Append("개 — ").Append(UiText.Gold(line.Cost)).Append('\n');
            sb.Append("\n<b>총 ").Append(UiText.Gold(draft.TotalCost)).Append("</b>\n\n매입 후에는 되돌릴 수 없습니다.");

            var popup = ConfirmPopup.Instance;
            if (popup == null) return;
            popup.Show("매입 확인", sb.ToString(), ConfirmBuy);
        }

        void ConfirmBuy()
        {
            if (session == null) return;
            var result = session.ConfirmBuy();
            if (result.Ok) RequestTab(ShopTab.Workshop);
            else Toast.Show(UiText.ErrorText(result.Error));
        }
    }
}
