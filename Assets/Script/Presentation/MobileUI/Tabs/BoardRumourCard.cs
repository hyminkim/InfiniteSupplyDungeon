using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>게시판의 소문 카드 한 장(프리팹 RumourCard에 붙는다). 왼쪽 출처 아이콘 + 오른쪽 글.</summary>
    public sealed class BoardRumourCard : MonoBehaviour
    {
        [SerializeField] SkinImage icon;
        [SerializeField] TMP_Text text;

        public void Set(RumourSource source, string phrase)
        {
            if (icon != null)
            {
                icon.gameObject.SetActive(true);
                icon.SetKey(RumourBoardPanel.IconKey(source));
            }
            if (text != null) text.text = phrase;
        }

        /// <summary>소문이 없던 날의 카드(아이콘 없음).</summary>
        public void SetQuiet(string message)
        {
            if (icon != null) icon.gameObject.SetActive(false);
            if (text != null) text.text = message;
        }
    }
}
