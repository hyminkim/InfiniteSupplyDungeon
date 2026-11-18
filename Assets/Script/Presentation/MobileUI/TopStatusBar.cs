using System;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 상단 상태 바. 창고·매대·공방 게이지와 소지금, 그리고 왼쪽 아래의 날짜 판. <c>session.Shop</c>과 <c>session.Day</c>만 읽는다.
    /// 경고(라벨 빨강 + 경고 아이콘): 창고 사용량 90% 이상이거나 초과분이 있을 때, 매대·공방이 비어 있을 때.
    /// </summary>
    public sealed class TopStatusBar : MonoBehaviour
    {
        static readonly Color NormalName = new Color32(0xEA, 0xD9, 0xB0, 0xFF);
        static readonly Color NormalValue = new Color32(0xFF, 0xF3, 0xD6, 0xFF);
        static readonly Color WarningColor = new Color32(0xE0, 0x5A, 0x4A, 0xFF);

        [Serializable]
        public class Section
        {
            public TMP_Text nameLabel;
            public TMP_Text valueLabel;
            /// <summary>없을 수 있다(소지금 구역).</summary>
            public Image gaugeFill;
            public SkinImage gaugeFillSkin;
            public GameObject warningIcon;
        }

        [SerializeField] Section warehouse;
        [SerializeField] Section counter;
        [SerializeField] Section workshop;
        [SerializeField] Section gold;
        [SerializeField] TMP_Text dayLabel;

        /// <summary>소지금 구역(튜토리얼 하이라이트용). 값 글자의 부모 구역이다.</summary>
        public RectTransform GoldRect => gold != null && gold.valueLabel != null ? gold.valueLabel.transform.parent as RectTransform : null;

        public void Refresh(GameSession session)
        {
            if (session == null) return;
            var shop = session.Shop;

            bool warehouseWarning = shop.Warehouse.Overflow > 0 ||
                                    (shop.Warehouse.EffectiveCapacity > 0 && shop.Warehouse.Used * 10L >= shop.Warehouse.EffectiveCapacity * 9L);
            Apply(warehouse, shop.Warehouse.Used, shop.Warehouse.EffectiveCapacity, warehouseWarning);
            Apply(counter, shop.Counter.Used, shop.Counter.Capacity, shop.Counter.Used == 0);
            Apply(workshop, shop.Workshop.Used, shop.Workshop.Capacity, shop.Workshop.Used == 0);

            if (gold.valueLabel != null) gold.valueLabel.text = UiText.Gold(shop.Gold);
            if (dayLabel != null) dayLabel.text = "DAY " + session.Day;
        }

        static void Apply(Section section, int used, int capacity, bool warning)
        {
            if (section == null) return;

            if (section.valueLabel != null)
            {
                section.valueLabel.text = used + " / " + capacity;
                section.valueLabel.color = warning ? WarningColor : NormalValue;
            }
            if (section.nameLabel != null) section.nameLabel.color = warning ? WarningColor : NormalName;
            if (section.warningIcon != null) section.warningIcon.SetActive(warning);

            if (section.gaugeFill != null)
            {
                section.gaugeFill.fillAmount = capacity > 0 ? Mathf.Clamp01(used / (float)capacity) : 0f;
                if (section.gaugeFillSkin != null)
                    section.gaugeFillSkin.SetKey(warning ? SkinKeys.GaugeFillRed : SkinKeys.GaugeFillYellow);
            }
        }
    }
}
