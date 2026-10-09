using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 공방 탭: 레시피가 있는 재료마다 가공 카드. 슬라이더 범위는 창고에 든 재료 수, 단위는 레시피 투입 수(InputCount)다.
    /// 값은 세션이 공방 빈 자리로 붙잡은 투입 수량이고, 예상 결과물은 그 값 ÷ 투입 수다.
    /// </summary>
    public sealed class WorkshopTab : ShopTabView
    {
        [Tooltip("CraftDraft.Lines 순서(= RecipeTable 순서)")]
        [SerializeField] QuantityCard[] cards;
        [SerializeField] SummaryBar summary;

        GameSession session;
        ItemTable items;
        bool wired;

        public override string IllustrationKey => SkinKeys.IllustWorkshop;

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
            var result = session.SetCraft(material.Value, value);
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
                card.SetMiddle(SkinKeys.Icon(line.Material), line.InputCount + " : 1",
                    NameOf(items, line.Material) + " 보유 " + line.InWarehouse);
                card.SetCaption("가공 수량");
                card.SetRange(line.InWarehouse, line.InputCount);
                card.SetValue(line.Quantity);
                card.SetFooter("예상 결과물", line.ExpectedProducts + "개");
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
            foreach (var line in draft.Lines) total += line.ExpectedProducts;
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
