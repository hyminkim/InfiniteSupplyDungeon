using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// GameSceneBuilder의 아침 소식 창(UX-001~004): 확인 창과 같은 틀 + 제목판 + DAY 알약 + 스크롤 본문 + 버튼 줄.
    /// 글자 계층: 제목 48 · 구역 제목 36 · 본문 32 · 라벨/표 28 · 열 이름 24. 본문은 한 장의 세로 스크롤이다(넘치면 아래 페이드 + 막대).
    /// </summary>
    public static partial class GameSceneBuilder
    {
        const float NewsRowHeight = 54f;
        const float NewsHeaderHeight = 58f;

        static VerticalLayoutGroup NewsStack(RectTransform rect, float spacing)
        {
            var vlg = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            return vlg;
        }

        static TextMeshProUGUI NewsText(RectTransform parent, string name, float size, Color color, bool bold, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var rect = NewRect(name, parent);
            var text = AddText(rect, "", size, color, align, bold);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.richText = true;
            text.lineSpacing = 6f;
            text.margin = new Vector4(0f, 2f, 0f, 2f);
            return text;
        }

        static RectTransform NewsGroup(RectTransform parent, string name)
        {
            var rect = NewRect(name, parent);
            NewsStack(rect, 8f);
            return rect;
        }

        static TextMeshProUGUI NewsSectionHeader(RectTransform parent, string name, string title)
        {
            var text = NewsText(parent, name, UiType.SectionTitle, UiType.SectionTitleColor.dark, true);
            text.text = title;
            text.rectTransform.gameObject.AddComponent<LayoutElement>().minHeight = 52f;
            return text;
        }

        static GameObject BuildMorningNewsPopup(RectTransform parent)
        {
            var root = NewRect("MorningNewsPopup", parent);
            Stretch(root);
            var popup = root.gameObject.AddComponent<MorningNewsPopup>();

            var modal = NewRect("Modal", root);
            Stretch(modal);
            var dim = NewRect("Dim", modal);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, UiColors.PopupDimAlpha);
            dimImage.raycastTarget = true; // 뒤쪽 UI를 막는다

            var frame = NewRect("Frame", modal);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(960f, 1520f);
            AddImage(frame, SkinKeys.PopupFrame, true).raycastTarget = true;

            var plate = NewRect("TitlePlate", frame);
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 0.5f);
            plate.anchoredPosition = new Vector2(0f, -44f);
            plate.sizeDelta = new Vector2(600f, 104f);
            AddImage(plate, SkinKeys.PopupTitle, true);
            var titleRect = NewRect("Title", plate);
            Stretch(titleRect, 100f, 16f, 100f, 16f);
            var title = AddText(titleRect, MorningNotice.NewsTitle, UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(title, UiType.PopupTitle);

            var pill = NewRect("DayPill", frame);
            pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 1f);
            pill.pivot = new Vector2(0.5f, 1f);
            pill.anchoredPosition = new Vector2(0f, -124f);
            pill.sizeDelta = new Vector2(180f, 48f);
            AddImage(pill, SkinKeys.BtnBlank, true);
            var pillLabel = NewRect("Label", pill);
            Stretch(pillLabel);
            var dayText = AddText(pillLabel, "DAY 1", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, true);

            // 본문: 스크롤 + 넘침 표시
            var host = NewRect("Body", frame);
            Stretch(host, 52f, 190f, 52f, 190f);
            var content = BuildScroll(host, "Scroll", 0f, 0f, 0f, 0f, out var scroll, indicator: false);
            NewsStack(content, 26f);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            AddScrollIndicator(host, scroll, new Vector2(0f, 0f), new Vector2(0f, 0f), DarkFrameFade);

            // 경고(해당할 때만)
            var warnings = NewsGroup(content, "Warnings");
            var deadlineLine = NewsText(warnings, "DeadlineLine", UiType.Body, UiColors.Warning, true);
            var clearedLine = NewsText(warnings, "ClearedLine", UiType.Body, UiColors.Gold, true);

            // 어젯밤 결과
            var night = NewsGroup(content, "Night");
            NewsSectionHeader(night, "Header", MorningNotice.NightHeader);
            var nightLine = NewsText(night, "NightLine", UiType.Body, UiType.BodyColor.dark, false);
            var raidLine = NewsText(night, "RaidLine", UiType.Body, UiType.BodyColor.dark, false);
            var damagedLine = NewsText(night, "DamagedLine", UiType.Body, UiColors.Warning, true);

            // 오늘의 소문
            var rumour = NewsGroup(content, "Rumours");
            NewsSectionHeader(rumour, "Header", MorningNotice.RumourHeader);
            var caption = NewsText(rumour, "Caption", UiType.Label, UiType.LabelColor.dark, false);
            caption.text = MorningNotice.RumourCaption;
            var rumourText = NewsText(rumour, "RumourText", UiType.Body, UiType.BodyColor.dark, false);
            rumourText.paragraphSpacing = 14f;

            // 오늘의 시세 표(정보 탭 시세 표의 축소판)
            var quote = NewsGroup(content, "Quote");
            NewsSectionHeader(quote, "Header", MorningNotice.QuoteHeader);
            int materialCount = ItemIds.Materials.Length;
            int productCount = ItemIds.Products.Length;
            float tableHeight = 36f + 36f + NewsHeaderHeight * 2 + NewsRowHeight * (materialCount + productCount) + 16f;
            var table = NewRect("Table", quote);
            table.gameObject.AddComponent<LayoutElement>().preferredHeight = tableHeight;
            AddImage(table, SkinKeys.TableFrame, true);
            var inner = NewRect("Inner", table);
            Stretch(inner, 36f, 36f, 36f, 36f);

            const float colToday = 262f, colChange = 452f, colPrev = 610f;
            var rowViews = new MorningNewsPopup.Row[materialCount + productCount];
            var rowIcons = new Object[rowViews.Length];
            float y = 0f;
            int rowIndex = 0;
            for (int section = 0; section < 2; section++)
            {
                bool material = section == 0;
                var header = NewRect(material ? "MaterialHeader" : "ProductHeader", inner);
                TL(header, 0f, y, 792f, NewsHeaderHeight);
                var tag = NewRect("Tag", header);
                TL(tag, 0f, 2f, 190f, 54f);
                AddImage(tag, material ? SkinKeys.SectionHeaderGreen : SkinKeys.SectionHeaderBlue, true);
                var tagLabel = NewRect("Label", tag);
                Stretch(tagLabel, 26f, 4f, 18f, 4f);
                AddText(tagLabel, material ? "원재료" : "가공품", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, true);
                Label(header, "TodayHeader", colToday, 0f, 190f, NewsHeaderHeight, "오늘", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
                Label(header, "ChangeHeader", colChange, 0f, 150f, NewsHeaderHeight, "변동", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
                Label(header, "PrevHeader", colPrev, 0f, 182f, NewsHeaderHeight, "D-1", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
                y += NewsHeaderHeight;

                int count = material ? materialCount : productCount;
                for (int i = 0; i < count; i++)
                {
                    var rowRect = NewRect("Row_" + rowIndex, inner);
                    TL(rowRect, 0f, y, 792f, NewsRowHeight);
                    if (i > 0) AddLine(rowRect, "Line", 10f, 0f, 772f, 2f);

                    var iconRect = NewRect("Icon", rowRect);
                    TL(iconRect, 4f, 5f, 44f, 44f);
                    AddImage(iconRect, SkinKeys.Icon(ItemId.IronOre), false).preserveAspect = true;
                    var name = Label(rowRect, "Name", 58f, 0f, 190f, NewsRowHeight, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineLeft, false);
                    var markRect = NewRect("EventMark", rowRect);
                    TL(markRect, colToday - 4f, 13f, 28f, 28f);
                    AddImage(markRect, SkinKeys.BannerDiamond, false).preserveAspect = true;
                    var today = Label(rowRect, "Today", colToday + 24f, 0f, 166f, NewsRowHeight, "", UiType.Number, UiColors.Gold, TextAlignmentOptions.MidlineRight, true);
                    var change = Label(rowRect, "Change", colChange, 0f, 150f, NewsRowHeight, "", UiType.Number, UiColors.PriceUp, TextAlignmentOptions.Midline, true);
                    var prev = Label(rowRect, "Prev", colPrev, 0f, 182f, NewsRowHeight, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, false);
                    rowViews[rowIndex] = new MorningNewsPopup.Row();
                    rowIcons[rowIndex] = iconRect.GetComponent<SkinImage>();
                    // 참조는 아래에서 SerializedObject로 배선한다.
                    rowPending.Add((markRect.gameObject, name, today, change, prev));
                    rowIndex++;
                    y += NewsRowHeight;
                }
                y += 16f;
            }

            // 범례(사건 표식이 하나라도 있을 때만)
            var legend = NewRect("Legend", quote);
            legend.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            var legendMark = NewRect("Mark", legend);
            TL(legendMark, 8f, 6f, 28f, 28f);
            AddImage(legendMark, SkinKeys.BannerDiamond, false).preserveAspect = true;
            Label(legend, "Text", 46f, 0f, 500f, 40f, MorningNotice.EventLegend, UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, false);

            // 버튼 줄
            var bar = NewRect("Buttons", frame);
            Anchor(bar, 0f, 0f, 1f, 0f);
            bar.offsetMin = new Vector2(44f, 50f);
            bar.offsetMax = new Vector2(-44f, 160f);
            var hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            var repair = BuildLayoutButton(bar, "RepairButton", SkinKeys.BtnOrange, "수리하기", UiType.Button, 270f, 110f, out _);
            var detail = BuildLayoutButton(bar, "DetailButton", SkinKeys.BtnGray, "자세히", UiType.Button, 270f, 110f, out _);
            var confirm = BuildLayoutButton(bar, "ConfirmButton", SkinKeys.CtaGreen, "확인", UiType.Button, 330f, 110f, out _);

            Refs(popup,
                ("modal", modal.gameObject), ("frame", frame), ("dim", dimImage), ("dayText", dayText), ("scroll", scroll),
                ("warningGroup", warnings.gameObject), ("deadlineLine", deadlineLine), ("clearedLine", clearedLine),
                ("nightGroup", night.gameObject), ("nightLine", nightLine), ("raidLine", raidLine), ("damagedLine", damagedLine),
                ("rumourGroup", rumour.gameObject), ("rumourText", rumourText),
                ("legend", legend.gameObject),
                ("confirmButton", confirm), ("detailButton", detail), ("repairButton", repair));
            SetArraySize(popup, "rows", rowViews.Length);
            for (int i = 0; i < rowViews.Length; i++)
            {
                string p = $"rows.Array.data[{i}].";
                var pending = rowPending[i];
                SetRef(popup, p + "icon", rowIcons[i]);
                SetRef(popup, p + "itemName", pending.name);
                SetRef(popup, p + "eventMark", pending.mark);
                SetRef(popup, p + "today", pending.today);
                SetRef(popup, p + "change", pending.change);
                SetRef(popup, p + "previous", pending.prev);
            }
            rowPending.Clear();

            SaveWidgetPrefab(root.gameObject, "MorningNewsPopup", keepInScene: true);
            modal.gameObject.SetActive(false);
            return root.gameObject;
        }

        static readonly System.Collections.Generic.List<(GameObject mark, TMP_Text name, TMP_Text today, TMP_Text change, TMP_Text prev)> rowPending =
            new System.Collections.Generic.List<(GameObject mark, TMP_Text name, TMP_Text today, TMP_Text change, TMP_Text prev)>();
    }
}
