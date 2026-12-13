using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 정보 탭 던전 하위 탭(UX-006). 위쪽 '모험가' 패널(무기·방어구·포션·식량의 강화 수치 · 보급률 게이지 · %)과
    /// 아래쪽 '원정 기록' 패널(지금 던전의 첫날부터 기한 마지막 날까지 DAY별 한 줄, 스크롤).
    /// 값은 모두 그날 아침 기준이다. 인구·위험도는 어디에도 없다.
    /// </summary>
    public sealed class DungeonPanel : InfoPanel
    {
        [Serializable]
        public class SupplyRow
        {
            public SkinImage icon;
            public TMP_Text itemName;
            public TMP_Text upgrade;
            public Image fill;
            public SkinImage fillSkin;
            public TMP_Text percent;
        }

        [SerializeField] SupplyRow[] supplyRows;
        [SerializeField] TMP_Text logCaption;
        [SerializeField] ScrollRect scroll;
        [SerializeField] RectTransform content;
        [SerializeField] ExpeditionLogRowView rowPrefab;

        readonly List<ExpeditionLogRowView> rows = new List<ExpeditionLogRowView>();

        public ScrollRect Scroll => scroll;
        public IReadOnlyList<ExpeditionLogRowView> LogRows => rows;

        /// <summary>패널의 항목 이름(무기·방어구·포션·식량). 아이템 표시 이름(철검 등)이 아니라 역할 이름이다.</summary>
        public static string SupplyName(ItemId item)
        {
            switch (item)
            {
                case ItemId.IronSword: return "무기";
                case ItemId.LeatherArmor: return "방어구";
                case ItemId.Potion: return "포션";
                case ItemId.Rations: return "식량";
                default: return item.ToString();
            }
        }

        /// <summary>"강화 +2" / 식량(-1)은 "강화 -".</summary>
        public static string UpgradeText(int level) => level < 0 ? "강화 -" : "강화 +" + level;

        /// <summary>"던전 1 · 기한 7일".</summary>
        public static string LogCaptionText(int dungeonNumber, int deadlineDays) => "던전 " + dungeonNumber + " · 기한 " + deadlineDays + "일";

        /// <summary>현재 날(<paramref name="today"/>)이 던전 며칠째(<paramref name="dayInDungeon"/>)일 때 k번째(1부터) 줄의 절대 날짜.</summary>
        public static int AbsoluteDay(int today, int dayInDungeon, int k) => today - dayInDungeon + k;

        void OnEnable() { if (scroll != null) scroll.verticalNormalizedPosition = 1f; }

        public override void Refresh(GameSession session, ItemTable items)
        {
            if (session == null) return;
            DrawSupply(session.AdventurerSupply);
            DrawLog(session);
        }

        void DrawSupply(AdventurerSupplyView supply)
        {
            if (supply == null || supplyRows == null) return;
            var data = supply.Rows;
            for (int i = 0; i < supplyRows.Length && i < data.Count; i++)
            {
                var ui = supplyRows[i];
                var row = data[i];
                if (ui.icon != null) ui.icon.SetKey(SkinKeys.Icon(row.Item));
                if (ui.itemName != null) ui.itemName.text = SupplyName(row.Item);
                if (ui.upgrade != null)
                {
                    ui.upgrade.text = UpgradeText(row.UpgradeLevel);
                    ui.upgrade.color = row.UpgradeLevel < 0 ? UiColors.Muted : UiColors.Cream;
                }
                if (ui.fill != null) ui.fill.fillAmount = Mathf.Clamp01(row.Ratio);
                if (ui.fillSkin != null) ui.fillSkin.SetKey(AdventurerSupplyCard.IsLow(row.Ratio) ? SkinKeys.GaugeFillRed : SkinKeys.GaugeFillYellow);
                if (ui.percent != null) ui.percent.text = AdventurerSupplyCard.PercentText(row.Ratio);
            }
        }

        void DrawLog(GameSession session)
        {
            var dungeon = session.Dungeon;
            var log = session.ExpeditionLog;
            int deadline = Mathf.Max(1, dungeon.DeadlineDays);
            int dayInDungeon = Mathf.Max(1, dungeon.DayInDungeon);
            if (logCaption != null) logCaption.text = LogCaptionText(dungeon.DungeonNumber, deadline);

            while (rows.Count < deadline) rows.Add(Instantiate(rowPrefab, content));
            for (int k = 1; k <= rows.Count; k++)
            {
                var view = rows[k - 1];
                view.gameObject.SetActive(k <= deadline);
                if (k > deadline) continue;
                int day = AbsoluteDay(session.Day, dayInDungeon, k);
                if (k < dayInDungeon && k - 1 < log.Count) view.SetDone(day, log[k - 1]);
                else if (k <= dayInDungeon) view.SetToday(day); // 기록이 빠진 지난 날도 오늘 줄과 같은 '?'로 둔다(정상 흐름에서는 일어나지 않는다)
                else view.SetFuture(day);
            }
        }
    }
}
