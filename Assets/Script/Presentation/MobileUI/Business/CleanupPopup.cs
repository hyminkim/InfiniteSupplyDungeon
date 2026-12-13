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
    /// 창고 정리 창. 결산 단계와 ShopOps(습격으로 용량이 줄어 창고가 넘칠 때) 둘 다에서 쓴다. 씬에 하나 두고 <see cref="Instance"/>로 부른다.
    ///  1단계 "매대로 옮기기": 매대에 빈 자리가 있고 창고에 완제품이 있을 때만. 세션의 진열 초안을 그대로 쓰는 수량 카드.
    ///  2단계 "폐기": 창고 재고가 있는 모든 품목의 카드. 세션에는 폐기 초안이 없으므로 이 창 안의 로컬 초안이다.
    /// 확장(Expand)은 일부러 제공하지 않는다(기획: 긴급 확장은 뺐다). 창고 초과가 0이 되면 스스로 닫힌다.
    /// 오류는 이 창 안의 글줄로 보여 준다(ShopOps의 토스트는 결산 중에는 꺼져 있다).
    /// </summary>
    public sealed class CleanupPopup : MonoBehaviour
    {
        [SerializeField] GameObject modal;
        [SerializeField] TMP_Text stepText;
        [SerializeField] TMP_Text statusText;
        [SerializeField] TMP_Text summaryText;
        [SerializeField] TMP_Text errorText;
        [SerializeField] ScrollRect cardScroll;
        [Tooltip("재사용 카드 풀(최대 8장 = 재료 4 + 완제품 4)")]
        [SerializeField] QuantityCard[] cards;
        [SerializeField] Button primaryButton;
        [SerializeField] TMP_Text primaryLabel;
        [SerializeField] CanvasGroup primaryGroup;
        [SerializeField] SkinImage primarySkin; // 2단계(폐기 확정)에서 빨간 버튼으로 바꾼다
        [SerializeField] Button secondaryButton;
        [SerializeField] TMP_Text secondaryLabel;
        [SerializeField] Button closeButton;

        GameSession session;
        ItemTable items;
        int step;                                   // 0 = 닫힘, 1 = 매대로 옮기기, 2 = 폐기
        readonly int[] discard = new int[ItemIds.Count]; // 2단계의 로컬 초안(ItemId가 인덱스)
        readonly ItemId[] cardItem = new ItemId[8];
        bool wired;

        public static CleanupPopup Instance { get; private set; }

        public bool IsOpen => modal != null && modal.activeSelf;
        public int Step => step;
        public QuantityCard[] Cards => cards;
        public Button PrimaryButton => primaryButton;
        public Button SecondaryButton => secondaryButton;
        public Button CloseButton => closeButton;
        public string StatusLine => statusText != null ? statusText.text : "";
        public string SummaryLine => summaryText != null ? summaryText.text : "";

        void Awake()
        {
            Instance = this;
            Wire();
            if (modal != null) modal.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Wire()
        {
            if (wired) return;
            wired = true;
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                cards[i].ValueRequested += v => OnCardValue(index, v);
                cards[i].MaxRequested += () => OnCardMax(index);
            }
            if (primaryButton != null) primaryButton.onClick.AddListener(OnPrimary);
            if (secondaryButton != null) secondaryButton.onClick.AddListener(OnSecondary);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        // ── 열고 닫기 ───────────────────────────────────────────

        public void Open(GameSession s, ItemTable itemTable)
        {
            Wire();
            session = s;
            items = itemTable;
            System.Array.Clear(discard, 0, discard.Length);
            if (errorText != null) errorText.text = "";
            step = Step1Available() ? 1 : 2;
            if (modal != null) modal.SetActive(true);
            Redraw();
        }

        public void Close()
        {
            step = 0;
            System.Array.Clear(discard, 0, discard.Length);
            if (modal != null) modal.SetActive(false);
        }

        /// <summary>세션이 바뀔 때마다 라우터가 부른다. 열려 있지 않으면 아무것도 하지 않는다.</summary>
        public void Refresh(GameSession s, ItemTable itemTable)
        {
            session = s;
            items = itemTable;
            if (!IsOpen || session == null) return;

            bool phaseOk = session.Phase == GamePhase.ShopOps || session.Phase == GamePhase.Settlement;
            if (!phaseOk || session.Shop.Warehouse.Overflow <= 0)
            {
                Close();
                return;
            }
            if (step == 1 && !Step1Available()) step = 2;
            Redraw();
        }

        bool Step1Available()
        {
            var shop = session.Shop;
            if (shop.Counter.Free <= 0) return false;
            foreach (var product in ItemIds.Products)
                if (shop.ItemOf(product).InWarehouse > 0) return true;
            return false;
        }

        // ── 그리기 ──────────────────────────────────────────────

        void Redraw()
        {
            if (session == null || !IsOpen) return;
            var warehouse = session.Shop.Warehouse;
            if (statusText != null)
                statusText.text = "창고 " + warehouse.Used + " / " + warehouse.EffectiveCapacity + " · 초과 " + warehouse.Overflow + "개";

            if (step == 1) DrawStep1();
            else DrawStep2();
        }

        void DrawStep1()
        {
            if (stepText != null) stepText.text = "1단계 · 매대로 옮기기";
            var draft = session.DisplayDraft;
            int used = 0;
            if (draft != null)
            {
                foreach (var product in ItemIds.Products)
                {
                    var line = draft.LineOf(product);
                    if (line.InWarehouse <= 0) continue;
                    var card = cards[used];
                    cardItem[used] = product;
                    card.gameObject.SetActive(true);
                    card.Configure(SkinKeys.Tile(product), NameOf(product));
                    card.SetDescription("창고 " + line.InWarehouse + "개 · 매대 " + line.OnCounter + "개");
                    card.HideMiddle();
                    card.SetCaption("매대 목표");
                    card.SetRange(line.OnCounter + line.InWarehouse, 1);
                    card.SetValue(line.Target);
                    card.SetFooter("매대 최대", line.MaxTarget.ToString());
                    card.SetInteractable(true);
                    used++;
                }
            }
            HideCardsFrom(used);

            if (summaryText != null)
            {
                summaryText.text = draft != null ? "매대 " + draft.CounterUsedAfter + " / " + draft.CounterCapacity : "";
                summaryText.color = UiColors.Bright;
            }
            SetPrimary("매대로 옮기기", draft != null && draft.CanConfirm.Ok, SkinKeys.CtaGreen);
            SetSecondary("폐기로 넘어가기", true);
        }

        void DrawStep2()
        {
            if (stepText != null) stepText.text = "2단계 · 폐기";
            var shop = session.Shop;
            int used = 0;
            int sum = 0;
            foreach (var row in shop.Items)
            {
                if (row.InWarehouse <= 0) continue;
                var id = row.Item;
                discard[(int)id] = Mathf.Clamp(discard[(int)id], 0, row.InWarehouse);
                var card = cards[used];
                cardItem[used] = id;
                card.gameObject.SetActive(true);
                card.Configure(SkinKeys.Tile(id), NameOf(id));
                card.SetDescription("창고 " + row.InWarehouse + "개 · 평단가 " + (row.AverageCost > 0 ? UiText.GoldSpaced(row.AverageCost) : "-"));
                card.HideMiddle();
                card.SetCaption("폐기 수량");
                card.SetRange(row.InWarehouse, 1);
                card.SetValue(discard[(int)id]);
                card.SetFooter("남는 수량", (row.InWarehouse - discard[(int)id]).ToString());
                card.SetInteractable(true);
                sum += discard[(int)id];
                used++;
            }
            HideCardsFrom(used);

            int need = shop.Warehouse.Overflow;
            if (summaryText != null)
            {
                summaryText.text = "폐기 " + sum + "개 / 필요 " + need + "개";
                summaryText.color = sum >= need ? UiColors.Fall : UiColors.Warning;
            }
            SetPrimary("폐기 확정", sum > 0, SkinKeys.BtnRed);
            SetSecondary("", false);
        }

        void HideCardsFrom(int used)
        {
            for (int i = used; i < cards.Length; i++) cards[i].gameObject.SetActive(false);
            if (cardScroll != null && cardScroll.content != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardScroll.content);
        }

        void SetPrimary(string label, bool interactable, string skinKey)
        {
            if (primarySkin != null) primarySkin.SetKey(skinKey);
            if (primaryLabel != null) primaryLabel.text = label;
            if (primaryButton != null) primaryButton.interactable = interactable;
            if (primaryGroup != null) primaryGroup.alpha = interactable ? 1f : 0.5f;
        }

        void SetSecondary(string label, bool visible)
        {
            if (secondaryLabel != null) secondaryLabel.text = label;
            if (secondaryButton != null) secondaryButton.gameObject.SetActive(visible);
        }

        string NameOf(ItemId id) => items != null ? items.DisplayNameOf(id) : id.ToString();

        // ── 카드 ────────────────────────────────────────────────

        void OnCardValue(int index, int value)
        {
            if (session == null || step == 0) return;
            var id = cardItem[index];
            if (step == 1)
            {
                var result = session.SetDisplay(id, value);
                if (!result.Ok) ShowError(UiText.ErrorText(result.Error));
                else ClearError();
            }
            else
            {
                discard[(int)id] = Mathf.Max(0, value); // 상한은 Redraw가 재고로 붙잡는다.
                ClearError();
                Redraw();
            }
        }

        void OnCardMax(int index)
        {
            if (session == null || step == 0) return;
            var id = cardItem[index];
            if (step == 1)
            {
                var result = session.SetDisplayMax(id);
                if (!result.Ok) ShowError(UiText.ErrorText(result.Error));
                else ClearError();
            }
            else
            {
                discard[(int)id] = session.Shop.ItemOf(id).InWarehouse;
                ClearError();
                Redraw();
            }
        }

        // ── 버튼 ────────────────────────────────────────────────

        void OnPrimary()
        {
            if (session == null) return;
            if (step == 1) ConfirmMove();
            else if (step == 2) AskDiscard();
        }

        void OnSecondary()
        {
            if (session == null || step != 1) return;
            session.ClearDisplay(); // 매대로 옮기려던 초안은 버리고 폐기로 간다.
            GoStep2();
        }

        void GoStep2()
        {
            step = 2;
            System.Array.Clear(discard, 0, discard.Length);
            ClearError();
            Redraw();
        }

        void ConfirmMove()
        {
            var result = session.ConfirmDisplay();
            if (!result.Ok)
            {
                ShowError(result.Error == DomainError.InvalidQuantity ? "옮길 수량을 정하세요" : UiText.ErrorText(result.Error));
                return;
            }
            ClearError();
            // 성공하면 Changed → Refresh에서 초과가 0이면 이미 닫혔다. 아직 넘치면 폐기 단계로.
            if (IsOpen) GoStep2();
        }

        void AskDiscard()
        {
            var sb = new StringBuilder();
            var parts = new List<string>();
            foreach (var row in session.Shop.Items)
            {
                int quantity = discard[(int)row.Item];
                if (quantity > 0) parts.Add(NameOf(row.Item) + " " + quantity + "개");
            }
            if (parts.Count == 0) return;
            sb.Append("<b>폐기할 물건</b>\n").Append(string.Join("\n", parts));
            sb.Append("\n\n버린 물건은 되돌릴 수 없습니다.");

            var popup = ConfirmPopup.Instance;
            if (popup == null) return;
            popup.Show("폐기 확인", sb.ToString(), DoDiscard, "폐기");
        }

        void DoDiscard()
        {
            if (session == null) return;
            // 초안을 먼저 떼어 놓는다 — Discard마다 Changed가 올라와 다시 그려도 같은 수량을 두 번 버리지 않게.
            var plan = new List<KeyValuePair<ItemId, int>>();
            foreach (var row in session.Shop.Items)
            {
                int quantity = discard[(int)row.Item];
                if (quantity > 0) plan.Add(new KeyValuePair<ItemId, int>(row.Item, quantity));
            }
            System.Array.Clear(discard, 0, discard.Length);

            foreach (var pair in plan)
            {
                var result = session.Discard(pair.Key, pair.Value);
                if (!result.Ok)
                {
                    string message = NameOf(pair.Key) + ": " + UiText.ErrorText(result.Error);
                    Toast.Show(message);
                    ShowError(message);
                    if (IsOpen) Redraw();
                    return;
                }
            }
            ClearError();
            if (IsOpen) Redraw(); // 아직 넘치면 2단계에 남는다(초안은 비었다). 0이면 Refresh가 닫았다.
        }

        void ShowError(string message)
        {
            if (errorText != null) errorText.text = message;
        }

        void ClearError()
        {
            if (errorText != null) errorText.text = "";
        }
    }
}
