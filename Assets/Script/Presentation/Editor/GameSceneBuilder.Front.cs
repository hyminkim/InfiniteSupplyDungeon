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

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(TitleScenePath, true),
                new EditorBuildSettingsScene(LoadingScenePath, true),
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true), // 디버그용으로 남겨 둔다.
            };

            AssetDatabase.SaveAssets();
            Debug.Log("[GameSceneBuilder] Title.unity, Loading.unity 를 만들고 Build Settings를 Title → Loading → Game → SampleScene 순으로 맞췄다.");
        }

        static void FinishFrontScene(UnityEngine.SceneManagement.Scene scene, RectTransform canvasRect, SafeAreaFitter fitter, string path)
        {
            fitter.Apply();
            foreach (var cover in canvasRect.GetComponentsInChildren<CoverImage>(true)) cover.Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
        }

        // ── 타이틀 ──────────────────────────────────────────────

        static void BuildTitleScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LoadCommonAssets(); // NewScene이 에셋 참조를 날리므로 다시 읽는다.
            CreateSkinProvider();
            CreateEventSystem();
            var canvasRect = CreateCanvas(new Color32(0x1B, 0x14, 0x10, 0xFF), out var safeArea, out var fitter);

            // 레이어 배경(뒤: 산·던전, 앞: 마을). 노치 영역까지 덮도록 SafeArea 밖(캔버스 루트)에 둔다.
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
            // 옛 타이틀 그림에서 딴 판(ui_title_prompt)은 새 배경과 어울리지 않아, 불러오기 버튼과 같은 갈색 판을 쓴다.
            var promptImage = AddImage(prompt, SkinKeys.BtnBlank, true);
            promptImage.raycastTarget = false;
            var promptLabel = NewRect("Label", prompt);
            Stretch(promptLabel, 40f, 10f, 40f, 10f);
            var promptText = AddText(promptLabel, "화면을 터치하여 시작하세요", 40, Bright, TextAlignmentOptions.Midline, true);
            promptText.raycastTarget = false;

            // 저장 기능은 보류라 일부러 리스너를 달지 않는다(버튼 모양만 있다).
            var load = NewRect("LoadButton", safeArea);
            load.anchorMin = load.anchorMax = new Vector2(0.5f, 0f);
            load.pivot = new Vector2(0.5f, 0f);
            load.anchoredPosition = new Vector2(0f, 110f);
            load.sizeDelta = new Vector2(560f, 100f);
            var loadImage = AddImage(load, SkinKeys.BtnBlank, true);
            loadImage.raycastTarget = true;
            var loadButton = load.gameObject.AddComponent<Button>();
            loadButton.targetGraphic = loadImage;
            var loadLabel = NewRect("Label", load);
            Stretch(loadLabel, 16f, 6f, 16f, 6f);
            AddText(loadLabel, "저장된 게임 불러오기", 34, Bright, TextAlignmentOptions.Midline, true);

            var fadeRect = NewRect("Fade", canvasRect);
            Stretch(fadeRect);
            var fadeImage = fadeRect.gameObject.AddComponent<Image>();
            fadeImage.color = new Color(0f, 0f, 0f, 0f);
            fadeImage.raycastTarget = false;

            var screenObject = new GameObject("TitleScreen");
            var screen = screenObject.AddComponent<TitleScreen>();
            SetRef(screen, "promptText", promptText);
            SetRef(screen, "tapButton", tapButton);
            SetRef(screen, "fade", fadeImage);
            SetRef(screen, "layered", layered);

            FinishFrontScene(scene, canvasRect, fitter, TitleScenePath);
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

            var stage = NewRect("Stage", safeArea);
            stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
            stage.pivot = new Vector2(0.5f, 0.5f);
            stage.anchoredPosition = Vector2.zero;
            stage.sizeDelta = new Vector2(1000f, 700f);

            var label = NewRect("Label", stage);
            PlaceCentered(label, new Vector2(0f, 190f), new Vector2(497f, 220f), new Vector2(0.5f, 0.5f));
            AddImage(label, SkinKeys.LoadingLabel, false).preserveAspect = true;

            var smith = NewRect("Smith", stage);
            PlaceCentered(smith, new Vector2(-290f, -170f), new Vector2(280f, 245f), new Vector2(0.5f, 0f));
            AddImage(smith, SkinKeys.LoadingSmith, false).preserveAspect = true;

            var product = NewRect("Product", stage);
            PlaceCentered(product, new Vector2(300f, -160f), new Vector2(186f, 180f), new Vector2(0.5f, 0f));
            AddImage(product, SkinKeys.Icon(ItemId.IronSword), false).preserveAspect = true;

            var dotsRoot = NewRect("Dots", stage);
            PlaceCentered(dotsRoot, new Vector2(25f, -95f), new Vector2(320f, 40f), new Vector2(0.5f, 0.5f));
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
            SetRef(screen, "smith", smith);
            SetRef(screen, "product", product.GetComponent<SkinImage>());
            SetRef(screen, "productRect", product);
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
