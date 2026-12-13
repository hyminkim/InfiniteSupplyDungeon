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
            var nameText = AddText(plateLabel, TutorialText.MerchantName, UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.Midline, true);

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
            var bodyText = AddText(body, "", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.TopLeft, false);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.lineSpacing = 6f;
            AutoSize(bodyText, UiType.Body);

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
            var nextLabel = AddText(nextLabelRect, TutorialText.NextLabel, UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            // [>> 건너뛰기]: 대사창 안 오른쪽 위(상단바 소지금과 겹치지 않는다). 블록 없이 글자만 보인다.
            var skipRect = NewRect("SkipButton", dialogue);
            skipRect.anchorMin = skipRect.anchorMax = new Vector2(1f, 1f);
            skipRect.pivot = new Vector2(1f, 1f);
            skipRect.anchoredPosition = new Vector2(-36f, -22f);
            skipRect.sizeDelta = new Vector2(280f, 64f);
            var skipButton = BuildSkipLabel(skipRect, out var skipLabel);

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

        /// <summary>틀 없는 플로팅 건너뛰기 레이블(UI-008). 투명한 터치 영역 + 라벨 계층 글자 + 외곽선.</summary>
        static Button BuildSkipLabel(RectTransform rect) => BuildSkipLabel(rect, out _);

        static Button BuildSkipLabel(RectTransform rect, out TextMeshProUGUI label)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f); // 보이지 않는 터치 영역
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var labelRect = NewRect("Label", rect);
            Stretch(labelRect, 8f, 4f, 8f, 4f);
            label = AddText(labelRect, TutorialText.SkipLabel, UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineRight, true);
            label.raycastTarget = false;
            AddTextShadow(label); // 밝은 일러스트(영업 화면 하늘) 위에서도 읽히도록 어두운 그림자
            return button;
        }

        /// <summary>글자 둘레 8방향에 같은 글자를 어둡게 깔아 외곽선처럼 쓴다(SDF 폰트 재질에 외곽선이 없어 Outline 대신).</summary>
        static void AddTextShadow(TextMeshProUGUI label)
        {
            var source = label.rectTransform;
            var parent = (RectTransform)source.parent;
            var offsets = new[] { new Vector2(3f, 0f), new Vector2(-3f, 0f), new Vector2(0f, 3f), new Vector2(0f, -3f), new Vector2(2f, 2f), new Vector2(-2f, 2f), new Vector2(2f, -2f), new Vector2(-2f, -2f), new Vector2(3f, -3f) };
            for (int i = 0; i < offsets.Length; i++)
            {
                var rect = NewRect("Shadow_" + i, parent);
                rect.anchorMin = source.anchorMin;
                rect.anchorMax = source.anchorMax;
                rect.pivot = source.pivot;
                rect.offsetMin = source.offsetMin + offsets[i];
                rect.offsetMax = source.offsetMax + offsets[i];
                var shadow = AddText(rect, label.text, label.fontSize, new Color(0.08f, 0.05f, 0.03f, 0.95f), label.alignment, true);
                shadow.raycastTarget = false;
                rect.SetSiblingIndex(source.GetSiblingIndex());
            }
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
