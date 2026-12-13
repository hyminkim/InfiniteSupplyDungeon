using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// GameSceneBuilder의 6f 부분: 타이틀·로딩 씬. 좌표는 여기가 단일 진실이다.
    /// 프리팹 없이 오브젝트를 씬에 직접 둔다.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        const string TitleScenePath = "Assets/Scenes/Title.unity";
        const string LoadingScenePath = "Assets/Scenes/Loading.unity";
        const string CreditsScenePath = "Assets/Scenes/Credits.unity";

        [MenuItem("ISD/Build Title and Loading Scenes")]
        public static void BuildFrontScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[GameSceneBuilder] 플레이 모드에서는 실행할 수 없다.");
                return;
            }

            if (!LoadCommonAssets())
            {
                Debug.LogError("[GameSceneBuilder] 필요한 에셋이 없다(폰트/스킨). Apply Import Settings → Build Font Asset → Rebuild Skins 순서로 먼저 실행하세요.");
                return;
            }

            EnsureFolder("Assets/Scenes");
            BuildTitleScene();
            BuildLoadingScene();
            BuildCreditsScene();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(TitleScenePath, true),
                new EditorBuildSettingsScene(LoadingScenePath, true),
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(CreditsScenePath, true),
                new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true), // 디버그용으로 남겨 둔다.
            };

            AssetDatabase.SaveAssets();
            Debug.Log("[GameSceneBuilder] Title.unity, Loading.unity, Credits.unity 를 만들고 Build Settings를 Title → Loading → Game → Credits → SampleScene 순으로 맞췄다.");
        }

        static void FinishFrontScene(UnityEngine.SceneManagement.Scene scene, RectTransform canvasRect, SafeAreaFitter fitter, string path)
        {
            AddSoundHooks(canvasRect.gameObject);
            fitter.Apply();
            foreach (var cover in canvasRect.GetComponentsInChildren<CoverImage>(true)) cover.Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
        }

        // ── 타이틀 ──────────────────────────────────────────────

        // 타이틀·크레딧이 같이 쓰는 레이어 배경(뒤: 산·던전, 앞: 마을). 노치 영역까지 덮도록 SafeArea 밖(캔버스 루트)에 둔다.
        static LayeredIllustration BuildTitleLayers(RectTransform canvasRect)
        {
            var layersRoot = NewRect("Layers", canvasRect);
            Stretch(layersRoot);
            layersRoot.gameObject.AddComponent<RectMask2D>();
            var layered = layersRoot.gameObject.AddComponent<LayeredIllustration>();
            var layerKeys = new[] { SkinKeys.TitleBgBack, SkinKeys.TitleBgFore };
            var layerNames = new[] { "Back", "Fore" };
            var layerSkins = new Object[layerKeys.Length];
            for (int i = 0; i < layerKeys.Length; i++)
            {
                var layerRect = NewRect(layerNames[i], layersRoot);
                var layerImage = AddImage(layerRect, layerKeys[i], false);
                layerImage.preserveAspect = false;
                layerImage.raycastTarget = false;
                layerSkins[i] = layerRect.GetComponent<SkinImage>();
            }
            SetObjectArray(layered, "layers", layerSkins);
            SetFloat(layered, "anchorY", 0.6f); // 세로로 넘치는 만큼 위쪽을 더 남겨 던전 문이 잘리지 않게 한다.
            layersRoot.SetSiblingIndex(1); // Background 바로 뒤

            return layered;
        }


        static void BuildTitleScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LoadCommonAssets(); // NewScene이 에셋 참조를 날리므로 다시 읽는다.
            CreateSkinProvider();
            CreateEventSystem();
            var canvasRect = CreateCanvas(new Color32(0x1B, 0x14, 0x10, 0xFF), out var safeArea, out var fitter);

            var layered = BuildTitleLayers(canvasRect);

            var catcher = NewRect("TapCatcher", canvasRect);
            Stretch(catcher);
            var catcherImage = catcher.gameObject.AddComponent<Image>();
            catcherImage.color = new Color(0f, 0f, 0f, 0f);
            catcherImage.raycastTarget = true;
            var tapButton = catcher.gameObject.AddComponent<Button>();
            tapButton.transition = Selectable.Transition.None;
            tapButton.targetGraphic = catcherImage;
            catcher.SetSiblingIndex(2);

            // 로고. 산 중턱의 밝은 영역(마을 레이어의 어두운 비네트 위)에 둔다.
            var logo = NewRect("Logo", safeArea);
            PlaceCentered(logo, new Vector2(0f, 150f), new Vector2(880f, 280f), new Vector2(0.5f, 0.5f));
            var logoImage = AddImage(logo, SkinKeys.TitleLogo, false);
            logoImage.preserveAspect = true;
            logoImage.raycastTarget = false;

            var prompt = NewRect("Prompt", safeArea);
            prompt.anchorMin = prompt.anchorMax = new Vector2(0.5f, 0f);
            prompt.pivot = new Vector2(0.5f, 0f);
            prompt.anchoredPosition = new Vector2(0f, 250f);
            prompt.sizeDelta = new Vector2(720f, 124f);
            // 판 없이 떠 있는 레이블(UI-010). 배경과 대비되는 밝은 글자 + 어두운 외곽선, TitleScreen이 천천히 깜빡인다.
            var promptLabel = NewRect("Label", prompt);
            Stretch(promptLabel, 0f, 10f, 0f, 10f);
            var promptText = AddText(promptLabel, "화면을 터치하여 시작하세요", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);
            promptText.raycastTarget = false;
            AddTextShadow(promptText); // 산·지붕 어디에 걸쳐도 읽히도록 어두운 그림자
            prompt.gameObject.AddComponent<CanvasGroup>(); // TitleScreen이 이 알파로 깜빡인다(글자 + 그림자 함께)

            // 저장이 있을 때만 보이는 [이어하기](초록)와 그 아래 [새 게임](불투명 갈색 판). TitleScreen이 저장 여부로 켜고 끈다.
            var load = NewRect("LoadButton", safeArea);
            load.anchorMin = load.anchorMax = new Vector2(0.5f, 0f);
            load.pivot = new Vector2(0.5f, 0f);
            load.anchoredPosition = new Vector2(0f, 380f);
            load.sizeDelta = new Vector2(600f, 120f);
            var loadImage = AddImage(load, SkinKeys.BtnGreen, true);
            loadImage.raycastTarget = true;
            var loadButton = load.gameObject.AddComponent<Button>();
            loadButton.targetGraphic = loadImage;
            var loadLabel = NewRect("Label", load);
            Stretch(loadLabel, 16f, 6f, 16f, 6f);
            AddText(loadLabel, "이어하기", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            var newGameRect = NewRect("NewGameButton", safeArea);
            newGameRect.anchorMin = newGameRect.anchorMax = new Vector2(0.5f, 0f);
            newGameRect.pivot = new Vector2(0.5f, 0f);
            newGameRect.anchoredPosition = new Vector2(0f, 240f);
            newGameRect.sizeDelta = new Vector2(600f, 120f);
            var newGameImage = AddImage(newGameRect, SkinKeys.BtnBlank, true);
            newGameImage.raycastTarget = true;
            var newGameOpen = newGameRect.gameObject.AddComponent<Button>();
            newGameOpen.targetGraphic = newGameImage;
            var newGameOpenLabel = NewRect("Label", newGameRect);
            Stretch(newGameOpenLabel, 16f, 6f, 16f, 6f);
            AddText(newGameOpenLabel, "새 게임", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            var credits = NewRect("CreditsButton", safeArea);
            credits.anchorMin = credits.anchorMax = new Vector2(0.5f, 0f);
            credits.pivot = new Vector2(0.5f, 0f);
            credits.anchoredPosition = new Vector2(0f, 100f);
            credits.sizeDelta = new Vector2(360f, 100f);
            var creditsImage = AddImage(credits, SkinKeys.BtnBlank, true);
            creditsImage.raycastTarget = true;
            var creditsButton = credits.gameObject.AddComponent<Button>();
            creditsButton.targetGraphic = creditsImage;
            var creditsLabel = NewRect("Label", credits);
            Stretch(creditsLabel, 16f, 6f, 16f, 6f);
            AddText(creditsLabel, "크레딧", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            // 플레이 기록 동의 팝업(첫 실행에만 켜진다). 버튼 위, 페이드 아래에 둔다. 처음에는 꺼 둔다.
            var consent = NewRect("ConsentPanel", canvasRect);
            Stretch(consent);
            var consentDim = consent.gameObject.AddComponent<Image>();
            consentDim.color = new Color(0f, 0f, 0f, UiColors.PopupDimAlpha);
            consentDim.raycastTarget = true; // 뒤의 버튼·터치를 막는다.

            var consentBox = NewRect("Box", consent);
            PlaceCentered(consentBox, Vector2.zero, new Vector2(900f, 1000f), new Vector2(0.5f, 0.5f));
            AddImage(consentBox, SkinKeys.PanelFrame, true).raycastTarget = true;

            var consentTitle = NewRect("Title", consentBox);
            Anchor(consentTitle, 0f, 1f, 1f, 1f);
            consentTitle.pivot = new Vector2(0.5f, 1f);
            consentTitle.offsetMin = new Vector2(50f, -170f);
            consentTitle.offsetMax = new Vector2(-50f, -60f);
            AutoSize(AddText(consentTitle, "플레이 기록 수집 안내", UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true), UiType.PopupTitle);

            var consentBody = NewRect("Body", consentBox);
            Stretch(consentBody, 70f, 230f, 70f, 180f);
            var consentBodyText = AddText(consentBody,
                "이 데모는 밸런스 조정을 위해 익명 플레이 기록을 수집합니다.\n\n" +
                "수집 항목: 매일의 거래·제작·진열 선택, 골드와 재고, 결과\n" +
                "수집하지 않음: 이름, 연락처, 기기 정보, 위치\n\n" +
                "거부해도 게임은 똑같이 즐길 수 있습니다.",
                UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.TopLeft, false);
            consentBodyText.textWrappingMode = TextWrappingModes.Normal;
            consentBodyText.lineSpacing = 10f;

            Button MakeConsentButton(string name, string label, float x)
            {
                var rect = NewRect(name, consentBox);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(x, 70f);
                rect.sizeDelta = new Vector2(360f, 100f);
                var image = AddImage(rect, SkinKeys.BtnBlank, true);
                image.raycastTarget = true;
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var labelRect = NewRect("Label", rect);
                Stretch(labelRect, 16f, 6f, 16f, 6f);
                AddText(labelRect, label, UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);
                return button;
            }
            var consentAgree = MakeConsentButton("AgreeButton", "동의", -200f);
            var consentDecline = MakeConsentButton("DeclineButton", "거부", 200f);
            consent.gameObject.SetActive(false);

            // 새 게임 확인 팝업. 저장이 있는 채로 화면을 터치하면 뜬다(새로 시작하면 저장이 지워진다). 동의 팝업과 같은 모양, 처음에는 꺼 둔다.
            var newGame = NewRect("NewGamePanel", canvasRect);
            Stretch(newGame);
            var newGameDim = newGame.gameObject.AddComponent<Image>();
            newGameDim.color = new Color(0f, 0f, 0f, UiColors.PopupDimAlpha);
            newGameDim.raycastTarget = true;

            var newGameBox = NewRect("Box", newGame);
            PlaceCentered(newGameBox, Vector2.zero, new Vector2(900f, 700f), new Vector2(0.5f, 0.5f));
            AddImage(newGameBox, SkinKeys.PanelFrame, true).raycastTarget = true;

            var newGameTitle = NewRect("Title", newGameBox);
            Anchor(newGameTitle, 0f, 1f, 1f, 1f);
            newGameTitle.pivot = new Vector2(0.5f, 1f);
            newGameTitle.offsetMin = new Vector2(50f, -170f);
            newGameTitle.offsetMax = new Vector2(-50f, -60f);
            AutoSize(AddText(newGameTitle, "새 게임 시작", UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true), UiType.PopupTitle);

            var newGameBody = NewRect("Body", newGameBox);
            Stretch(newGameBody, 70f, 230f, 70f, 180f);
            var newGameBodyText = AddText(newGameBody,
                "저장된 게임이 있습니다.\n새로 시작하면 저장된 게임이 지워집니다.",
                UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.TopLeft, false);
            newGameBodyText.textWrappingMode = TextWrappingModes.Normal;
            newGameBodyText.lineSpacing = 10f;

            Button MakeNewGameButton(string name, string label, float x)
            {
                var rect = NewRect(name, newGameBox);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(x, 70f);
                rect.sizeDelta = new Vector2(360f, 100f);
                var image = AddImage(rect, SkinKeys.BtnBlank, true);
                image.raycastTarget = true;
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var labelRect = NewRect("Label", rect);
                Stretch(labelRect, 16f, 6f, 16f, 6f);
                AddText(labelRect, label, UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);
                return button;
            }
            var newGameConfirm = MakeNewGameButton("ConfirmButton", "새로 시작", -200f);
            var newGameCancel = MakeNewGameButton("CancelButton", "취소", 200f);
            newGame.gameObject.SetActive(false);

            var fadeRect = NewRect("Fade", canvasRect);
            Stretch(fadeRect);
            var fadeImage = fadeRect.gameObject.AddComponent<Image>();
            fadeImage.color = new Color(0f, 0f, 0f, 0f);
            fadeImage.raycastTarget = false;

            var screenObject = new GameObject("TitleScreen");
            var screen = screenObject.AddComponent<TitleScreen>();
            SetRef(screen, "promptText", promptText);
            SetRef(screen, "tapButton", tapButton);
            SetRef(screen, "creditsButton", creditsButton);
            SetRef(screen, "loadButton", loadButton);
            SetRef(screen, "newGameButton", newGameOpen);
            SetRef(screen, "promptRoot", prompt.gameObject);
            SetRef(screen, "fade", fadeImage);
            SetRef(screen, "layered", layered);
            SetRef(screen, "newGamePanel", newGame.gameObject);
            SetRef(screen, "newGameConfirm", newGameConfirm);
            SetRef(screen, "newGameCancel", newGameCancel);
            SetRef(screen, "consentPanel", consent.gameObject);
            SetRef(screen, "consentAgree", consentAgree);
            SetRef(screen, "consentDecline", consentDecline);

            FinishFrontScene(scene, canvasRect, fitter, TitleScenePath);
        }

        // ── 크레딧 ──────────────────────────────────────────────

        static void BuildCreditsScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LoadCommonAssets();
            CreateSkinProvider();
            CreateEventSystem();
            var canvasRect = CreateCanvas(new Color32(0x1B, 0x14, 0x10, 0xFF), out var safeArea, out var fitter);

            // 타이틀과 같은 배경 위에 어두운 막을 덮어 글이 읽히게 한다.
            var layered = BuildTitleLayers(canvasRect);
            var dim = NewRect("Dim", canvasRect);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.7f);
            dimImage.raycastTarget = false;
            dim.SetSiblingIndex(2);

            var column = NewRect("Column", safeArea);
            Stretch(column);
            column.gameObject.AddComponent<ContentColumn>();

            // 글 판. 위에는 제목 판, 아래에는 돌아가기 버튼 자리를 남긴다.
            var frame = NewRect("Frame", column);
            Stretch(frame, 40f, 230f, 40f, 170f);
            // 글 뒤에 어두운 바탕을 한 겹 더 깔아(액자 안쪽) 배경 그림이 글을 방해하지 않게 한다.
            var textBack = NewRect("TextBack", frame);
            Stretch(textBack, 14f, 14f, 14f, 14f);
            var textBackImage = textBack.gameObject.AddComponent<Image>();
            textBackImage.color = new Color(0.04f, 0.03f, 0.02f, 0.88f);
            textBackImage.raycastTarget = false;
            AddImage(frame, SkinKeys.PanelFrame, true).raycastTarget = false;

            var content = BuildScroll(frame, "BodyScroll", 60f, 50f, 60f, 60f, out var scroll);
            var body = AddText(content, CreditsContent.Text, UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.Top, false);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.richText = true;
            body.lineSpacing = 10f;
            body.margin = new Vector4(0f, 20f, 0f, 20f);
            var bodyFitter = content.gameObject.AddComponent<ContentSizeFitter>();
            bodyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var plate = NewRect("TitlePlate", column);
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 0.5f);
            plate.anchoredPosition = new Vector2(0f, -110f);
            plate.sizeDelta = new Vector2(560f, 100f);
            AddImage(plate, SkinKeys.PopupTitle, true).raycastTarget = false;
            var titleRect = NewRect("Title", plate);
            Stretch(titleRect, 96f, 8f, 96f, 8f);
            AddText(titleRect, CreditsContent.Title, UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true);

            var back = NewRect("BackButton", column);
            back.anchorMin = back.anchorMax = new Vector2(0.5f, 0f);
            back.pivot = new Vector2(0.5f, 0f);
            back.anchoredPosition = new Vector2(0f, 60f);
            back.sizeDelta = new Vector2(420f, 110f);
            var backImage = AddImage(back, SkinKeys.CtaGreen, true);
            backImage.raycastTarget = true;
            var backButton = back.gameObject.AddComponent<Button>();
            backButton.targetGraphic = backImage;
            var backLabel = NewRect("Label", back);
            Stretch(backLabel, 30f, 8f, 30f, 8f);
            AddText(backLabel, "돌아가기", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            var screenObject = new GameObject("CreditsScreen");
            var screen = screenObject.AddComponent<CreditsScreen>();
            SetRef(screen, "bodyText", body);
            SetRef(screen, "scroll", scroll);
            SetRef(screen, "backButton", backButton);
            SetRef(screen, "layered", layered);

            FinishFrontScene(scene, canvasRect, fitter, CreditsScenePath);
        }

        // ── 로딩 ────────────────────────────────────────────────

        static void BuildLoadingScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LoadCommonAssets();
            CreateSkinProvider();
            CreateEventSystem();
            // loading_label 스프라이트의 배경이 불투명한 검정이라 바탕도 정확히 검정이어야 한다.
            var canvasRect = CreateCanvas(Color.black, out var safeArea, out var fitter);

            // 레이어 배경. 노치까지 덮도록 SafeArea 밖(캔버스 루트)에 두고, Background 바로 뒤라 Stage보다 먼저 그려진다.
            var layersRoot = NewRect("Layers", canvasRect);
            Stretch(layersRoot);
            layersRoot.gameObject.AddComponent<RectMask2D>();
            var layered = layersRoot.gameObject.AddComponent<LayeredIllustration>();
            var layerKeys = new[] { SkinKeys.LoadingBgBack, SkinKeys.LoadingBgMid, SkinKeys.LoadingBgFore };
            var layerNames = new[] { "Back", "Mid", "Fore" };
            var layerSkins = new Object[layerKeys.Length];
            for (int i = 0; i < layerKeys.Length; i++)
            {
                var layerRect = NewRect(layerNames[i], layersRoot);
                var layerImage = AddImage(layerRect, layerKeys[i], false);
                layerImage.preserveAspect = false;
                layerImage.raycastTarget = false;
                layerSkins[i] = layerRect.GetComponent<SkinImage>();
            }
            SetObjectArray(layered, "layers", layerSkins);
            layersRoot.SetSiblingIndex(1); // Background(0) 바로 뒤, SafeArea 앞

            // 배경 전체를 어둡게 깔아 문구가 복잡한 배경 위에서도 또렷하게 보이게 한다.
            var dim = NewRect("Dim", canvasRect);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            // 리니어 색공간이라 알파를 화면에서 느끼는 것보다 높게 잡아야 체감상 충분히 어두워진다.
            dimImage.color = new Color(0f, 0f, 0f, 0.8f);
            dimImage.raycastTarget = false;
            dim.SetSiblingIndex(2); // 레이어 배경 바로 위, SafeArea(문구·캐릭터) 아래

            var stage = NewRect("Stage", safeArea);
            stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
            stage.pivot = new Vector2(0.5f, 0.5f);
            stage.anchoredPosition = Vector2.zero;
            stage.sizeDelta = new Vector2(1000f, 700f);

            var label = NewRect("Label", stage);
            PlaceCentered(label, new Vector2(0f, 190f), new Vector2(497f, 220f), new Vector2(0.5f, 0.5f));
            AddImage(label, SkinKeys.LoadingLabel, false).preserveAspect = true;

            var dotsRoot = NewRect("Dots", stage);
            PlaceCentered(dotsRoot, new Vector2(0f, -95f), new Vector2(320f, 40f), new Vector2(0.5f, 0.5f));
            var dots = new Object[9];
            for (int i = 0; i < 9; i++)
            {
                var dot = NewRect("Dot" + i, dotsRoot);
                PlaceCentered(dot, new Vector2(-150f + i * 37.5f, 0f), new Vector2(30f, 30f), new Vector2(0.5f, 0.5f));
                AddImage(dot, SkinKeys.LoadingDot, false).preserveAspect = true;
                dots[i] = dot;
            }

            var screenObject = new GameObject("LoadingScreen");
            var screen = screenObject.AddComponent<LoadingScreen>();
            SetObjectArray(screen, "dots", dots);
            SetRef(screen, "layered", layered);

            FinishFrontScene(scene, canvasRect, fitter, LoadingScenePath);
        }

        // 부모 중앙에 앵커를 두고 위치·크기·피벗을 정한다.
        static void PlaceCentered(RectTransform rt, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }
    }
}
