using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// 상태 보드(<see cref="TradeStatusBoard"/>) 한 줄. 읽기 전용이라 <see cref="PriceRowView"/>보다도
    /// 더 작다 — 등락 색도 슬라이더도 없다.
    ///
    /// 라벨은 행을 만들 때 한 번, 값은 매 갱신마다 — 드래그 중 매 프레임 들어오는 경로라
    /// 행을 다시 만들지 않는다.
    /// </summary>
    public class StatusRowView : MonoBehaviour
    {
        [SerializeField] TMP_Text labelText;
        [SerializeField] TMP_Text valueText;

        public void Bind(string label)
        {
            if (labelText != null) labelText.text = label;
        }

        public void SetValue(string value)
        {
            if (valueText != null) valueText.text = value;
        }
    }
}
