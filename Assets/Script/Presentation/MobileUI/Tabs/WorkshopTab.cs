using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 공방 탭: 레시피가 있는 재료마다 가공 카드. ★ 카드의 값·슬라이더는 완제품 개수 단위다(+1 = 완제품 1개).
    /// 세션의 가공 초안은 재료(투입) 개수 단위이므로 여기서 변환한다: 요청은 값 × 투입 수(InputCount), 표시는 ExpectedProducts.
    /// 카드 값은 추가 가공 초안이고, 이미 확정해 공방 대기열에 든 분량은 범위에서 빠진다(캡션에 "(확정 n)"으로 보인다).
    /// 슬라이더 범위는 0 ~ (창고 재료로 더 만들 수 있는 가공 횟수)라 확정 뒤 다시 맨 왼쪽에서 시작하고, 세션이 공방 빈 자리로 붙잡는다.
    /// 아래 줄은 소모 원자재량(확정분 포함)이다.
    /// 카드 가운데 줄은 아이콘 없이 "제품 보유 n개"(창고+매대) / "재료 보유 n개"(창고)를 보여 준다.
    /// </summary>
    public sealed class WorkshopTab : ShopTabView
    {
        [Tooltip("CraftDraft.Lines 순서(= RecipeTable 순서)")]
        [SerializeField] QuantityCard[] cards;
        [SerializeField] SummaryBar summary;

        GameSession session;
        ItemTable items;
        bool wired;

        /// <summary>카드 목록의 보이는 영역(스크롤 뷰포트)과 첫 카드·요약 줄(튜토리얼 하이라이트용).</summary>
        public RectTransform CardListRect => cards != null && cards.Length > 0 && cards[0] != null ? cards[0].transform.parent.parent as RectTransform : null;
        public QuantityCard FirstCard => cards != null && cards.Length > 0 ? cards[0] : null;
        public SummaryBar Summary => summary;

        public override string IllustrationKey => SkinKeys.IllustWorkshop;

        public override string[] IllustrationLayerKeys { get; } =
            new[] { SkinKeys.IllustWorkshopBack, SkinKeys.IllustWorkshopMid, SkinKeys.IllustWorkshopFore };

        public override float IllustrationFocusY => 0.8f;

        // 중·앞 레이어를 좌하단에 붙여 불투명 내용이 영역 왼쪽·아래에 닿게 한다.
        // contentMin은 illust_workshop_mid/fore.png(941x1672)의 알파 바운딩 박스에서 구했다:
        // mid는 내용 아래 여백 122px·왼쪽 0, fore는 50px·0.
        protected override LayerAdjust[] DefaultLayerAdjust() => new[]
        {
            new LayerAdjust(),
            new LayerAdjust { pinBottomLeft = true, contentMin = new Vector2(0f, 122f / 1672f) },
            new LayerAdjust { scale = 2.7f, scaleX = 20/27f, pinBottomLeft = true, contentMin = new Vector2(0f, 50f / 1672f), offset = new Vector2(0, -0.05f) }, // 영역 높이의 5%만큼 아래로
        };

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                cards[i].ValueRequested += v => OnValue(index, v);
                cards[i].MaxRequested += () => OnMax(index);
            }
            if (summary != null) summary.CtaButton.onClick.AddListener(OnCta);
        }

        ItemId? MaterialAt(int index)
        {
            var draft = session?.CraftDraft;
            if (draft == null || index >= draft.Lines.Count) return null;
            return draft.Lines[index].Material;
        }

        void OnValue(int index, int value)
        {
            var material = MaterialAt(index);
            if (material == null) return;
            var line = session.CraftDraft.Lines[index];
            // 카드 값 = 더 넣는 초안의 가공 횟수(확정분은 범위에서 이미 빠졌다).
            int additional = System.Math.Max(0, value * line.InputCount); // 가공 횟수 → 더 넣을 재료 개수
            var result = session.SetCraft(material.Value, additional);
            if (!result.Ok) Fail(result);
        }

        void OnMax(int index)
        {
            var material = MaterialAt(index);
            if (material == null) return;
            var result = session.SetCraftMax(material.Value);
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
            var draft = session.CraftDraft;
            if (draft == null) return;

            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                bool has = i < draft.Lines.Count;
                card.gameObject.SetActive(has);
                if (!has) continue;

                var line = draft.Lines[i];
                card.Configure(SkinKeys.Tile(line.Product), NameOf(items, line.Product));
                card.SetDescription(DescriptionOf(items, line.Product));
                var product = session.Shop.ItemOf(line.Product);
                // 제품 이름은 카드 제목에 있으므로 첫 줄은 짧게 둔다(긴 이름이 오른쪽 버튼을 침범하지 않게).
                card.SetMiddle(null, "제품 보유 " + (product.InWarehouse + product.OnCounter) + "개",
                    NameOf(items, line.Material) + " 보유 " + line.InWarehouse + "개");
                int queued = line.InWorkshop / line.InputCount; // 이미 확정해 대기열에 든 가공 횟수
                card.SetCaption(queued > 0 ? "가공 수량 (확정 " + queued + ")" : "가공 수량");
                card.SetRange(line.InWarehouse / line.InputCount, 1);
                card.SetValue(line.Quantity / line.InputCount); // 카드 단위 = 가공 횟수(추가분만)
                card.SetFooter("소모 원자재", NameOf(items, line.Material) + " " + (line.InWorkshop + line.Quantity) + "개");
            }

            if (summary != null)
            {
                float fill = draft.WorkshopCapacity > 0 ? draft.WorkshopUsedAfter / (float)draft.WorkshopCapacity : 0f;
                summary.SetLeft("예상 결과물", ExpectedTotal(draft) + "개", false);
                summary.SetMiddle(SkinKeys.IconTopbarWorkshop, "공방 사용량",
                    draft.WorkshopUsedAfter + " / " + draft.WorkshopCapacity, fill, fill >= 0.9f);
                summary.SetCta("가공 확정 →");
                summary.SetCtaInteractable(draft.CanConfirm.Ok);
            }
        }

        static int ExpectedTotal(CraftPreview draft)
        {
            int total = 0;
            foreach (var line in draft.Lines) total += line.InWorkshop / line.InputCount * line.OutputCount + line.ExpectedProducts; // 완제품 개수
            return total;
        }

        void OnCta()
        {
            if (session == null) return;
            var draft = session.CraftDraft;
            if (draft == null || !draft.CanConfirm.Ok) return;

            var sb = new StringBuilder();
            foreach (var line in draft.Lines)
                if (line.Quantity > 0)
                    sb.Append(NameOf(items, line.Material)).Append(' ').Append(line.Quantity).Append("개 → ")
                      .Append(NameOf(items, line.Product)).Append(' ').Append(line.ExpectedProducts).Append("개\n");
            sb.Append("\n가공한 제품은 영업이 끝나면 창고에 들어옵니다.\n가공 결정 후에는 되돌릴 수 없습니다.");

            var popup = ConfirmPopup.Instance;
            if (popup == null) return;
            popup.Show("가공 확인", sb.ToString(), ConfirmCraft);
        }

        void ConfirmCraft()
        {
            if (session == null) return;
            var result = session.ConfirmCraft();
            if (result.Ok) RequestTab(ShopTab.Counter);
            else Toast.Show(UiText.ErrorText(result.Error));
        }
    }
}
