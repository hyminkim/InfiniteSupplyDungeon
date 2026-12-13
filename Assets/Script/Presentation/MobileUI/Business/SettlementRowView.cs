using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 결산 창의 한 줄(프리팹 하나로 모든 줄을 그린다): 구역 머리줄 · 열 이름 줄 · 데이터 줄 · 안내(빨강) 줄 · 간격.
    /// 칸은 아이콘 / 이름(label) / 가운데(mid) / 오른쪽 값(value)이고, 줄 종류마다 글자 크기·색·높이만 바꾼다.
    /// </summary>
    public sealed class SettlementRowView : MonoBehaviour
    {
        [SerializeField] Image frame;
        [SerializeField] SkinImage icon;
        [SerializeField] TMP_Text label;
        [SerializeField] TMP_Text mid;
        [SerializeField] TMP_Text value;
        [SerializeField] LayoutElement layout;

        public const float HeaderHeight = 84f;
        public const float RowHeight = 64f;
        public const float ColumnHeight = 44f;
        public const float InfoHeight = 48f;

        void Prepare(float height, bool withFrame, string iconKey)
        {
            gameObject.SetActive(true);
            layout.preferredHeight = height;
            frame.enabled = withFrame;
            icon.gameObject.SetActive(!string.IsNullOrEmpty(iconKey));
            if (!string.IsNullOrEmpty(iconKey)) icon.SetKey(iconKey);
            label.text = mid.text = value.text = "";
        }

        static void Style(TMP_Text text, int size, Color color, bool bold)
        {
            text.fontSize = size;
            text.color = color;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        }

        /// <summary>구역 머리줄: 아이콘 + 이름(36) + 오른쪽 합계(36).</summary>
        public void ShowHeader(string iconKey, string title, string total, Color totalColor)
        {
            Prepare(HeaderHeight, true, iconKey);
            Style(label, UiType.SectionTitle, UiType.SectionTitleColor.dark, true);
            Style(value, UiType.SectionTitle, totalColor, true);
            label.text = title;
            value.text = total;
        }

        /// <summary>열 이름 줄(28, 흐린 색).</summary>
        public void ShowColumns(string first, string second, string third)
        {
            Prepare(ColumnHeight, false, null);
            Style(label, UiType.Label, UiType.LabelColor.dark, false);
            Style(mid, UiType.Label, UiType.LabelColor.dark, false);
            Style(value, UiType.Label, UiType.LabelColor.dark, false);
            label.text = first;
            mid.text = second;
            value.text = third;
        }

        /// <summary>데이터 줄(32). 가운데 칸은 선택.</summary>
        public void ShowData(string iconKey, string name, string middle, string amount, Color amountColor)
        {
            Prepare(RowHeight, false, iconKey);
            Style(label, UiType.Number, UiType.NumberColor.dark, false);
            Style(mid, UiType.Number, UiType.NumberColor.dark, false);
            Style(value, UiType.Number, amountColor, false);
            label.text = name;
            mid.text = middle;
            value.text = amount;
        }

        /// <summary>안내 줄(몰수 증거금·불성립 사유 등): 아이콘 없이 안쪽으로 들여 쓴 한 줄.</summary>
        public void ShowInfo(string text, Color color, int size = UiType.Minor)
        {
            Prepare(InfoHeight, false, null);
            Style(label, size, color, false);
            label.text = text;
        }

        public void ShowSpacer(float height)
        {
            Prepare(height, false, null);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
