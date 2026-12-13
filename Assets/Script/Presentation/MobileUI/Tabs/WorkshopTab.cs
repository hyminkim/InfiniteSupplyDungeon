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

        // 공방 배경 한 장(램프 깜빡임 12프레임 루프). 0번 레이어 기본값이라 일러스트 영역 전체를 비율 유지한 채 꽉 덮고(cover, 넘치는 쪽은 잘림) 중앙 피벗이다.
        public override string[] IllustrationLayerKeys { get; } = new[] { SkinKeys.IllustWorkshopLamp[0] };

        // 프레임 시간은 원본 GIF 그대로(초).
        static readonly float[] LampFrameSeconds = { 0.22f, 0.18f, 0.2f, 0.12f, 0.18f, 0.14f, 0.18f, 0.24f, 0.16f, 0.12f, 0.2f, 0.16f };

        static readonly LayerActor[] LampActors =
        {
            new LayerActor
            {
                layer = 0,
                mode = LayerActorMode.Loop,
                poses = new[] { SkinKeys.IllustWorkshopLamp },
                frameSeconds = LampFrameSeconds,
            },
        };

        public override LayerActor[] IllustrationActors => LampActors;

        public override float IllustrationFocusY => 0.5f;

        // 세로 피벗 0.7: 그림을 조금 내려 윗부분(램프)이 상단 바에 덜 가리게 한다.
        protected override LayerAdjust[] DefaultLayerAdjust() => new[] { new LayerAdjust { coverPivotY = 0.7f } };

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
                var product = session.Shop.ItemOf(line.Product);
                // 매입·진열과 같은 정보 줄: 재료 보유 + (진열과 같은 자리) 제품 보유 수량.
                card.SetInfoLines(NameOf(items, line.Material) + " 보유", line.InWarehouse.ToString(), "보유 수량", (product.InWarehouse + product.OnCounter).ToString());
                card.HideDelta();
                card.SetNote(RecipeLine(NameOf(items, line.Material), line.InputCount, NameOf(items, line.Product), line.OutputCount));
                card.HideMiddle();
                int queued = line.InWorkshop / line.InputCount; // 이미 확정해 대기열에 든 가공 횟수
                card.SetCaption(queued > 0 ? "가공 수량 (확정 " + queued + ")" : "가공 수량");
                card.SetRange(line.InWarehouse / line.InputCount, 1);
                card.SetValue(line.Quantity / line.InputCount); // 카드 단위 = 가공 횟수(추가분만)
                card.HideFooter();
            }

            if (summary != null)
            {
                float fill = draft.WorkshopCapacity > 0 ? draft.WorkshopUsedAfter / (float)draft.WorkshopCapacity : 0f;
                summary.SetLeft("예상 결과물", ExpectedTotal(draft) + "개", false);
                summary.SetMiddle(SkinKeys.IconTopbarWorkshop, "공방 사용량",
                    draft.WorkshopUsedAfter + " / " + draft.WorkshopCapacity, fill, fill >= 0.9f);
                summary.SetExtra("내일부터 판매", "", UiColors.Gold); // UX-010: 가공품은 다음 날부터 팔린다
                summary.SetCta("가공 확정 →");
                summary.SetCtaInteractable(draft.CanConfirm.Ok);
            }
        }

        /// <summary>UX-009: "철광석 2개 → 철검 1개".</summary>
        public static string RecipeLine(string material, int inputCount, string product, int outputCount) =>
            material + " " + inputCount + "개 → " + product + " " + outputCount + "개";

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
