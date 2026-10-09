using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>게시판의 날짜 배너 한 줄(프리팹 DayBanner에 붙는다).</summary>
    public sealed class BoardDayBanner : MonoBehaviour
    {
        [SerializeField] TMP_Text label;

        public void Set(int day)
        {
            if (label != null) label.text = "DAY " + day;
        }
    }
}
