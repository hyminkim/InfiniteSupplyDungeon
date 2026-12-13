using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// GameSceneBuilder: 끝 화면(UX-019). 전체 화면 어두운 덮개 + 가운데 팝업 틀. 글자 크기: 제목 48 · 원인 32 · 라벨 28 · 큰 수치 48 · 버튼 40.
    /// 루트는 늘 켜 두고(Instance 등록) 덮개(Panel)만 켜고 끈다.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        static GameObject BuildGameOverScreen(RectTransform parent)
        {
            var root = NewRect("GameOverScreen", parent);
            Stretch(root);
            var screen = root.gameObject.AddComponent<GameOverScreen>();

            var panel = NewRect("Panel", root);
            Stretch(panel);
            var dim = NewRect("Dim", panel);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.92f);
            dimImage.raycastTarget = true; // 뒤쪽 UI를 막는다

            var frame = NewRect("Frame", panel);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(900f, 1000f);
            AddImage(frame, SkinKeys.PopupFrame, true).raycastTarget = true;

            var plate = NewRect("TitlePlate", frame);
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 0.5f);
            plate.anchoredPosition = new Vector2(0f, -30f);
            plate.sizeDelta = new Vector2(560f, 100f);
            AddImage(plate, SkinKeys.PopupTitle, true);
            var titleRect = NewRect("Title", plate);
            Stretch(titleRect, 96f, 8f, 96f, 8f);
            var titleText = AddText(titleRect, "패배", UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true);

            // 원인 한 줄(길면 두 줄로 접힌다)
            var causeRect = NewRect("Cause", frame);
            TL(causeRect, 60f, 150f, 780f, 140f);
            var causeText = AddText(causeRect, "", UiType.Body, UiColors.Warning, TextAlignmentOptions.Midline, true);
            causeText.textWrappingMode = TextWrappingModes.Normal;

            // 통계 두 줄: 라벨(28) 위, 큰 수치(48) 아래
            Label(frame, "DaysLabel", 60f, 330f, 780f, 40f, "버틴 일수", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
            var daysValue = Label(frame, "DaysValue", 60f, 372f, 780f, 70f, "0일", UiType.BigNumber, UiType.BigNumberColor.dark, TextAlignmentOptions.Midline, true);
            Label(frame, "GoldLabel", 60f, 480f, 780f, 40f, "최고 소지금", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
            var goldValue = Label(frame, "GoldValue", 60f, 522f, 780f, 70f, "0 G", UiType.BigNumber, UiColors.Gold, TextAlignmentOptions.Midline, true);

            // 버튼: [다시 하기](초록) [타이틀로](회색)
            var bar = NewRect("Buttons", frame);
            Anchor(bar, 0f, 0f, 1f, 0f);
            bar.offsetMin = new Vector2(44f, 60f);
            bar.offsetMax = new Vector2(-44f, 190f);
            var hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            var retry = BuildLayoutButton(bar, "RetryButton", SkinKeys.BtnGreen, "다시 하기", UiType.Button, 380f, 120f, out _);
            var toTitle = BuildLayoutButton(bar, "TitleButton", SkinKeys.BtnGray, "타이틀로", UiType.Button, 380f, 120f, out _);

            Refs(screen,
                ("panel", panel.gameObject), ("titleText", titleText), ("causeText", causeText),
                ("daysValue", daysValue), ("goldValue", goldValue),
                ("retryButton", retry), ("titleButton", toTitle));

            panel.gameObject.SetActive(false);
            return SavePrefab(root.gameObject, "GameOverScreen");
        }
    }
}
