using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>게시판의 소문 카드 한 장(프리팹 RumourCard에 붙는다). 왼쪽 길드 아이콘 + 오른쪽 글(소문의 출처는 모험가 길드 하나뿐이다).</summary>
    public sealed class BoardRumourCard : MonoBehaviour
    {
        [SerializeField] SkinImage icon;
        [SerializeField] TMP_Text text;

        public void Set(string rumourText)
        {
            if (icon != null)
            {
                icon.gameObject.SetActive(true);
                icon.SetKey(SkinKeys.IconRumourGuild);
            }
            if (text != null) text.text = rumourText;
        }

        /// <summary>소문이 없던 날의 카드(아이콘 없음).</summary>
        public void SetQuiet(string message)
        {
            if (icon != null) icon.gameObject.SetActive(false);
            if (text != null) text.text = message;
        }
    }
}
