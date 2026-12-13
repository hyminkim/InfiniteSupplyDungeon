using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// GameSceneBuilder의 정보 탭 던전 하위 탭(UX-006): '모험가' 패널(보급률 4줄) + '원정 기록' 패널(DAY별 줄 스크롤)과
    /// 원정 기록 한 줄 프리팹. 좌표의 단일 진실이다. 글자 계층: 패널 제목 36 · 항목 이름·% 32 · 강화 수치 28 · 캡션 24.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        const float SupplyPanelHeight = 344f;
        const float SupplyRowHeight = 64f;
        const float LogRowHeight = 116f;
        static readonly Color DarkFrameFade = new Color32(0x21, 0x18, 0x11, 0xFF);

        static DungeonPanel BuildDungeonPanel(RectTransform parent, GameObject logRowPrefab)
        {
            var root = NewRect("DungeonPanel", parent);
            Stretch(root);
            var panel = root.gameObject.AddComponent<DungeonPanel>();

            // ── 모험가 ──
            var supply = NewRect("SupplyPanel", root);
            supply.anchorMin = new Vector2(0f, 1f);
            supply.anchorMax = new Vector2(1f, 1f);
            supply.pivot = new Vector2(0.5f, 1f);
            supply.offsetMin = new Vector2(8f, -SupplyPanelHeight);
            supply.offsetMax = new Vector2(-8f, 0f);
            AddImage(supply, SkinKeys.PopupFrame, true);
            Label(supply, "Title", 40f, 14f, 400f, 54f, "모험가", UiType.SectionTitle, UiType.SectionTitleColor.dark, TextAlignmentOptions.MidlineLeft, true);
            var supplyCaption = NewRect("Caption", supply);
            TR(supplyCaption, 40f, 22f, 300f, 40f);
            AddText(supplyCaption, "보급률", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineRight, false);

            var rows = new DungeonPanelSupplyRefs[4];
            for (int i = 0; i < 4; i++)
            {
                var row = NewRect("Row_" + i, supply);
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                float y = 72f + i * SupplyRowHeight;
                row.offsetMin = new Vector2(40f, -y - SupplyRowHeight);
                row.offsetMax = new Vector2(-40f, -y);
                RowLine(row, 0f);

                var icon = NewRect("Icon", row);
                TL(icon, 0f, 8f, 48f, 48f);
                AddImage(icon, SkinKeys.Icon(ItemId.IronSword), false).preserveAspect = true;
                var itemName = Label(row, "Name", 64f, 0f, 170f, SupplyRowHeight, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineLeft, false);
                var upgrade = Label(row, "Upgrade", 240f, 0f, 150f, SupplyRowHeight, "", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, false);

                var track = NewRect("Track", row);
                track.anchorMin = new Vector2(0f, 0.5f);
                track.anchorMax = new Vector2(1f, 0.5f);
                track.offsetMin = new Vector2(396f, -12f);
                track.offsetMax = new Vector2(-136f, 12f);
                AddImage(track, SkinKeys.GaugeTrack, true);
                var fillRect = NewRect("Fill", track);
                Stretch(fillRect, 3f, 3f, 3f, 3f);
                var fill = AddImage(fillRect, SkinKeys.GaugeFillYellow, false);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                fill.fillAmount = 0.5f;

                var pct = NewRect("Percent", row);
                TR(pct, 0f, 0f, 120f, SupplyRowHeight);
                var pctText = AddText(pct, "0%", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineRight, true);

                rows[i] = new DungeonPanelSupplyRefs
                {
                    icon = icon.GetComponent<SkinImage>(), name = itemName, upgrade = upgrade,
                    fill = fill, fillSkin = fillRect.GetComponent<SkinImage>(), percent = pctText,
                };
            }

            // ── 원정 기록 ──
            var log = NewRect("LogPanel", root);
            log.anchorMin = new Vector2(0f, 0f);
            log.anchorMax = new Vector2(1f, 1f);
            log.offsetMin = new Vector2(8f, 0f);
            log.offsetMax = new Vector2(-8f, -SupplyPanelHeight - 12f);
            AddImage(log, SkinKeys.PopupFrame, true);
            Label(log, "Title", 40f, 14f, 400f, 54f, "원정 기록", UiType.SectionTitle, UiType.SectionTitleColor.dark, TextAlignmentOptions.MidlineLeft, true);
            var logCaptionRect = NewRect("Caption", log);
            TR(logCaptionRect, 40f, 22f, 420f, 40f);
            var logCaption = AddText(logCaptionRect, "던전 1 · 기한 7일", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineRight, false);

            var content = BuildScroll(log, "Scroll", 40f, 22f, 40f, 76f, out var scroll, indicator: false);
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 0f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            AddScrollIndicator(log, scroll, new Vector2(40f, 22f), new Vector2(40f, 76f), DarkFrameFade);

            // 배선
            SetArraySize(panel, "supplyRows", 4);
            for (int i = 0; i < 4; i++)
            {
                string p = $"supplyRows.Array.data[{i}].";
                SetRef(panel, p + "icon", rows[i].icon);
                SetRef(panel, p + "itemName", rows[i].name);
                SetRef(panel, p + "upgrade", rows[i].upgrade);
                SetRef(panel, p + "fill", rows[i].fill);
                SetRef(panel, p + "fillSkin", rows[i].fillSkin);
                SetRef(panel, p + "percent", rows[i].percent);
            }
            Refs(panel, ("logCaption", logCaption), ("scroll", scroll), ("content", content),
                ("rowPrefab", logRowPrefab.GetComponent<ExpeditionLogRowView>()));
            return panel;
        }

        struct DungeonPanelSupplyRefs
        {
            public SkinImage icon;
            public TMP_Text name;
            public TMP_Text upgrade;
            public Image fill;
            public SkinImage fillSkin;
            public TMP_Text percent;
        }

        /// <summary>행 바닥의 얇은 구분선(가로로 늘어난다).</summary>
        static void RowLine(RectTransform row, float bottom)
        {
            var rect = NewRect("Line", row);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, bottom);
            rect.sizeDelta = new Vector2(0f, 2f);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = LineColor;
            image.raycastTarget = false;
        }

        /// <summary>
        /// 스크롤 목록이 넘친다는 표시(아래 페이드 + 오른쪽 스크롤 막대)를 <paramref name="host"/> 아래에 만든다.
        /// <paramref name="insetLeftBottom"/>·<paramref name="insetRightTop"/>은 스크롤 영역이 host 안에서 띄운 여백(왼·아래 / 오른·위)이다.
        /// </summary>
        static ScrollIndicator AddScrollIndicator(RectTransform host, ScrollRect scroll, Vector2 insetLeftBottom, Vector2 insetRightTop, Color fadeColor)
        {
            var fadeRect = NewRect("ScrollFade", host);
            fadeRect.anchorMin = new Vector2(0f, 0f);
            fadeRect.anchorMax = new Vector2(1f, 0f);
            fadeRect.pivot = new Vector2(0.5f, 0f);
            fadeRect.offsetMin = new Vector2(insetLeftBottom.x - 10f, insetLeftBottom.y);
            fadeRect.offsetMax = new Vector2(-(insetRightTop.x - 10f), insetLeftBottom.y + 96f);
            var fade = fadeRect.gameObject.AddComponent<Image>();
            fade.color = fadeColor;
            fade.raycastTarget = false;
            fade.sprite = ScrollIndicator.GradientSprite;

            var trackRect = NewRect("ScrollBar", host);
            trackRect.anchorMin = new Vector2(1f, 0f);
            trackRect.anchorMax = new Vector2(1f, 1f);
            trackRect.pivot = new Vector2(1f, 0.5f);
            trackRect.offsetMin = new Vector2(-(insetRightTop.x - 18f) - 8f, insetLeftBottom.y + 8f);
            trackRect.offsetMax = new Vector2(-(insetRightTop.x - 18f), -insetRightTop.y - 8f);
            var trackImage = trackRect.gameObject.AddComponent<Image>();
            trackImage.color = new Color(1f, 1f, 1f, 0.12f);
            trackImage.raycastTarget = false;
            var thumbRect = NewRect("Thumb", trackRect);
            thumbRect.anchorMin = new Vector2(0f, 1f);
            thumbRect.anchorMax = new Vector2(1f, 1f);
            thumbRect.pivot = new Vector2(0.5f, 1f);
            thumbRect.anchoredPosition = Vector2.zero;
            thumbRect.sizeDelta = new Vector2(0f, 60f);
            var thumbImage = thumbRect.gameObject.AddComponent<Image>();
            thumbImage.color = new Color(UiColors.Cream.r, UiColors.Cream.g, UiColors.Cream.b, 0.6f);
            thumbImage.raycastTarget = false;

            var indicator = host.gameObject.AddComponent<ScrollIndicator>();
            Refs(indicator, ("scroll", scroll), ("fade", fade), ("barTrack", trackRect), ("barThumb", thumbRect));
            return indicator;
        }

        static GameObject BuildExpeditionLogRowPrefab()
        {
            var root = NewRect("ExpeditionLogRow", null);
            root.sizeDelta = new Vector2(924f, LogRowHeight);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = LogRowHeight;
            layout.preferredHeight = LogRowHeight;
            var view = root.gameObject.AddComponent<ExpeditionLogRowView>();
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            RowLine(root, 0f);

            var day = Label(root, "Day", 0f, 0f, 126f, LogRowHeight, "DAY 1", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineLeft, true);

            var frame = NewRect("SymbolFrame", root);
            TL(frame, 128f, 30f, 56f, 56f);
            AddImage(frame, SkinKeys.IconSlot, true);
            var symbolRect = NewRect("Symbol", frame);
            Stretch(symbolRect);
            var symbol = AddText(symbolRect, "○", UiType.SectionTitle, UiColors.Cream, TextAlignmentOptions.Midline, true);
            var result = Label(root, "Result", 194f, 0f, 104f, LogRowHeight, "", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, true);

            // 2x2 보급률 미니 게이지(무기·방어구 / 포션·식량)
            var grid = NewRect("Grid", root);
            TL(grid, 306f, 12f, 440f, 92f);
            var icons = new Object[4];
            var fills = new Object[4];
            var fillSkins = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                var cell = NewRect("Cell_" + i, grid);
                TL(cell, (i % 2) * 222f, (i / 2) * 46f, 218f, 44f);
                var icon = NewRect("Icon", cell);
                TL(icon, 0f, 4f, 36f, 36f);
                AddImage(icon, SkinKeys.Icon(ItemId.IronSword), false).preserveAspect = true;
                var track = NewRect("Track", cell);
                TL(track, 44f, 13f, 168f, 18f);
                AddImage(track, SkinKeys.GaugeTrack, true);
                var fillRect = NewRect("Fill", track);
                Stretch(fillRect, 3f, 3f, 3f, 3f);
                var fill = AddImage(fillRect, SkinKeys.GaugeFillYellow, false);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                fill.fillAmount = 0.5f;
                icons[i] = icon.GetComponent<SkinImage>();
                fills[i] = fill;
                fillSkins[i] = fillRect.GetComponent<SkinImage>();
            }

            var damageRect = NewRect("Damage", root);
            TR(damageRect, 0f, 0f, 160f, LogRowHeight);
            var damage = AddText(damageRect, "+0%", UiType.Number, UiColors.ProfitOnDark, TextAlignmentOptions.MidlineRight, true);

            Refs(view, ("group", group), ("dayLabel", day), ("symbol", symbol),
                ("resultText", result), ("gridGroup", grid.gameObject), ("damageText", damage));
            SetObjectArray(view, "icons", icons);
            SetObjectArray(view, "fills", fills);
            SetObjectArray(view, "fillSkins", fillSkins);
            return SaveWidgetPrefab(root.gameObject, "ExpeditionLogRow");
        }
    }
}
