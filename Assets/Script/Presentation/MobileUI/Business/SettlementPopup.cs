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
    /// 영업 결산 창(Settlement 단계의 모달; 뒤에는 마지막 모습의 영업 화면이 있다). 2~3쪽이다(UX-015/016/017).
    ///  1쪽: 매출 · 지출 · 평가 손익 + 아래 고정 박스(순이익, 소지금).
    ///  2쪽: 공방 가공 결과.
    ///  3쪽: 체결 계약 · 만료 계약(오늘 보여 줄 것이 없으면 통째로 건너뛴다 → 2쪽이 마지막).
    /// 줄은 <see cref="SettlementRowView"/> 하나로 그리고, 쪽마다 내용을 다시 채운다(풀에서 재사용). 넘치면 스크롤 + 아래 페이드·막대(<see cref="ScrollIndicator"/>).
    /// 세션을 읽기만 하고 Changed마다 라우터가 <see cref="Refresh"/>를 부른다(정리하면 숫자가 바뀐다). 쪽 번호는 새로 열 때만 되돌린다.
    /// [확인](마지막 쪽)은 <c>session.Continue()</c>(→ 밤)다. 창고가 넘친 채면 세션이 거절하므로 [확인]은 꺼 두고 [정리하기]를 띄운다.
    /// 창고 현황 표는 두지 않는다(UX-017) — 창고는 결산 창이 아니라 창고 탭에서 본다.
    /// </summary>
    public sealed class SettlementPopup : MonoBehaviour
    {
        /// <summary>줄 풀(위에서부터 차례로 꺼내 쓰고, 남은 줄은 끈다).</summary>
        sealed class Pool
        {
            readonly RectTransform parent;
            readonly SettlementRowView prefab;
            readonly List<SettlementRowView> rows = new List<SettlementRowView>();
            int cursor;

            public Pool(RectTransform parent, SettlementRowView prefab)
            {
                this.parent = parent;
                this.prefab = prefab;
            }

            public void Begin() => cursor = 0;

            public SettlementRowView Next()
            {
                if (cursor == rows.Count) rows.Add(Instantiate(prefab, parent, false));
                var row = rows[cursor];
                row.transform.SetSiblingIndex(cursor);
                cursor++;
                return row;
            }

            public void End()
            {
                for (int i = cursor; i < rows.Count; i++) rows[i].Hide();
            }
        }

        [Tooltip("모달 틀(튜토리얼 하이라이트용)")]
        [SerializeField] RectTransform frame;

        [Header("머리글")]
        [SerializeField] TMP_Text dayText;
        [Tooltip("쪽 점 3개. 쪽이 2개뿐이면 마지막 점을 끈다")]
        [SerializeField] Image[] dots;

        [Header("쪽")]
        [SerializeField] SettlementRowView rowPrefab;
        [Tooltip("1쪽: 스크롤 + 아래 고정 박스")]
        [SerializeField] GameObject page1Root;
        [SerializeField] ScrollRect scroll1;
        [SerializeField] RectTransform content1;
        [SerializeField] TMP_Text profitValue;
        [SerializeField] TMP_Text goldValue;
        [Tooltip("1쪽 마감 박스의 '선물 거래' 줄. 선물로 오간 돈이 0이면 숨기고 순이익·소지금 줄을 가운데로 올린다")]
        [SerializeField] GameObject futuresRow;
        [SerializeField] TMP_Text futuresValue;
        [SerializeField] RectTransform profitRows;
        [Tooltip("2·3쪽이 함께 쓰는 스크롤")]
        [SerializeField] GameObject page2Root;
        [SerializeField] ScrollRect scroll2;
        [SerializeField] RectTransform content2;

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
        bool scrollToTop;
        Pool pool1, pool2;

        public RectTransform Frame => frame;
        public int Page => page;
        /// <summary>마지막 쪽 번호(0부터). 3쪽(계약)이 비면 1.</summary>
        public int LastPage => session != null && session.Settlement != null && session.Settlement.HasFuturesPage ? 2 : 1;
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
            if (nextButton != null) nextButton.onClick.AddListener(() => SetPage(page + 1));
            if (prevButton != null) prevButton.onClick.AddListener(() => SetPage(page - 1));
            if (cleanupButton != null) cleanupButton.onClick.AddListener(OnCleanup);
            if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirm);
        }

        /// <summary>결산 단계에 새로 들어올 때: 1쪽으로 돌아간다.</summary>
        public void Open()
        {
            Wire();
            page = 0;
            scrollToTop = true;
            if (errorText != null) errorText.text = "";
        }

        public void SetPage(int value)
        {
            page = Mathf.Clamp(value, 0, LastPage);
            scrollToTop = true;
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
            if (pool1 == null && rowPrefab != null)
            {
                pool1 = new Pool(content1, rowPrefab);
                pool2 = new Pool(content2, rowPrefab);
            }

            int last = LastPage;
            page = Mathf.Clamp(page, 0, last);
            if (dayText != null) dayText.text = "DAY " + report.Day;
            if (page1Root != null) page1Root.SetActive(page == 0);
            if (page2Root != null) page2Root.SetActive(page > 0);
            DrawDots(last);

            if (pool1 != null)
            {
                if (page == 0) DrawPage1(report);
                else if (page == 1) DrawPage2(report);
                else DrawPage3(report);
            }
            if (scrollToTop)
            {
                scrollToTop = false;
                var scroll = page == 0 ? scroll1 : scroll2;
                if (scroll != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                    scroll.verticalNormalizedPosition = 1f;
                }
            }

            bool overflow = session.Shop.Warehouse.Overflow > 0;
            bool isLast = page == last;
            SetActive(nextButton, !isLast);
            SetActive(prevButton, page > 0);
            SetActive(cleanupButton, isLast && overflow);
            SetActive(confirmButton, isLast);
            if (confirmButton != null)
            {
                bool ok = session.CanContinue().Ok;
                confirmButton.interactable = ok;
                if (confirmGroup != null) confirmGroup.alpha = ok ? 1f : 0.5f;
            }
            // 오류가 없으면 창고 초과 안내를 이 줄에 띄운다(창고 표를 없앤 대신).
            if (errorText != null && isLast && overflow && string.IsNullOrEmpty(errorText.text))
                errorText.text = "창고가 가득 찼어요. [정리하기]로 물건을 정리하세요.";
            else if (errorText != null && !overflow && errorText.text.StartsWith("창고가 가득"))
                errorText.text = "";
        }

        void DrawDots(int last)
        {
            if (dots == null) return;
            for (int i = 0; i < dots.Length; i++)
            {
                if (dots[i] == null) continue;
                dots[i].gameObject.SetActive(i <= last);
                var c = dots[i].color;
                c.a = i == page ? 1f : 0.3f;
                dots[i].color = c;
            }
        }

        static void SetActive(Button button, bool on)
        {
            if (button != null) button.gameObject.SetActive(on);
        }

        // ── 1쪽: 매출 · 지출 · 평가 손익 ─────────────────────────

        void DrawPage1(SettlementReport report)
        {
            pool1.Begin();

            // 매출
            pool1.Next().ShowHeader(SkinKeys.IconGold, "매출", SignedGold(report.Revenue), report.Revenue > 0 ? UiColors.ProfitOnDark : UiColors.Cream);
            pool1.Next().ShowColumns("품목", "판매 수량", "금액");
            int soldRows = 0;
            foreach (var sale in report.Sales)
            {
                if (sale.Quantity <= 0) continue;
                soldRows++;
                pool1.Next().ShowData(SkinKeys.Icon(sale.Product), NameOf(sale.Product), sale.Quantity + "개", SignedGold(sale.Revenue), UiColors.ProfitOnDark);
            }
            if (soldRows == 0) pool1.Next().ShowInfo("오늘 판매한 물건이 없어요.", UiColors.Muted);
            pool1.Next().ShowSpacer(16f);

            // 지출(0인 줄은 숨긴다)
            pool1.Next().ShowHeader(SkinKeys.IconGold, "지출", SignedGold(-report.Expenses), report.Expenses > 0 ? UiColors.Warning : UiColors.Cream);
            foreach (var purchase in report.Purchases)
            {
                if (purchase.Quantity <= 0 && purchase.Cost <= 0) continue;
                pool1.Next().ShowData(SkinKeys.Icon(purchase.Item), NameOf(purchase.Item), purchase.Quantity + "개", SignedGold(-purchase.Cost), UiColors.Warning);
            }
            ExpenseLine(pool1, "유지비", report.UpkeepPaid);
            if (report.UpkeepUnpaid > 0) pool1.Next().ShowInfo("미납 " + UiText.GoldSpaced(report.UpkeepUnpaid), UiColors.Warning);
            ExpenseLine(pool1, "수리비", report.OtherCost);
            ExpenseLine(pool1, "수리비(습격)", report.RaidRepairPaid);

            // 평가 손익
            if (report.SaleProfits.Count > 0)
            {
                pool1.Next().ShowSpacer(16f);
                long total = report.SaleProfitTotal;
                pool1.Next().ShowHeader(SkinKeys.IconGold, "평가 손익", SignedGold(total), ProfitColor(total));
                pool1.Next().ShowColumns("품목", "평단가", "이익");
                foreach (var row in report.SaleProfits)
                {
                    string name = NameOf(row.Product) + (row.IsFuturesSale ? " <size=24><color=#E8B04A>선매도</color></size>" : "");
                    pool1.Next().ShowData(SkinKeys.Icon(row.Product), name, UiText.GoldSpaced(row.AverageCost), SignedGold(row.Profit), ProfitColor(row.Profit));
                }
            }
            pool1.End();

            if (profitValue != null)
            {
                profitValue.text = SignedGold(report.NetProfit);
                profitValue.color = ProfitColor(report.NetProfit);
            }
            if (goldValue != null) goldValue.text = UiText.GoldSpaced(report.GoldNow);

            bool hasFutures = report.FuturesMoney != 0;
            if (futuresRow != null) futuresRow.SetActive(hasFutures);
            if (futuresValue != null)
            {
                futuresValue.text = SignedGold(report.FuturesMoney);
                futuresValue.color = ProfitColor(report.FuturesMoney);
            }
            // 선물 줄이 없으면 두 줄을 올려 박스 안 가운데에 둔다.
            if (profitRows != null) profitRows.anchoredPosition = new Vector2(0f, hasFutures ? 0f : 36f);
        }

        static void ExpenseLine(Pool pool, string name, long amount)
        {
            if (amount <= 0) return;
            pool.Next().ShowData(SkinKeys.IconGold, name, "", SignedGold(-amount), UiColors.Warning);
        }

        // ── 2쪽: 공방 가공 결과 ──────────────────────────────────

        void DrawPage2(SettlementReport report)
        {
            pool2.Begin();
            pool2.Next().ShowHeader(SkinKeys.IconTopbarWorkshop, "공방 가공 결과", "공방 " + report.WorkshopUsed + " / " + report.WorkshopCapacity, UiColors.Cream);
            pool2.Next().ShowColumns("만든 물건", "투입 재료", "개당 원가");
            foreach (var row in report.CraftedDetails)
            {
                pool2.Next().ShowData(SkinKeys.Icon(row.Product), NameOf(row.Product) + " +" + row.Quantity,
                    NameOf(row.Material) + " " + row.MaterialQuantity, UiText.GoldSpaced(row.UnitCost), UiColors.Cream);
            }
            if (report.CraftedDetails.Count == 0) pool2.Next().ShowInfo("오늘 가공한 물건이 없습니다.", UiColors.Muted);
            pool2.Next().ShowSpacer(12f);
            pool2.Next().ShowInfo("가공한 물건은 내일부터 팔 수 있어요.", UiColors.Muted);
            pool2.End();
        }

        // ── 3쪽: 체결 · 만료 계약 ────────────────────────────────

        void DrawPage3(SettlementReport report)
        {
            pool2.Begin();
            if (report.FuturesOpened.Count > 0)
            {
                long sum = report.FuturesOpenedMoney;
                pool2.Next().ShowHeader(SkinKeys.IconGold, "체결 계약", SignedGold(sum), sum < 0 ? UiColors.Warning : UiColors.Cream);
                pool2.Next().ShowColumns("품목", "만기", "증거금");
                foreach (var c in report.FuturesOpened)
                {
                    pool2.Next().ShowData(SkinKeys.Icon(c.Item), NameOf(c.Item) + " " + TypeName(c.Type), c.MaturityDay + "일 차", SignedGold(-c.Margin), UiColors.Warning);
                    if (c.Fee > 0) pool2.Next().ShowData(null, "   수수료", "", SignedGold(-c.Fee), UiColors.Warning);
                }
            }
            if (report.FuturesOpened.Count > 0 && report.FuturesExpired.Count > 0) pool2.Next().ShowSpacer(16f);
            if (report.FuturesExpired.Count > 0)
            {
                long sum = report.FuturesExpiredMoney;
                pool2.Next().ShowHeader(SkinKeys.IconGold, "만료 계약", SignedGold(sum), sum == 0 ? UiColors.Cream : ProfitColor(sum));
                foreach (var e in report.FuturesExpired) DrawExpired(e);
            }
            pool2.End();
        }

        void DrawExpired(FuturesExpiredRow e)
        {
            string outcome;
            switch (e.Outcome)
            {
                case FuturesOutcome.Delivered: outcome = "인도 완료"; break;
                case FuturesOutcome.PartialDelivered: outcome = "일부 인도 " + e.QuantityDelivered + "/" + e.Required; break;
                case FuturesOutcome.Extended: outcome = "연장"; break;
                default: outcome = "취소"; break;
            }
            pool2.Next().ShowData(SkinKeys.Icon(e.Item), NameOf(e.Item) + " " + TypeName(e.Type), outcome, "", UiColors.Cream);
            if (e.GoldPaid > 0) pool2.Next().ShowData(null, "   잔금", "", SignedGold(-e.GoldPaid), UiColors.Warning);
            if (e.GoldReceived > 0) pool2.Next().ShowData(null, "   대금", "", SignedGold(e.GoldReceived), UiColors.ProfitOnDark);
            if (e.MarginReturned > 0) pool2.Next().ShowData(null, "   반환 증거금", "", SignedGold(e.MarginReturned), UiColors.ProfitOnDark);
            if (e.Outcome == FuturesOutcome.Extended)
                pool2.Next().ShowInfo("   만기 연장, 내일 다시 확인", UiColors.Muted);
            else if (e.Outcome == FuturesOutcome.CancelledNoCash)
                pool2.Next().ShowInfo("   잔금 부족", UiColors.Warning);
            else if (e.Outcome == FuturesOutcome.CancelledShortStock)
                pool2.Next().ShowInfo("   " + e.Required + "개 필요, 보유 " + e.Held + "개", UiColors.Warning);
            // 몰수된 증거금은 이미 낸 돈이라 묶음 합계에 넣지 않는다 — 참고용 빨간 줄.
            if (e.MarginForfeited > 0) pool2.Next().ShowInfo("   몰수된 증거금 " + UiText.GoldSpaced(e.MarginForfeited), UiColors.Warning);
        }

        // ── 글자 도우미 ──────────────────────────────────────────

        static string TypeName(FuturesType type) => type == FuturesType.Leverage ? "선매입" : "선매도";

        static Color ProfitColor(long value) => value < 0 ? UiColors.Warning : value > 0 ? UiColors.ProfitOnDark : UiColors.Cream;

        /// <summary>"+2,000 G" / "−2,000 G" / "0 G".</summary>
        static string SignedGold(long value)
        {
            if (value == 0) return UiText.GoldSpaced(0);
            return (value > 0 ? "+" : "−") + UiText.GoldSpaced(Math.Abs(value));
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
