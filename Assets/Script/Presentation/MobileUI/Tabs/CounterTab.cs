using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 매대 탭: 완제품 4종 진열 카드. 슬라이더 범위는 (창고 재고 + 지금 매대 수량), 값은 세션이 매대 빈 자리로 붙잡은 목표 수량이다.
    /// 매대 용량을 넘기는 것은 불가능하다 — 세션이 붙잡으므로 요약 줄은 "가득 참"만 알려 준다.
    /// CTA는 늘 "매대 확정 →"다: 누르면 진열 초안을 반영하고(<c>ConfirmDisplay</c>) 창고 탭으로 보낸다. 확정 팝업은 없다 —
    /// 창고와 매대 사이의 이동은 되돌릴 수 있기 때문이다. 영업 개시·창고 정리는 창고 탭의 CTA가 맡는다.
    /// 확정하지 않은 진열 초안은 영업 개시 때 그냥 버려진다(매입·가공 초안과 같다).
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

                summary.SetCta("매대 확정 →");
                summary.SetCtaInteractable(draft.CanConfirm.Ok);
            }
        }

        void OnCta()
        {
            if (session == null) return;
            var result = session.ConfirmDisplay();
            if (result.Ok)
            {
                Toast.Show("매대에 진열했습니다.");
                RequestTab(ShopTab.Warehouse);
            }
            else Toast.Show(UiText.ErrorText(result.Error));
        }
    }
}
