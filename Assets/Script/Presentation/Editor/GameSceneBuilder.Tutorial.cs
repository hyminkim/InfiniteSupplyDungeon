using InfiniteSupplyDungeon.Presentation.MobileUI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// 첫 실행 튜토리얼 층(어두운 막 + 구멍 테두리 + 대사창 + 건너뛰기)과 디렉터. 안전 영역의 맨 마지막 자식이어야
    /// 확인 창·토스트까지 덮을 수 있으므로 <c>Build</c>가 ConfirmPopup 뒤에 부른다.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        const float TutorialDialogueHeight = 360f;
        const float TutorialOutlineThickness = 6f;
        static readonly Color TutorialOutlineColor = new Color32(0xE8, 0xB0, 0x4A, 0xFF);

        [MenuItem("ISD/Dev/Reset Tutorial Flag")]
        static void ResetTutorialFlag()
        {
            PlayerPrefs.DeleteKey(TutorialScript.DoneKey);
            PlayerPrefs.Save();
            Debug.Log($"[Tutorial] PlayerPrefs '{TutorialScript.DoneKey}' 키를 지웠다. 다음 새 게임 1일차에 튜토리얼이 다시 나온다.");
        }

        static GameObject BuildTutorial(RectTransform safeArea, GameScreenRouter router, ShopOpsScreen shopOps, NightScreen night, SettlementPopup settlement)
        {
            var root = NewRect("TutorialOverlay", safeArea);
            Stretch(root);
            var overlay = root.gameObject.AddComponent<TutorialOverlay>();
            var director = root.gameObject.AddComponent<TutorialDirector>();

            // 켜고 끄는 루트. 꺼지면 아무것도 막지 않는다.
            var content = NewRect("Content", root);
            Stretch(content);

            // 어두운 막 조각의 부모 + 복제용 조각(구멍 둘레를 Image 여러 장으로 채운다)
            var dimRoot = NewRect("Dim", content);
            Stretch(dimRoot);
            var dimTemplate = NewRect("DimTemplate", dimRoot);
            Stretch(dimTemplate);
            var dimImage = dimTemplate.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.7f);
            dimImage.raycastTarget = true;
            dimTemplate.gameObject.SetActive(false);

            // 테두리(구멍마다 하나; 네 변 막대)
            var outlineRoot = NewRect("Outlines", content);
            Stretch(outlineRoot);
            var outlineTemplate = NewRect("OutlineTemplate", outlineRoot);
            outlineTemplate.sizeDelta = new Vector2(100f, 100f);
            BuildOutlineBar(outlineTemplate, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, TutorialOutlineThickness));
            BuildOutlineBar(outlineTemplate, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, TutorialOutlineThickness));
            BuildOutlineBar(outlineTemplate, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(TutorialOutlineThickness, 0f));
            BuildOutlineBar(outlineTemplate, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(TutorialOutlineThickness, 0f));
            outlineTemplate.gameObject.SetActive(false);

            // 대사창: 콘텐츠 열 안, 폭 = 열 폭 − 48. 위치(아래/위)는 TutorialOverlay가 정한다.
            var column = NewRect("Column", content);
            Stretch(column);
            SetFloat(column.gameObject.AddComponent<ContentColumn>(), "maxWidth", 0f); // 폭 상한 없음(화면 전체 폭)

            var dialogue = NewRect("Dialogue", column);
            dialogue.anchorMin = new Vector2(0f, 0f);
            dialogue.anchorMax = new Vector2(1f, 0f);
            dialogue.pivot = new Vector2(0.5f, 0f);
            dialogue.anchoredPosition = new Vector2(0f, 40f);
            dialogue.sizeDelta = new Vector2(-48f, TutorialDialogueHeight);
            AddImage(dialogue, SkinKeys.PopupFrame, true).raycastTarget = true;

            var plate = NewRect("NamePlate", dialogue);
            TL(plate, 48f, 22f, 330f, 60f);
            AddImage(plate, SkinKeys.BtnBlank, true);
            var plateLabel = NewRect("Label", plate);
            Stretch(plateLabel, 16f, 4f, 16f, 4f);
            var nameText = AddText(plateLabel, TutorialText.MerchantName, 32, UiColors.Bright, TextAlignmentOptions.Midline, true);

            var portraitRect = NewRect("Portrait", dialogue);
            TL(portraitRect, 36f, 120f, 210f, 220f);
            // 키는 비워 둔다(스프라이트가 아직 없어 경고가 나지 않게). TutorialOverlay가 스킨에 있을 때만 화자 키를 넣고 보인다.
            var portraitImage = portraitRect.gameObject.AddComponent<Image>();
            portraitImage.raycastTarget = false;
            portraitImage.preserveAspect = true;
            portraitRect.gameObject.AddComponent<SkinImage>();
            portraitRect.gameObject.SetActive(false); // 스프라이트가 없으면 숨겨 둔다(TutorialOverlay가 정한다).

            var body = NewRect("Body", dialogue);
            Stretch(body, 48f, 112f, 48f, 124f);
            var bodyText = AddText(body, "", 36, UiColors.Cream, TextAlignmentOptions.TopLeft, false);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.lineSpacing = 6f;
            bodyText.enableAutoSizing = true;
            bodyText.fontSizeMin = 26f;
            bodyText.fontSizeMax = 36f;

            var nextRect = NewRect("NextButton", dialogue);
            nextRect.anchorMin = nextRect.anchorMax = new Vector2(1f, 0f);
            nextRect.pivot = new Vector2(1f, 0f);
            nextRect.anchoredPosition = new Vector2(-44f, 26f);
            nextRect.sizeDelta = new Vector2(240f, 80f);
            var nextImage = AddImage(nextRect, SkinKeys.CtaGreen, true);
            nextImage.raycastTarget = true;
            var nextButton = nextRect.gameObject.AddComponent<Button>();
            nextButton.targetGraphic = nextImage;
            var nextLabelRect = NewRect("Label", nextRect);
            Stretch(nextLabelRect, 16f, 6f, 16f, 6f);
            var nextLabel = AddText(nextLabelRect, TutorialText.NextLabel, 38, UiColors.Bright, TextAlignmentOptions.Midline, true);

            // [>> 건너뛰기]: 화면 오른쪽 위에 고정한 글자 버튼(대사창이 어디로 가든 같은 자리). 블록 없이 글자만 보인다.
            var skipRect = NewRect("SkipButton", content);
            skipRect.anchorMin = skipRect.anchorMax = new Vector2(1f, 1f);
            skipRect.pivot = new Vector2(1f, 1f);
            skipRect.anchoredPosition = new Vector2(-28f, -28f);
            skipRect.sizeDelta = new Vector2(280f, 88f);
            var skipImage = skipRect.gameObject.AddComponent<Image>();
            skipImage.color = new Color(0f, 0f, 0f, 0f); // 보이지 않는 터치 영역
            skipImage.raycastTarget = true;
            var skipButton = skipRect.gameObject.AddComponent<Button>();
            skipButton.targetGraphic = skipImage;
            var skipLabelRect = NewRect("Label", skipRect);
            Stretch(skipLabelRect, 8f, 4f, 8f, 4f);
            var skipLabel = AddText(skipLabelRect, TutorialText.SkipLabel, 34, UiColors.Bright, TextAlignmentOptions.MidlineRight, true);

            Refs(overlay,
                ("content", content.gameObject), ("dimRoot", dimRoot), ("dimTemplate", dimImage),
                ("outlineRoot", outlineRoot), ("outlineTemplate", outlineTemplate),
                ("dialogue", dialogue), ("nameText", nameText), ("portrait", portraitRect.GetComponent<SkinImage>()),
                ("bodyRect", body), ("bodyText", bodyText),
                ("nextButton", nextButton), ("nextLabel", nextLabel), ("skipButton", skipButton), ("skipLabel", skipLabel));
            Refs(director,
                ("overlay", overlay), ("router", router), ("shopOps", shopOps), ("night", night), ("settlement", settlement));

            content.gameObject.SetActive(false);
            return root.gameObject;
        }

        static void BuildOutlineBar(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
        {
            var bar = NewRect(name, parent);
            bar.anchorMin = anchorMin;
            bar.anchorMax = anchorMax;
            bar.pivot = pivot;
            bar.anchoredPosition = Vector2.zero;
            bar.sizeDelta = size;
            var image = bar.gameObject.AddComponent<Image>();
            image.color = TutorialOutlineColor;
            image.raycastTarget = false;
        }
    }
}
