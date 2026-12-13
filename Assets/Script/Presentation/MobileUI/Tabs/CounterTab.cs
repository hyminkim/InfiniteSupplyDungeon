using System.Collections.Generic;
using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.Audio;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 매대 탭: 완제품 4종 진열 카드. 슬라이더를 움직이는 즉시 창고와 매대의 수량이 바뀐다(확정 단계가 없다).
    /// 슬라이더 범위는 (창고 재고 + 지금 매대 수량)이고, 줄일 때는 내린 만큼 창고로 돌아가므로 창고 빈 자리를 넘겨 내릴 수 없다 —
    /// 세션이 붙잡고, 요약 줄은 "가득 참"만 알려 준다. 어제부터 매대에 있던 것도 뺄 수 있다.
    /// 카드 왼쪽은 현재 시세(전일 대비 등락)와 보유 수량이다.
    /// CTA는 "영업 개시 →"다: 창고가 넘치면 창고 정리 창을 열고, 아니면 확인 창 뒤 <c>OpenBusiness</c>를 부른다.
    /// 확정하지 않은 매입·가공 초안은 영업 개시 때 버려진다 — 확인 창이 그 사실을 알려 준다.
    /// </summary>
    public sealed class CounterTab : ShopTabView
    {
        [Tooltip("ItemIds.Products 순서")]
        [SerializeField] QuantityCard[] cards;
        [SerializeField] SummaryBar summary;

        GameSession session;
        ItemTable items;
        bool wired;

        /// <summary>카드 목록의 보이는 영역(스크롤 뷰포트)과 첫 카드·요약 줄(튜토리얼 하이라이트용).</summary>
        public RectTransform CardListRect => cards != null && cards.Length > 0 && cards[0] != null ? cards[0].transform.parent.parent as RectTransform : null;
        public QuantityCard FirstCard => cards != null && cards.Length > 0 ? cards[0] : null;
        public SummaryBar Summary => summary;

        public override string IllustrationKey => SkinKeys.IllustCounter;

        public override string[] IllustrationLayerKeys { get; } =
            new[] { SkinKeys.IllustCounterBack };

        public override float IllustrationFocusY => 0f;

        // 한 장짜리 배경(공식 아트 Shelf, 임시)을 비율을 유지한 채 영역에 꽉 채운다(찌그러짐 방지, 넘치는 세로 부분은 잘림). 나중에 전경/중경이 오면 레이어만 늘린다.
        protected override LayerAdjust[] DefaultLayerAdjust() => new[] { new LayerAdjust { coverStage = true } };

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
            var result = session.SetCounterNow(product, value);
            if (!result.Ok) Fail(result);
        }

        void OnMax(ItemId product)
        {
            if (session == null) return;
            var result = session.SetCounterNow(product, int.MaxValue); // 허락되는 최대로 붙잡힌다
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
            var draft = session.DisplayDraft;
            if (draft == null) return;
            var quote = session.Quote;
            var shopNow = session.Shop;

            for (int i = 0; i < cards.Length && i < ItemIds.Products.Length; i++)
            {
                var product = ItemIds.Products[i];
                var line = draft.LineOf(product);
                var card = cards[i];
                int owned = line.InWarehouse + line.OnCounter;

                card.Configure(SkinKeys.Tile(product), NameOf(items, product));
                // 거래 카드와 같은 정보 줄: 현재 시세(전일 대비 등락) + 보유 수량.
                var row = quote?.RowOf(product);
                card.SetInfoLines("시세", row.HasValue ? UiText.GoldSpaced(row.Value.Price) : "-", "보유 수량", owned.ToString());
                card.SetDelta(row?.Delta ?? 0);
                card.SetNote(AverageCostNote(shopNow.ItemOf(product).AverageCost));
                card.HideMiddle();
                card.SetCaption("진열 수량");
                card.SetRange(owned, 1);
                card.SetValue(line.Target);
                card.HideFooter();
            }

            if (summary != null)
            {
                // UX-011/UI-019: 예상 매출(왼쪽 큰 값) + 예상 이익(가운데 오른쪽). 진열 수량 초안 × 오늘 판매가 기준.
                var estimate = Estimate(draft, shopNow);
                summary.SetLeft("예상 매출", UiText.GoldSpaced(estimate.revenue), false);
                summary.SetExtra("예상 이익", SignedGold(estimate.profit), ProfitColor(estimate.profit));

                var shop = shopNow;
                if (shop.Warehouse.Overflow > 0)
                {
                    summary.SetMiddle(SkinKeys.IconWarning, "창고 초과분을 먼저 정리하세요", "", -1f, false);
                    summary.HideExtra();
                }
                else
                {
                    int used = draft.CounterUsedAfter, cap = draft.CounterCapacity;
                    float fill = cap > 0 ? Mathf.Clamp01(used / (float)cap) : 0f;
                    summary.SetMiddle(SkinKeys.IconNavCounter, "진열 수량", used + " / " + cap, fill, used > cap);
                }

                summary.SetCta("영업 개시 →");
                summary.SetCtaInteractable(shop.Warehouse.Overflow > 0 || session.CanOpenBusiness().Ok);
            }
        }

        /// <summary>"평단가 320 G", 평단가가 없으면(0) "평단가 -".</summary>
        public static string AverageCostNote(int average) => "평단가 " + (average > 0 ? UiText.GoldSpaced(average) : "-");

        /// <summary>진열 초안의 예상 매출 = Σ 목표 수량 × 오늘 판매가, 예상 이익 = Σ 목표 수량 × (판매가 − 평단가).</summary>
        public static (long revenue, long profit) Estimate(DisplayPreview draft, ShopSnapshot shop)
        {
            long revenue = 0, profit = 0;
            foreach (var line in draft.Lines)
            {
                revenue += (long)line.Target * line.Price;
                profit += (long)line.Target * (line.Price - shop.ItemOf(line.Product).AverageCost);
            }
            return (revenue, profit);
        }

        /// <summary>"+1,234 G" / "−1,234 G" / "0 G". 화살표 없이 부호만.</summary>
        public static string SignedGold(long value) =>
            value > 0 ? "+" + UiText.GoldSpaced(value) : value < 0 ? "−" + UiText.GoldSpaced(-value) : UiText.GoldSpaced(0);

        public static Color ProfitColor(long value) => value > 0 ? UiColors.ProfitOnDark : value < 0 ? UiColors.Warning : UiColors.Cream;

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
            var shopNow = session.Shop;
            popup.Show("영업 개시", BuildSummary() + UiText.RepairWarningLine(shopNow.Gold, shopNow.Warehouse.RepairCost), OpenBusiness, "영업 개시", true, confirmSound: null);
        }

        void OpenCleanup()
        {
            var popup = CleanupPopup.Instance;
            if (popup != null && session != null) popup.Open(session, items);
        }

        // 영업 개시 확인 창의 본문: 매대 한 곳만 보여 준다(창고·공방은 이 시점에 결정할 것이 없다). 바뀌는 품목은 "지금 → 영업 중 진열"로 적는다.
        string BuildSummary()
        {
            var shop = session.Shop;
            var draft = session.DisplayDraft;
            var sb = new StringBuilder();

            sb.Append("<b>매대</b>  ").Append(draft.CounterUsedAfter).Append(" / ").Append(draft.CounterCapacity).Append('\n');
            var changes = new List<string>();
            foreach (var product in ItemIds.Products)
            {
                var line = draft.LineOf(product);
                if (line.Target != line.OnCounter)
                    changes.Add(NameOf(items, product) + "  " + line.OnCounter + " → " + line.Target);
            }
            if (changes.Count > 0)
                sb.Append(string.Join("\n", changes)).Append('\n');
            else
                AppendList(sb, shop.Items, row => row.OnCounter);

            if (HasUnconfirmedBuyOrCraft())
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

        void OpenBusiness()
        {
            if (session == null) return;
            var result = session.OpenBusiness();
            if (result.Ok)
            {
                AudioManager.Sfx(SoundKeys.SfxOpenBusiness); // 확인 창은 이 경로에서 클릭음을 내지 않는다.
                return;
            }
            Toast.Show(UiText.ErrorText(result.Error));
            if (result.Error == DomainError.OverflowNotCleared) OpenCleanup();
        }
    }
}
