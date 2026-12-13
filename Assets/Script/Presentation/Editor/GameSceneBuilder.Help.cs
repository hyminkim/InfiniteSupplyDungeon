using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// 도움말: HelpPopup(확인 창 위에 겹치는 별개 모달)과 [?] 버튼 생성 도우미. HelpPopup은 안전 영역에서 ConfirmPopup 바로 뒤,
    /// 튜토리얼 층 앞에 놓는다. 문구는 <see cref="HelpText"/>가 가진다.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        const float HelpButtonSize = 72f;

        /// <summary>[?] 버튼 하나. 전용 스프라이트(SkinKeys.BtnHelp)가 아직 없어 BtnBlank + "?" 글자를 쓴다. fixedTopic이 null이면 소유자가 Resolve를 넣는다.</summary>
        static HelpButton AddHelpButton(RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, HelpTopic? fixedTopic)
        {
            var rect = NewRect("HelpButton", parent);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(HelpButtonSize, HelpButtonSize);
            var image = AddImage(rect, SkinKeys.BtnBlank, true);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            rect.gameObject.AddComponent<CanvasGroup>();
            var labelRect = NewRect("Label", rect);
            Stretch(labelRect);
            AddText(labelRect, "?", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            var help = rect.gameObject.AddComponent<HelpButton>();
            if (fixedTopic.HasValue)
            {
                SetBool(help, "useFixed", true);
                SetInt(help, "fixedTopic", (int)fixedTopic.Value);
            }
            return help;
        }

        static void BuildHelpPopup(RectTransform parent)
        {
            var root = NewRect("HelpPopup", parent);
            Stretch(root);
            var popup = root.gameObject.AddComponent<HelpPopup>();

            var modal = NewRect("Modal", root);
            Stretch(modal);

            var dim = NewRect("Dim", modal);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, UiColors.PopupDimAlpha);
            dimImage.raycastTarget = true; // 뒤쪽 UI를 막는다

            var frame = NewRect("Frame", modal);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.58f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(900f, 560f); // 높이는 HelpPopup이 본문에 맞춰 정한다(최소~최대)
            AddImage(frame, SkinKeys.PopupFrame, true).raycastTarget = true;

            var plate = NewRect("TitlePlate", frame);
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 0.5f);
            plate.anchoredPosition = new Vector2(0f, -30f);
            plate.sizeDelta = new Vector2(560f, 100f);
            AddImage(plate, SkinKeys.PopupTitle, true);
            var titleRect = NewRect("Title", plate);
            Stretch(titleRect, 96f, 8f, 96f, 8f);
            var titleText = AddText(titleRect, "도움말", UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(titleText, UiType.PopupTitle);

            var content = BuildScroll(frame, "BodyScroll", 56f, 190f, 56f, 110f, out var scroll);
            var bodyText = AddText(content, "", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.TopLeft, false);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.richText = true;
            bodyText.lineSpacing = 8f;
            bodyText.margin = new Vector4(0f, 8f, 0f, 8f);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var confirmRect = NewRect("ConfirmButton", frame);
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(0.5f, 0f);
            confirmRect.pivot = new Vector2(0.5f, 0f);
            confirmRect.anchoredPosition = new Vector2(0f, 46f);
            confirmRect.sizeDelta = new Vector2(380f, 110f);
            var confirmImage = AddImage(confirmRect, SkinKeys.CtaGreen, true);
            confirmImage.raycastTarget = true;
            var confirmButton = confirmRect.gameObject.AddComponent<Button>();
            confirmButton.targetGraphic = confirmImage;
            var confirmLabelRect = NewRect("Label", confirmRect);
            Stretch(confirmLabelRect, 30f, 8f, 30f, 8f);
            AddText(confirmLabelRect, "확인", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            Refs(popup,
                ("modal", modal.gameObject), ("frame", frame), ("titleText", titleText), ("bodyText", bodyText),
                ("bodyScroll", scroll), ("confirmButton", confirmButton));

            SaveWidgetPrefab(root.gameObject, "HelpPopup", keepInScene: true);
            modal.gameObject.SetActive(false);
        }
    }
}
