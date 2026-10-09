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
    /// 밤 단계의 임시 화면(정식 화면 6e가 만들어지기 전까지). 스냅샷을 짧은 글로 요약해 보여 주고
    /// "계속" 버튼으로 <c>session.Continue()</c>를 부른다. 영업·결산은 BusinessScreen·SettlementPopup이 맡는다.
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
