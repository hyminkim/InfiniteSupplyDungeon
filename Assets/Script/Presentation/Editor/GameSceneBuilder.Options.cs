using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// 옵션: OptionsPopup(도움말과 같은 갈색 팝업 틀)과 [옵션] 버튼. 팝업은 안전 영역에서 HelpPopup 바로 뒤, 튜토리얼 층 앞에 놓는다.
    /// 문구·단계 수·종료 방식은 OptionsPopup 인스펙터 값이다(빌더는 기본값만 둔다).
    /// </summary>
    public static partial class GameSceneBuilder
    {
        /// <summary>[옵션] 아이콘 버튼(UI-013). BtnBlank 틀 + ⚙(U+2699). Galmuri에 없는 글리프라 전용 정적 폰트 에셋을 이 글자에만 직접 쓴다(전역 폴백 아님). 크기·글자색은 [?]와 같다.</summary>
        static OptionsButton AddOptionsButton(RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 pos)
        {
            var rect = NewRect("OptionsButton", parent);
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
            var gear = AddText(labelRect, FontBuilder.SymbolChars, UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);
            var symbolFont = FontBuilder.EnsureSymbolFont();
            if (symbolFont != null) gear.font = symbolFont;
            return rect.gameObject.AddComponent<OptionsButton>();
        }

        static void BuildOptionsPopup(RectTransform parent)
        {
            var root = NewRect("OptionsPopup", parent);
            Stretch(root);
            var popup = root.gameObject.AddComponent<OptionsPopup>();

            var modal = NewRect("Modal", root);
            Stretch(modal);

            var dim = NewRect("Dim", modal);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, UiColors.PopupDimAlpha);
            dimImage.raycastTarget = true; // 뒤쪽 UI를 막는다

            var frame = NewRect("Frame", modal);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.55f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(900f, 760f);
            AddImage(frame, SkinKeys.PopupFrame, true).raycastTarget = true;

            var plate = NewRect("TitlePlate", frame);
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 0.5f);
            plate.anchoredPosition = new Vector2(0f, -30f);
            plate.sizeDelta = new Vector2(560f, 100f);
            AddImage(plate, SkinKeys.PopupTitle, true);
            var titleRect = NewRect("Title", plate);
            Stretch(titleRect, 96f, 8f, 96f, 8f);
            var titleText = AddText(titleRect, "옵션", UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(titleText, UiType.PopupTitle);

            // 음량 두 줄: [이름 ── 슬라이더 ── 값%]. 틀 위에서 y 150, 270.
            var bgm = BuildVolumeRow(frame, "BgmRow", 150f, "배경음", out var bgmValue);
            var sfx = BuildVolumeRow(frame, "SfxRow", 270f, "효과음", out var sfxValue);

            // 아래 버튼 두 줄: [저장하고 타이틀로](위, 회색), [닫기](아래, 초록). 같은 틀·같은 크기, 색으로만 구분(UI-028).
            var saveQuit = NewRect("SaveQuitButton", frame);
            saveQuit.anchorMin = saveQuit.anchorMax = new Vector2(0.5f, 0f);
            saveQuit.pivot = new Vector2(0.5f, 0f);
            saveQuit.anchoredPosition = new Vector2(0f, 186f);
            saveQuit.sizeDelta = new Vector2(560f, 110f);
            var saveQuitImage = AddImage(saveQuit, SkinKeys.BtnGray, true);
            saveQuitImage.raycastTarget = true;
            var saveQuitButton = saveQuit.gameObject.AddComponent<Button>();
            saveQuitButton.targetGraphic = saveQuitImage;
            var saveQuitLabel = NewRect("Label", saveQuit);
            Stretch(saveQuitLabel, 16f, 6f, 16f, 6f);
            AutoSize(AddText(saveQuitLabel, "저장하고 타이틀로", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true), UiType.Button);

            var closeRect = NewRect("CloseButton", frame);
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(0.5f, 0f);
            closeRect.pivot = new Vector2(0.5f, 0f);
            closeRect.anchoredPosition = new Vector2(0f, 46f);
            closeRect.sizeDelta = new Vector2(560f, 110f);
            var closeImage = AddImage(closeRect, SkinKeys.BtnGreen, true);
            closeImage.raycastTarget = true;
            var closeButton = closeRect.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            var closeLabelRect = NewRect("Label", closeRect);
            Stretch(closeLabelRect, 16f, 6f, 16f, 6f);
            AddText(closeLabelRect, "닫기", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            Refs(popup,
                ("modal", modal.gameObject), ("titleText", titleText),
                ("bgmSlider", bgm), ("bgmValueText", bgmValue),
                ("sfxSlider", sfx), ("sfxValueText", sfxValue),
                ("saveQuitButton", saveQuitButton), ("closeButton", closeButton));

            SaveWidgetPrefab(root.gameObject, "OptionsPopup", keepInScene: true);
            modal.gameObject.SetActive(false);
        }

        // 한 줄: 틀 왼쪽 70부터 [이름 170] [슬라이더 440] [값 120]. 줄 높이 80, y는 틀 위에서.
        static Slider BuildVolumeRow(RectTransform frame, string name, float y, string caption, out TextMeshProUGUI valueText)
        {
            var row = NewRect(name, frame);
            TL(row, 70f, y, 760f, 80f);
            Label(row, "Caption", 0f, 0f, 170f, 80f, caption, UiType.SectionTitle, UiType.SectionTitleColor.dark, TextAlignmentOptions.MidlineLeft, true);
            var slider = BuildSlider(row, 180f, 0f, 440f, 80f);
            slider.maxValue = 20;
            slider.value = 20;
            valueText = Label(row, "Value", 640f, 0f, 120f, 80f, "100%", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineRight, true);
            return slider;
        }
    }
}
