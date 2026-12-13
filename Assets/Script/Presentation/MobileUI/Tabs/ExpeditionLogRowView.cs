using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 원정 기록 한 줄(정보 탭 던전 하위 탭). DAY n · 결과 아이콘(원 안의 기호)+문구 · 2x2 보급률 미니 게이지 · +n%.
    /// 오늘 줄은 '?'와 '오늘 밤', 남은 날은 흐린 빈 원만 보인다.
    /// </summary>
    public sealed class ExpeditionLogRowView : MonoBehaviour
    {
        public const string SuccessSymbol = "○";
        public const string FailSymbol = "╳";
        public const string GreatSymbol = "★";
        public const string TodaySymbol = "?";

        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text dayLabel;
        [SerializeField] TMP_Text symbol;
        [SerializeField] TMP_Text resultText;
        [SerializeField] GameObject gridGroup;
        [SerializeField] SkinImage[] icons;
        [SerializeField] Image[] fills;
        [SerializeField] SkinImage[] fillSkins;
        [SerializeField] TMP_Text damageText;

        /// <summary>결과 등급의 기호·문구·색.</summary>
        public static (string symbol, string text, Color color) GradeLook(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return (GreatSymbol, "대성공", UiColors.Gold);
                case OutcomeGrade.Success: return (SuccessSymbol, "성공", UiColors.ProfitOnDark);
                default: return (FailSymbol, "실패", UiColors.Warning);
            }
        }

        /// <summary>"+14%"(0..1을 반올림한 양수 %).</summary>
        public static string DamageText(float ratio) => "+" + Mathf.RoundToInt(Mathf.Clamp01(ratio) * 100f) + "%";

        public static string DayText(int day) => "DAY " + day;

        public void SetDone(int day, ExpeditionLogRow row)
        {
            Show(day, 1f);
            var look = GradeLook(row.Grade);
            SetResult(look.symbol, look.text, look.color);
            if (gridGroup != null) gridGroup.SetActive(true);
            var rows = row.Supply.Rows;
            for (int i = 0; i < rows.Count; i++)
            {
                if (icons != null && i < icons.Length && icons[i] != null) icons[i].SetKey(SkinKeys.Icon(rows[i].Item));
                if (fills != null && i < fills.Length && fills[i] != null) fills[i].fillAmount = Mathf.Clamp01(rows[i].Ratio);
                if (fillSkins != null && i < fillSkins.Length && fillSkins[i] != null)
                    fillSkins[i].SetKey(AdventurerSupplyCard.IsLow(rows[i].Ratio) ? SkinKeys.GaugeFillRed : SkinKeys.GaugeFillYellow);
            }
            if (damageText != null)
            {
                damageText.gameObject.SetActive(true);
                damageText.text = DamageText(row.HpDamageRatio);
                damageText.color = UiColors.ProfitOnDark;
            }
        }

        public void SetToday(int day)
        {
            Show(day, 0.6f);
            SetResult(TodaySymbol, "오늘 밤", UiColors.Cream);
            HideDetails();
        }

        public void SetFuture(int day)
        {
            Show(day, 0.32f);
            SetResult("", "", UiColors.Cream);
            HideDetails();
        }

        void Show(int day, float alpha)
        {
            if (group != null) group.alpha = alpha;
            if (dayLabel != null) dayLabel.text = DayText(day);
        }

        void SetResult(string symbolText, string text, Color color)
        {
            if (symbol != null) { symbol.text = symbolText; symbol.color = color; }
            if (resultText != null) { resultText.text = text; resultText.color = color; }
        }

        void HideDetails()
        {
            if (gridGroup != null) gridGroup.SetActive(false);
            if (damageText != null) damageText.gameObject.SetActive(false);
        }
    }
}
