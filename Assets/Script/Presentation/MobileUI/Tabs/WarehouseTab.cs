using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 창고 탭: 위쪽 "창고 현황" 상자(게이지·초과·손상 안내)와 품목 표(전체/창고/매대/공방/평단가/비고). CTA는 없다.
    /// 표의 행은 재료 4종 → 완제품 4종 순서이고, 재료는 매대 "-", 완제품은 공방 "-"로 보여 준다.
    /// </summary>
    public sealed class WarehouseTab : ShopTabView
    {
        [Serializable]
        public class Row
        {
            public SkinImage icon;
            public TMP_Text itemName;
            public TMP_Text total;
            public TMP_Text warehouse;
            public TMP_Text counter;
            public TMP_Text workshop;
            public TMP_Text averageCost;
            public TMP_Text note;
        }

        [Header("현황 상자")]
        [SerializeField] TMP_Text usageText;
        [SerializeField] Image gaugeFill;
        [SerializeField] SkinImage gaugeFillSkin;
        [SerializeField] TMP_Text overflowText;
        [SerializeField] TMP_Text damagedText;

        [Header("표(재료 4 → 완제품 4)")]
        [SerializeField] Row[] rows;

        public override string IllustrationKey => SkinKeys.IllustWarehouse;

        public override void Refresh(GameSession session, ItemTable items, EventTable events)
        {
            if (session == null) return;
            var shop = session.Shop;
            var warehouse = shop.Warehouse;

            if (usageText != null) usageText.text = warehouse.Used + " / " + warehouse.EffectiveCapacity;
            float fill = warehouse.EffectiveCapacity > 0 ? warehouse.Used / (float)warehouse.EffectiveCapacity : 0f;
            bool red = warehouse.Overflow > 0 || fill >= 0.9f;
            if (gaugeFill != null) gaugeFill.fillAmount = Mathf.Clamp01(fill);
            if (gaugeFillSkin != null) gaugeFillSkin.SetKey(red ? SkinKeys.GaugeFillRed : SkinKeys.GaugeFillYellow);

            if (overflowText != null)
            {
                overflowText.gameObject.SetActive(warehouse.Overflow > 0);
                overflowText.text = "창고 초과 " + warehouse.Overflow + "개 — 영업 개시 전에 정리해야 합니다";
            }
            if (damagedText != null)
            {
                damagedText.gameObject.SetActive(warehouse.Damaged);
                if (warehouse.Damaged)
                {
                    int percent = warehouse.BaseCapacity > 0 ? Mathf.RoundToInt(warehouse.EffectiveCapacity * 100f / warehouse.BaseCapacity) : 0;
                    damagedText.text = "습격으로 손상됨: 용량 " + percent + "%" + (warehouse.RepairScheduled ? " · 수리 예약됨" : "");
                }
            }

            for (int i = 0; i < rows.Length; i++)
            {
                var id = i < ItemIds.Materials.Length ? ItemIds.Materials[i] : ItemIds.Products[i - ItemIds.Materials.Length];
                bool material = i < ItemIds.Materials.Length;
                var data = shop.ItemOf(id);
                var row = rows[i];
                int held = data.InWarehouse + data.OnCounter + data.InWorkshop;

                if (row.icon != null) row.icon.SetKey(SkinKeys.Icon(id));
                Set(row.itemName, NameOf(items, id));
                Set(row.total, held.ToString());
                Set(row.warehouse, data.InWarehouse.ToString());
                Set(row.counter, material ? "-" : data.OnCounter.ToString());
                Set(row.workshop, material ? data.InWorkshop.ToString() : "-");
                Set(row.averageCost, held > 0 ? data.AverageCost + "G" : "-");
                Set(row.note, material ? "원재료" : "제품");
            }
        }

        static void Set(TMP_Text label, string text)
        {
            if (label != null) label.text = text;
        }
    }
}
