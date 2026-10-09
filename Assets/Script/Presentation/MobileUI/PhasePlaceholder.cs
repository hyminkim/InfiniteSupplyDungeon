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
    /// 영업 중·결산·밤 단계의 임시 화면(정식 화면이 만들어지기 전까지). 스냅샷을 짧은 글로 요약해 보여 주고
    /// "계속" 버튼으로 <c>session.Continue()</c>를 부른다. 거절되면 사유와 정리 방법을 보여 준다.
    /// </summary>
    public sealed class PhasePlaceholder : MonoBehaviour
    {
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text body;
        [SerializeField] TMP_Text errorText;
        [SerializeField] Button continueButton;

        GameSession session;
        bool wired;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (continueButton != null) continueButton.onClick.AddListener(OnContinue);
        }

        public void Refresh(GameSession s, ItemTable items, EventTable events)
        {
            Wire();
            session = s;
            if (errorText != null) errorText.text = "";
            if (s == null) return;

            var sb = new StringBuilder();
            switch (s.Phase)
            {
                case GamePhase.Business:
                    SetTitle("영업 중");
                    BuildBusiness(sb, s.Business, items);
                    break;
                case GamePhase.Settlement:
                    SetTitle("결산");
                    BuildSettlement(sb, s.Settlement);
                    break;
                case GamePhase.Night:
                    SetTitle("밤");
                    BuildNight(sb, s.Night);
                    break;
            }
            if (body != null) body.text = sb.ToString();
        }

        void SetTitle(string text)
        {
            if (title != null) title.text = text;
        }

        static string NameOf(ItemTable items, ItemId id) => items != null ? items.DisplayNameOf(id) : id.ToString();

        static void BuildBusiness(StringBuilder sb, BusinessReport report, ItemTable items)
        {
            if (report == null)
            {
                sb.Append("(영업 결과 없음)");
                return;
            }
            foreach (var sold in report.PlayerSold)
                if (sold.Quantity > 0) sb.Append(NameOf(items, sold.Product)).Append(" x").Append(sold.Quantity).Append("  ").Append(UiText.Gold(sold.Revenue)).Append('\n');
            sb.Append("\n총 매출 ").Append(UiText.Gold(report.TotalRevenue));
            sb.Append("\n손님 ").Append(report.CustomerCount).Append("명");
        }

        static void BuildSettlement(StringBuilder sb, SettlementReport report)
        {
            if (report == null)
            {
                sb.Append("(결산 없음)");
                return;
            }
            sb.Append("매출 ").Append(UiText.Gold(report.Revenue)).Append('\n');
            sb.Append("매입비 -").Append(UiText.Gold(report.PurchaseCost)).Append('\n');
            sb.Append("유지비 -").Append(UiText.Gold(report.UpkeepPaid)).Append('\n');
            sb.Append("기타 비용 -").Append(UiText.Gold(report.OtherCost)).Append('\n');
            sb.Append("\n순이익 ").Append(report.NetProfit >= 0 ? "+" : "-").Append(UiText.Gold(System.Math.Abs(report.NetProfit)));
            if (report.Overflow > 0) sb.Append("\n창고 초과 ").Append(report.Overflow).Append("칸");
        }

        static void BuildNight(StringBuilder sb, NightReport report)
        {
            if (report == null)
            {
                sb.Append("(전투 없음)");
                return;
            }
            sb.Append("결과: ").Append(GradeLabel(report.Grade));
        }

        static string GradeLabel(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return "대성공";
                case OutcomeGrade.Success: return "성공";
                default: return "실패";
            }
        }

        void OnContinue()
        {
            if (session == null) return;
            var result = session.Continue();
            if (!result.Ok && errorText != null)
                errorText.text = UiText.ErrorText(result.Error) + "\nDBG 버튼으로 정리하세요";
        }
    }
}
