using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 영업 결산 창(Settlement 단계의 모달; 뒤에는 마지막 모습의 영업 화면이 있다). 두 쪽이다.
    ///  1쪽: 매출(제품별) · 비용(재료 매입·유지비·기타) · 오늘의 순이익.
    ///  2쪽: 공방(가공 완료) · 창고 현황(게이지 + 품목 표) · 창고 초과 경고 · [정리하기]/[확인].
    /// 세션을 읽기만 하고 Changed마다 라우터가 <see cref="Refresh"/>를 부른다(정리하면 숫자가 바뀐다). 쪽 번호는 새로 열 때만 되돌린다.
    /// [확인]은 <c>session.Continue()</c>(→ 밤)다. 창고가 넘친 채면 세션이 거절하므로 [확인]은 꺼 둔다.
    /// </summary>
    public sealed class SettlementPopup : MonoBehaviour
    {
        /// <summary>한 줄(아이콘 · 이름 · 값 · 덧붙임). 안 쓰는 칸은 비워 둔다.</summary>
        [Serializable]
        public class Row
        {
            public GameObject root;
            public SkinImage icon;
            public TMP_Text label;
            public TMP_Text value;
            public TMP_Text note;
        }

        [Tooltip("모달 틀(튜토리얼 하이라이트용)")]
        [SerializeField] RectTransform frame;

        [Header("머리글")]
        [SerializeField] TMP_Text dayText;

        [Header("1쪽")]
        [SerializeField] GameObject page1;
        [SerializeField] TMP_Text revenueValue;
        [SerializeField] TMP_Text costValue;
        [Tooltip("ItemIds.Products 순서")]
        [SerializeField] Row[] salesRows;
        [Tooltip("재료 4줄 → 유지비 → 기타")]
        [SerializeField] Row[] costRows;
        [SerializeField] TMP_Text profitValue;
        [Tooltip("선물 거래 구역 머리줄(오늘 선물 거래가 없으면 통째로 숨긴다)과 오른쪽 합계")]
        [SerializeField] GameObject futuresHeader;
        [Tooltip("선물 거래 구역 위의 구역 간격(머리줄과 함께 숨긴다)")]
        [SerializeField] GameObject futuresGap;
        [SerializeField] TMP_Text futuresNet;
        [Tooltip("선매도 대금 → 증거금 반환 → 증거금 몰수 → 선매입 인수 원가 → 수수료. 값이 0인 줄은 숨긴다")]
        [SerializeField] Row[] futuresRows;

        [Header("2쪽")]
        [SerializeField] GameObject page2;
        [SerializeField] Row[] craftedRows;
        [SerializeField] GameObject craftedEmpty;
        [SerializeField] TMP_Text usageText;
        [SerializeField] Image gaugeFill;
        [SerializeField] SkinImage gaugeFillSkin;
        [Tooltip("창고에 재고가 있는 품목(재료 → 완제품 순): label=이름, value=수량, note=평단가")]
        [SerializeField] Row[] tableRows;
        [SerializeField] GameObject warningBox;

        [Header("버튼")]
        [SerializeField] Button nextButton;
        [SerializeField] Button prevButton;
        [SerializeField] Button cleanupButton;
        [SerializeField] Button confirmButton;
        [SerializeField] CanvasGroup confirmGroup;
        [SerializeField] TMP_Text errorText;

        GameSession session;
        ItemTable items;
        int page;
        bool wired;

        public RectTransform Frame => frame;
        public int Page => page;
        public Button NextButton => nextButton;
        public Button PrevButton => prevButton;
        public Button CleanupButton => cleanupButton;
        public Button ConfirmButton => confirmButton;
        public bool ConfirmInteractable => confirmButton != null && confirmButton.interactable;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (nextButton != null) nextButton.onClick.AddListener(() => SetPage(1));
            if (prevButton != null) prevButton.onClick.AddListener(() => SetPage(0));
            if (cleanupButton != null) cleanupButton.onClick.AddListener(OnCleanup);
            if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirm);
        }

        /// <summary>결산 단계에 새로 들어올 때: 1쪽으로 돌아간다.</summary>
        public void Open()
        {
            Wire();
            page = 0;
            if (errorText != null) errorText.text = "";
        }

        public void SetPage(int value)
        {
            page = Mathf.Clamp(value, 0, 1);
            Redraw();
        }

        public void Refresh(GameSession s, ItemTable itemTable)
        {
            Wire();
            session = s;
            items = itemTable;
            Redraw();
        }

        // ── 그리기 ──────────────────────────────────────────────

        void Redraw()
        {
            if (session == null) return;
            var report = session.Settlement;
            if (report == null) return;

            if (dayText != null) dayText.text = "DAY " + report.Day;
            if (page1 != null) page1.SetActive(page == 0);
            if (page2 != null) page2.SetActive(page == 1);

            if (page == 0) DrawPage1(report);
            else DrawPage2(report);

            bool overflow = session.Shop.Warehouse.Overflow > 0;
            SetActive(nextButton, page == 0);
            SetActive(prevButton, page == 1);
            SetActive(cleanupButton, page == 1 && overflow);
            SetActive(confirmButton, page == 1);
            if (confirmButton != null)
            {
                bool ok = session.CanContinue().Ok;
                confirmButton.interactable = ok;
                if (confirmGroup != null) confirmGroup.alpha = ok ? 1f : 0.5f;
            }
        }

        static void SetActive(Button button, bool on)
        {
            if (button != null) button.gameObject.SetActive(on);
        }

        void DrawPage1(SettlementReport report)
        {
            Set(revenueValue, "+" + UiText.Gold(report.Revenue));
            long cost = report.PurchaseCost + report.UpkeepPaid + report.OtherCost;
            Set(costValue, "−" + UiText.Gold(cost));

            for (int i = 0; i < salesRows.Length; i++)
            {
                var row = salesRows[i];
                if (i >= report.Sales.Count)
                {
                    Show(row, false);
                    continue;
                }
                var sale = report.Sales[i];
                Show(row, true);
                SetIcon(row, SkinKeys.Icon(sale.Product));
                Set(row.label, NameOf(sale.Product));
                Set(row.value, "+" + UiText.Gold(sale.Revenue));
            }

            // 재료 매입(0개인 재료는 숨김) → 유지비 → 기타.
            int slot = 0;
            for (int i = 0; i < report.Purchases.Count && slot < costRows.Length; i++)
            {
                var purchase = report.Purchases[i];
                if (purchase.Quantity <= 0) continue;
                var row = costRows[slot++];
                Show(row, true);
                SetIcon(row, SkinKeys.Icon(purchase.Item));
                Set(row.label, NameOf(purchase.Item) + " " + purchase.Quantity + "개");
                Set(row.value, "−" + UiText.Gold(purchase.Cost));
                Set(row.note, "");
            }

            int upkeepSlot = ShopCatalog.TradeMaterials.Count; // 유지비·기타는 뒤쪽 고정 칸.
            var upkeep = costRows.Length > upkeepSlot ? costRows[upkeepSlot] : null;
            var other = costRows.Length > upkeepSlot + 1 ? costRows[upkeepSlot + 1] : null;
            for (; slot < upkeepSlot && slot < costRows.Length; slot++) Show(costRows[slot], false);

            if (upkeep != null)
            {
                bool any = report.UpkeepPaid > 0 || report.UpkeepUnpaid > 0;
                Show(upkeep, any);
                Set(upkeep.label, "유지비");
                Set(upkeep.value, "−" + UiText.Gold(report.UpkeepPaid));
                Set(upkeep.note, report.UpkeepUnpaid > 0 ? "미납 " + UiText.Gold(report.UpkeepUnpaid) : "");
            }
            if (other != null)
            {
                Show(other, report.OtherCost > 0);
                Set(other.label, "기타(연구비 등)");
                Set(other.value, "−" + UiText.Gold(report.OtherCost));
            }

            DrawFutures(report.Futures);

            if (profitValue != null)
            {
                bool gain = report.NetProfit >= 0;
                profitValue.text = (gain ? "+" : "−") + UiText.Gold(Math.Abs(report.NetProfit));
                profitValue.color = gain ? UiColors.Fall : UiColors.Warning;
            }
        }

        // 선물 거래 줄: 값이 0인 줄은 숨기고, 아무 줄도 없으면 머리줄도 숨긴다. 순수익(NetProfit)에는 이미 NetEffect가 들어 있다.
        // 증거금 반환은 맡겼던 돈이 돌아온 것이라 순수익에 들어가지 않는 참고 줄이다.
        void DrawFutures(FuturesReceipt receipt)
        {
            receipt = receipt ?? FuturesReceipt.Empty;
            long[] values = { receipt.Received, receipt.MarginReturned, receipt.MarginForfeited, receipt.GoodsCost, receipt.Fee };
            string[] labels =
            {
                FuturesText.ReceivedLabel, FuturesText.MarginReturnedLabel, FuturesText.MarginForfeitedLabel,
                FuturesText.GoodsCostLabel, FuturesText.FeeLabel,
            };
            bool[] income = { true, true, false, false, false };

            bool any = false;
            for (int i = 0; futuresRows != null && i < futuresRows.Length; i++)
            {
                var row = futuresRows[i];
                bool show = i < values.Length && values[i] > 0;
                Show(row, show);
                if (!show) continue;
                any = true;
                Set(row.label, labels[i]);
                Set(row.value, (income[i] ? "+" : "−") + UiText.Gold(values[i]));
                if (i == 1 && row.value != null) row.value.color = UiColors.Muted; // 참고 줄
            }
            if (futuresHeader != null) futuresHeader.SetActive(any);
            if (futuresGap != null) futuresGap.SetActive(any);
            if (futuresNet != null)
            {
                futuresNet.text = FuturesText.SignedGold(receipt.NetEffect);
                futuresNet.color = receipt.NetEffect >= 0 ? UiColors.Fall : UiColors.Warning;
            }
        }

        void DrawPage2(SettlementReport report)
        {
            // 공방: 만든 것만. 없으면 안내 한 줄.
            for (int i = 0; i < craftedRows.Length; i++)
            {
                var row = craftedRows[i];
                if (i >= report.Crafted.Count)
                {
                    Show(row, false);
                    continue;
                }
                var crafted = report.Crafted[i];
                Show(row, true);
                SetIcon(row, SkinKeys.Icon(crafted.Product));
                Set(row.label, NameOf(crafted.Product));
                Set(row.value, crafted.Quantity + "개");
            }
            if (craftedEmpty != null) craftedEmpty.SetActive(report.Crafted.Count == 0);

            // 창고 현황
            var shop = session.Shop;
            var warehouse = shop.Warehouse;
            Set(usageText, warehouse.Used + " / " + warehouse.EffectiveCapacity);
            float fill = warehouse.EffectiveCapacity > 0 ? warehouse.Used / (float)warehouse.EffectiveCapacity : 0f;
            bool red = warehouse.Overflow > 0;
            if (gaugeFill != null) gaugeFill.fillAmount = Mathf.Clamp01(fill);
            if (gaugeFillSkin != null) gaugeFillSkin.SetKey(red ? SkinKeys.GaugeFillRed : SkinKeys.GaugeFillYellow);

            // 표: 창고에 재고가 있는 품목만
            int slot = 0;
            foreach (var item in shop.Items)
            {
                if (item.InWarehouse <= 0 || slot >= tableRows.Length) continue;
                var row = tableRows[slot++];
                Show(row, true);
                SetIcon(row, SkinKeys.Icon(item.Item));
                Set(row.label, NameOf(item.Item));
                Set(row.value, item.InWarehouse.ToString());
                Set(row.note, item.AverageCost > 0 ? item.AverageCost + "G" : "-");
            }
            for (; slot < tableRows.Length; slot++) Show(tableRows[slot], false);

            if (warningBox != null) warningBox.SetActive(warehouse.Overflow > 0);
        }

        static void Show(Row row, bool on)
        {
            if (row != null && row.root != null) row.root.SetActive(on);
        }

        static void SetIcon(Row row, string key)
        {
            if (row.icon != null) row.icon.SetKey(key);
        }

        static void Set(TMP_Text label, string text)
        {
            if (label != null) label.text = text;
        }

        string NameOf(ItemId id) => items != null ? items.DisplayNameOf(id) : id.ToString();

        // ── 버튼 ────────────────────────────────────────────────

        void OnCleanup()
        {
            var popup = CleanupPopup.Instance;
            if (popup != null && session != null) popup.Open(session, items);
        }

        void OnConfirm()
        {
            if (session == null) return;
            var result = session.Continue();
            if (!result.Ok && errorText != null) errorText.text = UiText.ErrorText(result.Error);
        }
    }
}
