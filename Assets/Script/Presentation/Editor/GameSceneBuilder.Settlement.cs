using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// GameSceneBuilder의 영업 결산 창(UX-015/016/017): 제목 + [?] + DAY + 쪽 점 + 스크롤 영역(1쪽은 아래 고정 박스) + 버튼 줄.
    /// 줄 하나(SettlementRow 프리팹)로 모든 쪽을 그리고, 내용은 SettlementPopup이 채운다. 글자 계층: 제목 48 · 큰 숫자 48 · 버튼 40 ·
    /// 구역 머리줄 36 · 표 값 32 · 열 이름 28 · 안내 28.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        const float SettlementProfitHeight = 300f;

        static GameObject BuildSettlementRowPrefab()
        {
            var root = NewRect("SettlementRow", null);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 64f;

            var frameRect = NewRect("Frame", root);
            Stretch(frameRect);
            var frameImage = AddImage(frameRect, SkinKeys.InfoboxFrame, true);
            frameImage.raycastTarget = false;

            var icon = NewRect("Icon", root);
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.anchoredPosition = new Vector2(18f, 0f);
            icon.sizeDelta = new Vector2(44f, 44f);
            AddImage(icon, SkinKeys.IconGold, false).preserveAspect = true;

            var label = RowCell(root, "Label", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), 74f, 410f, TextAlignmentOptions.MidlineLeft);
            var mid = RowCell(root, "Mid", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), 484f, 170f, TextAlignmentOptions.Midline);
            var value = RowCell(root, "Value", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), -22f, 214f, TextAlignmentOptions.MidlineRight);

            var view = root.gameObject.AddComponent<SettlementRowView>();
            Refs(view, ("frame", frameImage), ("icon", icon.GetComponent<SkinImage>()), ("label", label), ("mid", mid), ("value", value), ("layout", layout));
            return SaveWidgetPrefab(root.gameObject, "SettlementRow");
        }

        static TMP_Text RowCell(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, float x, float width, TextAlignmentOptions align)
        {
            var rect = NewRect(name, parent);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(width, 0f);
            var text = AddText(rect, "", UiType.Number, UiType.NumberColor.dark, align, false);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        static RectTransform BuildSettlementStack(RectTransform scrollContent)
        {
            var stack = scrollContent.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = 6f;
            stack.padding = new RectOffset(0, 0, 0, 12);
            stack.childAlignment = TextAnchor.UpperCenter;
            stack.childControlWidth = true;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            scrollContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return scrollContent;
        }

        static GameObject BuildSettlementPopup(RectTransform parent)
        {
            var rowPrefab = BuildSettlementRowPrefab().GetComponent<SettlementRowView>();

            var root = NewRect("SettlementPopup", parent);
            Stretch(root);
            var popup = root.gameObject.AddComponent<SettlementPopup>();

            var dim = NewRect("Dim", root);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, UiColors.PopupDimAlpha);
            dimImage.raycastTarget = true;

            var frame = NewRect("Frame", root);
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
            var settleTitle = AddText(titleRect, "영업 결산", UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(settleTitle, UiType.PopupTitle);

            // [?]: 제목판 오른쪽 위 모서리.
            AddHelpButton(frame, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -40f), HelpTopic.Settlement);

            var pill = NewRect("DayPill", frame);
            pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 1f);
            pill.pivot = new Vector2(0.5f, 1f);
            pill.anchoredPosition = new Vector2(0f, -124f);
            pill.sizeDelta = new Vector2(180f, 48f);
            AddImage(pill, SkinKeys.BtnBlank, true);
            var pillLabel = NewRect("Label", pill);
            Stretch(pillLabel);
            var dayText = AddText(pillLabel, "DAY 1", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, true);

            // 쪽 점 3개(쪽이 2개뿐이면 코드가 마지막 점을 끈다).
            var dotsRect = NewRect("Dots", frame);
            dotsRect.anchorMin = dotsRect.anchorMax = new Vector2(0.5f, 1f);
            dotsRect.pivot = new Vector2(0.5f, 1f);
            dotsRect.anchoredPosition = new Vector2(0f, -184f);
            dotsRect.sizeDelta = new Vector2(240f, 32f);
            var dotsLayout = dotsRect.gameObject.AddComponent<HorizontalLayoutGroup>();
            dotsLayout.spacing = 20f;
            dotsLayout.childAlignment = TextAnchor.MiddleCenter;
            dotsLayout.childControlWidth = false;
            dotsLayout.childControlHeight = false;
            dotsLayout.childForceExpandWidth = false;
            dotsLayout.childForceExpandHeight = false;
            var dots = new Image[3];
            for (int i = 0; i < dots.Length; i++)
            {
                var dot = NewRect("Dot_" + i, dotsRect);
                dot.sizeDelta = new Vector2(28f, 28f);
                dots[i] = AddImage(dot, SkinKeys.BannerDiamond, false);
                dots[i].preserveAspect = true;
                dots[i].raycastTarget = false;
            }

            var pages = NewRect("Pages", frame);
            Stretch(pages, 48f, 200f, 48f, 232f);

            // ── 1쪽: 스크롤(매출·지출·평가 손익) + 아래 고정 박스(순이익·소지금) ──
            var page1Root = NewRect("Page1", pages);
            Stretch(page1Root);
            var content1 = BuildScroll(page1Root, "Scroll", 0f, SettlementProfitHeight + 16f, 0f, 0f, out var scroll1, indicator: false);
            BuildSettlementStack(content1);
            AddScrollIndicator(page1Root, scroll1, new Vector2(0f, SettlementProfitHeight + 16f), new Vector2(0f, 0f), DarkFrameFade);

            var profit = NewRect("ProfitBox", page1Root);
            profit.anchorMin = new Vector2(0f, 0f);
            profit.anchorMax = new Vector2(1f, 0f);
            profit.pivot = new Vector2(0.5f, 0f);
            profit.anchoredPosition = Vector2.zero;
            profit.sizeDelta = new Vector2(0f, SettlementProfitHeight);
            AddImage(profit, SkinKeys.ProfitBox, true).pixelsPerUnitMultiplier = 0.5f;
            // 선물 거래 줄(0이 아닐 때만): 1쪽만 봐도 매출 − 지출 ± 선물 = 순이익이 맞아떨어지게. 숨기면 아래 두 줄을 가운데로 올린다.
            var futuresRow = NewRect("FuturesRow", profit);
            Stretch(futuresRow);
            Label(futuresRow, "FuturesCaption", 56f, 46f, 300f, 52f, "선물 거래", UiType.Label, UiColors.Gold, TextAlignmentOptions.MidlineLeft, false);
            var futuresValue = Label(futuresRow, "FuturesValue", 300f, 46f, 508f, 52f, "0 G", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineRight, false);
            var profitRows = NewRect("Rows", profit);
            Stretch(profitRows);
            Label(profitRows, "ProfitCaption", 56f, 102f, 300f, 76f, "순이익", UiType.Body, UiColors.Gold, TextAlignmentOptions.MidlineLeft, true);
            var profitValue = Label(profitRows, "ProfitValue", 300f, 102f, 508f, 76f, "0 G", UiType.BigNumber, UiType.BigNumberColor.dark, TextAlignmentOptions.MidlineRight, true);
            AutoSize(profitValue, UiType.BigNumber);
            Label(profitRows, "GoldCaption", 56f, 184f, 300f, 76f, "소지금", UiType.Body, UiColors.Gold, TextAlignmentOptions.MidlineLeft, true);
            var goldValue = Label(profitRows, "GoldValue", 300f, 184f, 508f, 76f, "0 G", UiType.BigNumber, UiType.BigNumberColor.dark, TextAlignmentOptions.MidlineRight, true);

            // ── 2·3쪽: 스크롤 하나를 같이 쓴다 ──
            var page2Root = NewRect("Page2", pages);
            Stretch(page2Root);
            var content2 = BuildScroll(page2Root, "Scroll", 0f, 0f, 0f, 0f, out var scroll2, indicator: false);
            BuildSettlementStack(content2);
            AddScrollIndicator(page2Root, scroll2, new Vector2(0f, 0f), new Vector2(0f, 0f), DarkFrameFade);
            page2Root.gameObject.SetActive(false);

            // ── 오류/안내 줄 + 버튼 ──
            var errorRect = NewRect("Error", frame);
            Anchor(errorRect, 0f, 0f, 1f, 0f);
            errorRect.offsetMin = new Vector2(48f, 150f);
            errorRect.offsetMax = new Vector2(-48f, 192f);
            var errorText = AddText(errorRect, "", UiType.Label, UiColors.Warning, TextAlignmentOptions.Midline, false);

            var bar = NewRect("Buttons", frame);
            Anchor(bar, 0f, 0f, 1f, 0f);
            bar.offsetMin = new Vector2(44f, 36f);
            bar.offsetMax = new Vector2(-44f, 146f);
            var hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // 모든 버튼이 같은 초록 틀(ui_btn_green)이다.
            var prev = BuildLayoutButton(bar, "PrevButton", SkinKeys.BtnGreen, "◀ 이전", UiType.Button, 250f, 110f, out _);
            var cleanup = BuildLayoutButton(bar, "CleanupButton", SkinKeys.BtnGreen, "정리하기", UiType.Button, 270f, 110f, out _);
            var confirm = BuildLayoutButton(bar, "ConfirmButton", SkinKeys.BtnGreen, "확인 ▶", UiType.Button, 300f, 110f, out var confirmGroup);
            var next = BuildLayoutButton(bar, "NextButton", SkinKeys.BtnGreen, "다음 ▶", UiType.Button, 400f, 110f, out _);

            Refs(popup,
                ("frame", frame), ("dayText", dayText), ("rowPrefab", rowPrefab),
                ("page1Root", page1Root.gameObject), ("scroll1", scroll1), ("content1", content1),
                ("profitValue", profitValue), ("goldValue", goldValue),
                ("futuresRow", futuresRow.gameObject), ("futuresValue", futuresValue), ("profitRows", profitRows),
                ("page2Root", page2Root.gameObject), ("scroll2", scroll2), ("content2", content2),
                ("nextButton", next), ("prevButton", prev), ("cleanupButton", cleanup), ("confirmButton", confirm),
                ("confirmGroup", confirmGroup), ("errorText", errorText));
            SetObjectArray(popup, "dots", dots);

            return SavePrefab(root.gameObject, "SettlementPopup");
        }
    }
}
