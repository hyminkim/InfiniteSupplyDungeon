using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// '모험가 보급률' 카드(UX-018): 무기·방어구 / 포션·식량 2x2, 칸마다 아이콘 · 게이지 · %. 30% 미만이면 게이지 빨강.
    /// 순서는 <see cref="AdventurerSupplyView.Rows"/>(무기, 방어구, 포션, 식량). 인구는 어디에도 나오지 않는다.
    /// </summary>
    public sealed class AdventurerSupplyCard : MonoBehaviour
    {
        /// <summary>이 비율 미만이면 게이지가 빨강이다(30%).</summary>
        public const float LowThreshold = 0.30f;

        [SerializeField] SkinImage[] icons;
        [SerializeField] Image[] fills;
        [SerializeField] SkinImage[] fillSkins;
        [SerializeField] TMP_Text[] percents;

        public static bool IsLow(float ratio) => ratio < LowThreshold;

        /// <summary>"82%"(0..1을 0..100으로 반올림).</summary>
        public static string PercentText(float ratio) => Mathf.RoundToInt(Mathf.Clamp01(ratio) * 100f) + "%";

        public void SetData(AdventurerSupplyView supply)
        {
            if (supply == null) return;
            var rows = supply.Rows;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (icons != null && i < icons.Length && icons[i] != null) icons[i].SetKey(SkinKeys.Icon(row.Item));
                if (fills != null && i < fills.Length && fills[i] != null) fills[i].fillAmount = Mathf.Clamp01(row.Ratio);
                if (fillSkins != null && i < fillSkins.Length && fillSkins[i] != null)
                    fillSkins[i].SetKey(IsLow(row.Ratio) ? SkinKeys.GaugeFillRed : SkinKeys.GaugeFillYellow);
                if (percents != null && i < percents.Length && percents[i] != null) percents[i].text = PercentText(row.Ratio);
            }
        }
    }
}
