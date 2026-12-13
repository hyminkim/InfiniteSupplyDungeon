using System.IO;
using InfiniteSupplyDungeon.App;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.Audio;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// <c>ISD/Build Game Scene</c>. Assets/Scenes/Game.unity 와 Assets/Prefabs/UI 프리팹을 코드로 (다시) 만든다.
    ///
    /// 공식 아트가 들어오기 전까지 이 빌더가 모바일 UI 레이아웃의 단일 진실이다 — 위치·크기·앵커를 바꾸려면 씬을 손으로
    /// 만지지 말고 여기를 고치고 다시 실행한다(항상 새 씬으로 처음부터 만들므로 멱등이다).
    /// 모든 Image는 SkinImage 키로만 스프라이트를 정하고, 모든 글자는 Galmuri11 SDF를 쓴 TextMeshProUGUI다.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/Game.unity";
        const string PrefabFolder = "Assets/Prefabs/UI";

        static readonly Color Cream = new Color32(0xEA, 0xD9, 0xB0, 0xFF);
        static readonly Color Ink = new Color32(0x3A, 0x28, 0x18, 0xFF);
        static readonly Color Bright = new Color32(0xFF, 0xF3, 0xD6, 0xFF);

        static TMP_FontAsset font;
        static TMP_FontAsset fontBold;
        static UiSkin finalSkin;
        static UiSkin sampleSkin;

        [MenuItem("ISD/Build Game Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[GameSceneBuilder] 플레이 모드에서는 실행할 수 없다.");
                return;
            }

            bool commonOk = LoadCommonAssets();
            var balance = AssetDatabase.LoadAssetAtPath<BalanceTable>("Assets/Script/Data/BalanceTable.asset");
            var recipes = AssetDatabase.LoadAssetAtPath<RecipeTable>("Assets/Script/Data/RecipeTable.asset");
            var items = AssetDatabase.LoadAssetAtPath<ItemTable>("Assets/Script/Data/ItemTable.asset");
            var content = AssetDatabase.LoadAssetAtPath<ContentTable>("Assets/Script/Data/ContentTable.asset");
            if (!commonOk || balance == null || recipes == null || items == null || content == null)
            {
                Debug.LogError("[GameSceneBuilder] 필요한 에셋이 없다(폰트/스킨/데이터 테이블). Apply Import Settings → Build Font Asset → Rebuild Skins 순서로 먼저 실행하세요.");
                return;
            }

            EnsureFolder("Assets/Prefabs");
            EnsureFolder(PrefabFolder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // NewScene이 로드돼 있던 에셋 참조를 날리므로(fake null) 새 씬을 만든 뒤에 다시 읽는다.
            LoadCommonAssets();
            balance = AssetDatabase.LoadAssetAtPath<BalanceTable>("Assets/Script/Data/BalanceTable.asset");
            recipes = AssetDatabase.LoadAssetAtPath<RecipeTable>("Assets/Script/Data/RecipeTable.asset");
            items = AssetDatabase.LoadAssetAtPath<ItemTable>("Assets/Script/Data/ItemTable.asset");
            content = AssetDatabase.LoadAssetAtPath<ContentTable>("Assets/Script/Data/ContentTable.asset");

            // ── 비UI 오브젝트 ───────────────────────────────────
            var bootstrapObject = new GameObject("GameBootstrap");
            var bootstrap = bootstrapObject.AddComponent<GameBootstrap>();
            SetRef(bootstrap, "balance", balance);
            SetRef(bootstrap, "recipes", recipes);
            SetRef(bootstrap, "content", content);
            SetInt(bootstrap, "seed", 20260911);
            SetBool(bootstrap, "randomizeSeed", false);

            // 플레이 기록 수집(동의한 경우에만 동작). 설정 에셋이 없어도 기록은 되고 업로드만 건너뛴다.
            var playLogConfig = AssetDatabase.LoadAssetAtPath<PlayLogConfig>("Assets/Script/Data/PlayLogConfig.asset");
            if (playLogConfig == null) Debug.LogWarning("[GameSceneBuilder] PlayLogConfig.asset 이 없어 업로드 설정 없이 만든다.");
            var playLogService = bootstrapObject.AddComponent<PlayLogService>();
            SetRef(playLogService, "config", playLogConfig);
            SetRef(bootstrap, "playLog", playLogService);

            CreateSkinProvider();
            CreateEventSystem();

            var debugObject = new GameObject("DebugSessionView");
            var debugView = debugObject.AddComponent<DebugSessionView>();
            SetRef(debugView, "items", items);
            debugView.enabled = false;

            // ── 캔버스 ──────────────────────────────────────────
            var canvasRect = CreateCanvas(new Color32(0x1B, 0x14, 0x10, 0xFF), out var safeArea, out var fitter);
            var canvasObject = canvasRect.gameObject;

            var shopOps = BuildShopOps(safeArea);
            var business = BuildBusinessScreen(safeArea);
            var settlement = BuildSettlementPopup(safeArea);
            var cleanup = BuildCleanupPopup(safeArea);
            var night = BuildNightScreen(safeArea);
            BuildMorningNewsPopup(safeArea); // 확인 창 아래(확인 창이 위에 겹쳐 뜬다)
            BuildConfirmPopup(safeArea);
            BuildHelpPopup(safeArea); // 확인 창 위(소문 팝업 [?]), 튜토리얼 층 아래
            BuildOptionsPopup(safeArea); // 도움말 위, 튜토리얼 층 아래
            BuildGameOverScreen(safeArea); // 게임 오버 덮개: 옵션 위, 튜토리얼 층 아래

            // ── 라우터 ──────────────────────────────────────────
            var routerObject = new GameObject("GameScreenRouter");
            var router = routerObject.AddComponent<GameScreenRouter>();
            SetRef(router, "items", items);
            SetRef(router, "shopOps", shopOps.GetComponent<ShopOpsScreen>());
            SetRef(router, "business", business.GetComponent<BusinessScreen>());
            SetRef(router, "settlement", settlement.GetComponent<SettlementPopup>());
            SetRef(router, "cleanup", cleanup.GetComponent<CleanupPopup>());
            SetRef(router, "night", night.GetComponent<NightScreen>());

            // 튜토리얼 층은 안전 영역의 맨 마지막 자식이어야 확인 창·토스트까지 덮는다.
            BuildTutorial(safeArea, router, shopOps.GetComponent<ShopOpsScreen>(), night.GetComponent<NightScreen>(), settlement.GetComponent<SettlementPopup>());

            // 프리팹 인스턴스의 초기 레이아웃값을 한 번 맞춰 둔다(런타임에는 컴포넌트가 다시 계산한다).
            fitter.Apply();
            foreach (var column in canvasObject.GetComponentsInChildren<ContentColumn>(true)) column.Apply();
            foreach (var layout in canvasObject.GetComponentsInChildren<ShopOpsLayout>(true)) layout.Apply();
            foreach (var cover in canvasObject.GetComponentsInChildren<CoverImage>(true)) cover.Apply();

            AddSoundHooks(canvasObject); // 프리팹 밖의 씬 버튼

            business.SetActive(false);
            settlement.SetActive(false);
            night.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[GameSceneBuilder] Game.unity 와 UI 프리팹을 만들었다.");
        }

        // ── 공통 장면 뼈대(Game·Title·Loading 공용) ─────────────

        /// <summary>폰트·스킨을 (다시) 읽는다. NewScene 직후에 한 번 더 불러야 한다. 하나라도 없으면 오류를 남기고 false.</summary>
        static bool LoadCommonAssets()
        {
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontBuilder.RegularAsset);
            fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontBuilder.BoldAsset);
            finalSkin = AssetDatabase.LoadAssetAtPath<UiSkin>(SkinBuilder.FinalSkinPath);
            sampleSkin = AssetDatabase.LoadAssetAtPath<UiSkin>(SkinBuilder.SampleSkinPath);
            return font != null && fontBold != null && finalSkin != null && sampleSkin != null;
        }

        static SkinProvider CreateSkinProvider()
        {
            var skinObject = new GameObject("SkinProvider");
            var skinProvider = skinObject.AddComponent<SkinProvider>();
            SetRef(skinProvider, "finalSkin", finalSkin);
            SetRef(skinProvider, "sampleSkin", sampleSkin);
            return skinProvider;
        }

        static void CreateEventSystem()
        {
            var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
            var inputModule = eventSystemObject.AddComponent<InputSystemUIInputModule>();
            // 기본 액션은 정적으로 캐시되는데 NewScene이 그 에셋을 날린다. 먼저 비워야 두 번째 실행부터도 만들어진다.
            // (UnassignActions는 에디트 모드에서 Destroy를 불러 오류를 내므로 캐시 필드만 직접 비운다.)
            typeof(InputSystemUIInputModule).GetField("defaultActions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.SetValue(null, null);
            inputModule.AssignDefaultActions();
        }

        /// <summary>1080x1920 기준 캔버스 + 전체 배경 + 안전 영역을 만든다. 캔버스의 RectTransform을 돌려준다.</summary>
        static RectTransform CreateCanvas(Color backgroundColor, out RectTransform safeArea, out SafeAreaFitter fitter)
        {
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var canvasRect = (RectTransform)canvasObject.transform;

            var background = NewRect("Background", canvasRect);
            Stretch(background);
            var backgroundImage = background.gameObject.AddComponent<Image>();
            backgroundImage.color = backgroundColor;
            backgroundImage.raycastTarget = false;

            safeArea = NewRect("SafeArea", canvasRect);
            Stretch(safeArea);
            fitter = safeArea.gameObject.AddComponent<SafeAreaFitter>();
            return canvasRect;
        }

        // ── ShopOps 화면 ────────────────────────────────────────

        static GameObject BuildShopOps(RectTransform parent)
        {
            var root = NewRect("ShopOpsScreen", parent);
            Stretch(root);
            var screen = root.gameObject.AddComponent<ShopOpsScreen>();
            var layout = root.gameObject.AddComponent<ShopOpsLayout>();

            // 일러스트(캔버스 전체 폭, 콘텐츠 열 밖)
            var illustration = NewRect("Illustration", root);
            illustration.gameObject.AddComponent<RectMask2D>();
            var cover = illustration.gameObject.AddComponent<CoverImage>();
            var art = NewRect("Art", illustration);
            var artImage = AddImage(art, SkinKeys.IllustInfo, false);
            artImage.preserveAspect = false;
            SetRef(cover, "art", artImage);
            SetFloat(cover, "anchorY", 0f);

            // 레이어 일러스트(매대 탭 공식 아트). 레이어 스프라이트가 없으면 꺼 둔 채 단일 Art를 쓴다.
            var layers = NewRect("Layers", illustration); // 부모 Illustration의 RectMask2D가 후경 cover의 넘침을 자른다
            Stretch(layers);
            var layered = layers.gameObject.AddComponent<LayeredIllustration>();
            SetBool(layered, "fitInside", true);
            SetFloat(layered, "topInset", 150f); // ShopOpsLayout의 상단 바 높이(topBarHeight)와 같다
            SetFloat(layered, "maxFitHeight", 550f); // 키 큰 폰에서 캐릭터가 같이 커지지 않게 하는 상한
            var layerKeys = new[] { SkinKeys.IllustCounterBack, SkinKeys.IllustInfoFore, SkinKeys.IllustInfoFore, SkinKeys.IllustInfoFore }; // 초기 키일 뿐, 탭이 바뀔 때 ShopOpsScreen이 실제 키를 넣는다
            var layerNames = new[] { "Back", "Mid", "Fore", "Front" };
            var layerSkins = new Object[layerKeys.Length];
            for (int i = 0; i < layerKeys.Length; i++)
            {
                var layerRect = NewRect(layerNames[i], layers);
                var layerImage = AddImage(layerRect, layerKeys[i], false);
                layerImage.preserveAspect = false;
                layerImage.raycastTarget = false;
                layerSkins[i] = layerRect.GetComponent<SkinImage>();
            }
            SetObjectArray(layered, "layers", layerSkins);
            SetRef(layered, "screenMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Shared/Materials/UI_Screen.mat"));
            layers.gameObject.AddComponent<LayerAnimator>();
            layers.gameObject.SetActive(false);

            // 콘텐츠 열
            var column = NewRect("Column", root);
            Stretch(column);
            SetFloat(column.gameObject.AddComponent<ContentColumn>(), "maxWidth", 0f); // 폭 상한 없음(화면 전체 폭)

            var topBar = BuildTopBar(column);

            var panel = NewRect("Panel", column);
            AddImage(panel, SkinKeys.PanelFrame, true);
            var tabHost = NewRect("TabHost", panel);
            Stretch(tabHost, 34f, 30f, 34f, 30f);

            var tabObjects = BuildTabs(tabHost);

            BuildToast(panel);

            // 도움말 [?]: 일러스트 영역 오른쪽 위(상단 바 150 아래 20). 주제는 ShopOpsScreen이 현재 탭으로 정한다. 콘텐츠 열이 일러스트 형제보다 뒤에 있어 그림 위에 그려지고, 열 자체는 레이캐스트를 막지 않는다.
            var panelHelp = AddHelpButton(column, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -(150f + 20f + HelpButtonSize + 14f)), null);
            // [옵션] ⚙: [?] 바로 위(같은 크기·같은 오른쪽 선, 간격 14)로 세로로 쌓는다(UI-013). 맨 위가 옵션, 그 아래가 [?].
            AddOptionsButton(column, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -(150f + 20f)));

            var nav = BuildBottomNav(column);

            // 배선
            var topBarRect = (RectTransform)topBar.transform;
            SetRef(layout, "illustration", illustration);
            SetRef(layout, "topBar", topBarRect);
            SetRef(layout, "panel", panel);
            SetRef(layout, "nav", (RectTransform)nav.transform);
            SetFloat(layout, "panelMinHeight", 760f); // 카드는 ScrollRect 안에 있어 패널이 낮으면 스크롤된다
            SetFloat(layout, "panelShare", 0.6f); // 일러스트 : 패널 = 2 : 3

            SetRef(screen, "layout", layout);
            SetRef(screen, "topBar", topBar);
            SetRef(screen, "nav", nav);
            SetRef(screen, "illustration", art.GetComponent<SkinImage>());
            SetRef(screen, "layered", layered);
            SetObjectArray(screen, "tabPanels", tabObjects);
            SetRef(screen, "helpButton", panelHelp);

            return SavePrefab(root.gameObject, "ShopOpsScreen");
        }

        // 좌하단 기준 절대 배치(상단 바 칸 안). 피벗은 (0,0)이라 x,y가 왼쪽 아래 모서리다.
        static RectTransform PlaceBL(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        // 오른쪽 아래 기준(칸 오른쪽 가장자리에서 right만큼 안쪽).
        static RectTransform PlaceBR(RectTransform rt, float right, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-right, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        // 가로로 채우는 게이지(트랙 + 채움). 채움은 Filled 이미지다.
        static Image BuildBarGauge(RectTransform parent, string name, string fillKey, out RectTransform track)
        {
            track = NewRect(name, parent);
            AddImage(track, SkinKeys.GaugeTrack, true);
            var fill = NewRect("GaugeFill", track);
            Stretch(fill, 3f, 3f, 3f, 3f);
            var image = AddImage(fill, fillKey, false);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = 0;
            image.fillAmount = 0.5f;
            return image;
        }

        // 상단 바(UX-005): 가로 3등분(칸마다 1080/3 = 360). ① 창고 ② 던전 ③ 소지금. 칸 사이 구분선은 ui_topbar_divider.
        const float TopBarCellWidth = 360f;
        const float TopBarGaugeHeight = 16f;
        const float TopBarGaugeY = 34f;     // 두 게이지의 같은 세로 위치(칸 아래에서)
        const float TopBarTopLineY = 56f;   // 윗줄 글자 상자의 아래 y
        const float TopBarTopLineHeight = 44f;

        static TopStatusBar BuildTopBar(RectTransform parent)
        {
            var bar = NewRect("TopBar", parent);
            var status = bar.gameObject.AddComponent<TopStatusBar>();

            var frame = NewRect("Frame", bar);
            Stretch(frame);
            AddImage(frame, SkinKeys.TopbarFrame, true);

            var sections = NewRect("Sections", bar);
            Stretch(sections, 0f, 12f, 0f, 12f); // 칸은 캔버스 전체 폭을 3등분한다(칸 폭 360)
            for (int i = 0; i < 3; i++)
            {
                var cell = NewRect("Cell_" + i, sections);
                Anchor(cell, i / 3f, 0f, (i + 1) / 3f, 1f);
                cell.name = new[] { "Section_warehouse", "Section_dungeon", "Section_gold" }[i];
            }
            var warehouse = (RectTransform)sections.GetChild(0);
            var dungeon = (RectTransform)sections.GetChild(1);
            var gold = (RectTransform)sections.GetChild(2);

            // ① 창고: 왼쪽 아이콘 · 윗줄 '창고'(좌) + 'used / cap'(우) · 아랫줄 용량 게이지
            var warehouseIcon = PlaceBL(NewRect("Icon", warehouse), 36f, 36f, 64f, 68f);
            AddImage(warehouseIcon, SkinKeys.IconTopbarWarehouse, false).preserveAspect = true;
            const float textLeft = 116f;
            float textWidth = TopBarCellWidth - textLeft - 22f;
            var nameRect = PlaceBL(NewRect("Name", warehouse), textLeft, TopBarTopLineY, 100f, TopBarTopLineHeight);
            AddText(nameRect, "창고", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, false);
            var valueRect = PlaceBL(NewRect("Value", warehouse), textLeft + 70f, TopBarTopLineY, textWidth - 70f, TopBarTopLineHeight);
            var valueText = AddText(valueRect, "0 / 0", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineRight, false);
            var warehouseFill = BuildBarGauge(warehouse, "GaugeTrack", SkinKeys.GaugeFillYellow, out var warehouseTrack);
            PlaceBL(warehouseTrack, textLeft, TopBarGaugeY, textWidth, TopBarGaugeHeight);
            var warehouseButton = AddCellButton(warehouse);

            // ② 던전: 윗줄 '던전 폭주까지 N일'(리치 텍스트) · 아랫줄 던전 체력 게이지(빨강 채움, 수치 없음)
            const float dungeonPad = 26f;
            var captionRect = PlaceBL(NewRect("Caption", dungeon), dungeonPad, TopBarTopLineY, TopBarCellWidth - dungeonPad * 2f, TopBarTopLineHeight);
            var captionText = AddText(captionRect, "던전 폭주까지 6일", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, false);
            captionText.richText = true;
            var dungeonFill = BuildBarGauge(dungeon, "HpTrack", SkinKeys.GaugeFillRed, out var dungeonTrack);
            PlaceBL(dungeonTrack, dungeonPad, TopBarGaugeY, TopBarCellWidth - dungeonPad * 2f, TopBarGaugeHeight);
            var dungeonButton = AddCellButton(dungeon);

            // ③ 소지금: 세로 2줄 오른쪽 정렬. 경고 아이콘은 창고 아이콘과 같은 자리·크기(평소엔 꺼 둔다).
            var goldWarning = PlaceBL(NewRect("Warning", gold), 36f, 36f, 64f, 68f);
            AddImage(goldWarning, SkinKeys.IconWarning, false).preserveAspect = true;
            goldWarning.gameObject.SetActive(false);
            var goldRect = PlaceBR(NewRect("Value", gold), 44f, 50f, 250f, 64f);
            var goldText = AddText(goldRect, "0 G", UiType.BigNumber, UiType.BigNumberColor.dark, TextAlignmentOptions.MidlineRight, true);
            var repairRect = PlaceBR(NewRect("Repair", gold), 44f, 18f, 250f, 34f);
            var repairText = AddText(repairRect, "수리비 0 G", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineRight, false);

            // 칸 사이 구분선(왼쪽 두 칸의 오른쪽 가장자리)
            for (int i = 0; i < 2; i++)
            {
                var divider = NewRect("Divider", sections.GetChild(i));
                divider.anchorMin = divider.anchorMax = new Vector2(1f, 0.5f);
                divider.pivot = new Vector2(0.5f, 0.5f);
                divider.anchoredPosition = Vector2.zero;
                divider.sizeDelta = new Vector2(6f, 90f);
                AddImage(divider, SkinKeys.TopbarDivider, false);
            }

            SetRef(status, "warehouseButton", warehouseButton);
            SetRef(status, "warehouseValue", valueText);
            SetRef(status, "warehouseFill", warehouseFill);
            SetRef(status, "warehouseFillSkin", warehouseFill.GetComponent<SkinImage>());
            SetRef(status, "dungeonButton", dungeonButton);
            SetRef(status, "dungeonText", captionText);
            SetRef(status, "dungeonFill", dungeonFill);
            SetRef(status, "goldValue", goldText);
            SetRef(status, "repairValue", repairText);
            SetRef(status, "goldWarningIcon", goldWarning.gameObject);

            // 날짜 판(바 왼쪽 아래). 헤더에는 DAY · 옵션 · [?]만 남는다.
            var day = NewRect("DayPlate", bar);
            day.anchorMin = day.anchorMax = new Vector2(0f, 0f);
            day.pivot = new Vector2(0f, 1f);
            day.anchoredPosition = new Vector2(34f, -2f);
            day.sizeDelta = new Vector2(300f, 60f);
            AddImage(day, SkinKeys.DayBanner, true);
            var sun = NewRect("Sun", day);
            sun.anchorMin = sun.anchorMax = new Vector2(0f, 0.5f);
            sun.pivot = new Vector2(0f, 0.5f);
            sun.anchoredPosition = new Vector2(50f, 0f);
            sun.sizeDelta = new Vector2(40f, 40f);
            AddImage(sun, SkinKeys.IconSun, false).preserveAspect = true;
            var dayLabel = NewRect("Label", day);
            Anchor(dayLabel, 0.30f, 0f, 0.90f, 1f);
            var dayText = AddText(dayLabel, "DAY 1", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, true);
            SetRef(status, "dayLabel", dayText);

            return status;
        }

        // 칸 전체를 덮는 투명 버튼(레이캐스트만 받는다).
        static Button AddCellButton(RectTransform cell)
        {
            var hit = NewRect("Hit", cell);
            Stretch(hit);
            var image = hit.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            return button;
        }

        // ui_nav_frame 아트에서 잰 칸 구분선 x 위치(바 너비 대비): 왼쪽 바, 구분선 5개, 오른쪽 바.
        static readonly float[] NavDividers = { 0.00886f, 0.17595f, 0.33797f, 0.5f, 0.66287f, 0.82405f, 0.99114f };
        // 금색 칸 핀 바의 반폭(바 너비 대비) — 하이라이트를 이만큼 넓혀 구분선에 핀이 겹치게 한다.
        const float NavHighlightPad = 0.01392f;

        static BottomNav BuildBottomNav(RectTransform parent)
        {
            var navRect = NewRect("BottomNav", parent);
            var nav = navRect.gameObject.AddComponent<BottomNav>();

            var frame = NewRect("Frame", navRect);
            Stretch(frame);
            var frameImage = AddImage(frame, SkinKeys.NavFrame, true);
            // 프레임 보더(위/아래)를 가로 배율에 맞춰 핀·모서리 비율을 지킨다.
            frame.gameObject.AddComponent<SliceFitWidth>();

            string[] names = { "정보", "거래", "공방", "매대", "창고", "연구소" }; // ShopTab 순서
            string[] icons = { SkinKeys.IconNavInfo, SkinKeys.IconNavTrade, SkinKeys.IconNavWorkshop, SkinKeys.IconNavCounter, SkinKeys.IconNavWarehouse, SkinKeys.IconNavLab };

            var so = new SerializedObject(nav);
            var array = so.FindProperty("cells");
            array.arraySize = names.Length;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 하이라이트를 먼저 전부 만들어 칸(아이콘·라벨·버튼)이 그 위에 그려지게 한다.
            var highlights = new RectTransform[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var highlight = NewRect("Highlight_" + names[i], navRect);
                Anchor(highlight, NavDividers[i] - NavHighlightPad, 0f, NavDividers[i + 1] + NavHighlightPad, 1f);
                AddImage(highlight, SkinKeys.NavCellSelected, true);
                // 프레임과 같은 픽셀 배율로 그려 금색 핀이 바 핀과 같은 크기가 되게 한다.
                var fit = highlight.gameObject.AddComponent<SliceFitWidth>();
                SetRef(fit, "widthSource", frameImage);
                highlight.gameObject.SetActive(false);
                highlights[i] = highlight;
            }

            for (int i = 0; i < names.Length; i++)
            {
                var cell = NewRect("Cell_" + names[i], navRect);
                Anchor(cell, NavDividers[i], 0f, NavDividers[i + 1], 1f);
                // 투명 Image는 히트 영역 용도다(프레임 아트가 칸 모양을 그린다).
                var hit = cell.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                hit.raycastTarget = true;
                var button = cell.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                AddSoundHook(cell.gameObject, UiSoundKind.Switch);

                var icon = NewRect("Icon", cell);
                icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 1f);
                icon.pivot = new Vector2(0.5f, 1f);
                icon.anchoredPosition = new Vector2(0f, -34f);
                icon.sizeDelta = new Vector2(68f, 68f);
                AddImage(icon, icons[i], false).preserveAspect = true;

                var label = NewRect("Label", cell);
                Anchor(label, 0f, 0f, 1f, 0f);
                label.offsetMin = new Vector2(0f, 26f);
                label.offsetMax = new Vector2(0f, 73f);
                var text = AddText(label, names[i], UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);

                SetInt(nav, $"cells.Array.data[{i}].tab", i);
                SetRef(nav, $"cells.Array.data[{i}].button", button);
                SetRef(nav, $"cells.Array.data[{i}].highlight", highlights[i].gameObject);
                SetRef(nav, $"cells.Array.data[{i}].label", text);
            }

            return nav;
        }

        static void BuildToast(RectTransform panel)
        {
            var toast = NewRect("Toast", panel);
            toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 0f);
            toast.pivot = new Vector2(0.5f, 0f);
            toast.anchoredPosition = new Vector2(0f, 26f);
            toast.sizeDelta = new Vector2(720f, 76f);
            var image = AddImage(toast, SkinKeys.CardBg, true);
            image.color = new Color(0.12f, 0.08f, 0.05f, 0.95f);
            toast.gameObject.AddComponent<CanvasGroup>();
            var component = toast.gameObject.AddComponent<Toast>();

            var label = NewRect("Label", toast);
            Stretch(label, 20f, 6f, 20f, 6f);
            var text = AddText(label, "", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.Midline, false);
            SetRef(component, "label", text);
        }

        // ── 프리팹 ──────────────────────────────────────────────

        static GameObject SavePrefab(GameObject root, string name)
        {
            AddSoundHooks(root);
            string path = $"{PrefabFolder}/{name}.prefab";
            // 반환값은 프리팹 에셋 루트다. 씬 인스턴스(= 연결된 root)를 돌려줘야 이후 배선·토글이 에셋을 건드리지 않는다.
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, path, InteractionMode.AutomatedAction);
            return root;
        }

        // ── 소리 ────────────────────────────────────────────────

        static UiSoundHook AddSoundHook(GameObject go, UiSoundKind kind)
        {
            var hook = go.AddComponent<UiSoundHook>();
            SetInt(hook, "kind", (int)kind);
            return hook;
        }

        /// <summary>
        /// 아직 소리 훅이 없는 모든 Button에 클릭음을, Slider에 틱을 붙인다. 전환 버튼(Switch)과 확인 창의 확인 버튼(None)처럼
        /// 만들 때 이미 훅을 단 것, 그리고 반복 때마다 스스로 틱을 내는 RepeatButton은 건드리지 않는다.
        /// </summary>
        static void AddSoundHooks(GameObject root)
        {
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.GetComponent<UiSoundHook>() != null || button.GetComponent<RepeatButton>() != null) continue;
                AddSoundHook(button.gameObject, UiSoundKind.Click);
            }
            foreach (var slider in root.GetComponentsInChildren<Slider>(true))
            {
                if (slider.GetComponent<UiSoundHook>() != null) continue;
                AddSoundHook(slider.gameObject, UiSoundKind.Tick);
            }
        }

        // ── UI 도우미 ───────────────────────────────────────────

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static void Anchor(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        // SkinImage 키로만 스프라이트를 정한다. 보더가 있는 스프라이트만 Sliced로 그린다.
        static Image AddImage(RectTransform rt, string key, bool sliced)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            var skinImage = rt.gameObject.AddComponent<SkinImage>();
            skinImage.SetKey(key);
            if (sliced && image.sprite != null && image.sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            // 버튼 스프라이트는 높이를 버튼 높이에 맞춰 양 끝 캡을 지키고 가운데만 늘인다.
            if ((IsButtonKey(key) || IsPlateKey(key)) && image.type == Image.Type.Sliced) rt.gameObject.AddComponent<SliceFitHeight>();
            return image;
        }

        // ui_btn_*(+/-/MAX 포함), ui_cta_green, ui_subtab* 가 버튼 스프라이트다.
        static bool IsButtonKey(string key) =>
            key != null && (key.StartsWith("ui_btn_") || key == SkinKeys.CtaGreen || key == SkinKeys.Subtab || key == SkinKeys.SubtabSelected);

        // 양 끝이 뾰족하거나 깃발이 달린 판: 높이에 맞춰 캡을 균일하게 키워야 모양이 안 깨진다.
        static bool IsPlateKey(string key) =>
            key == SkinKeys.DayBanner || key == SkinKeys.TitlePlate || key == SkinKeys.PopupTitle
            || key == SkinKeys.SectionHeaderGreen || key == SkinKeys.SectionHeaderBlue || key == SkinKeys.NightHeader;

        static TextMeshProUGUI AddText(RectTransform rt, string text, float size, Color color, TextAlignmentOptions alignment, bool bold)
        {
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = bold ? fontBold : font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.enableAutoSizing = false;
            return tmp;
        }

        /// <summary>UI점검 §2.4: 자동 크기는 한 계층 아래까지만 줄어든다. 최대 = 계층 크기, 최소 = 한 계층 아래.</summary>
        static void AutoSize(TextMeshProUGUI tmp, int tierSize, int minOverride = 0)
        {
            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = tierSize;
            tmp.fontSizeMin = minOverride > 0 ? minOverride : UiType.OneTierBelow(tierSize);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ── SerializedObject 배선 도우미 ────────────────────────

        static SerializedProperty Prop(SerializedObject so, string path)
        {
            var property = so.FindProperty(path);
            if (property == null) Debug.LogError($"[GameSceneBuilder] {so.targetObject.GetType().Name}.{path} 필드를 찾을 수 없다.");
            return property;
        }

        static void SetRef(Object target, string path, Object value)
        {
            var so = new SerializedObject(target);
            var property = Prop(so, path);
            if (property == null) return;
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetRef(Object target, string path, GameObject value) => SetRef(target, path, (Object)value);

        static void SetInt(Object target, string path, int value)
        {
            var so = new SerializedObject(target);
            var property = Prop(so, path);
            if (property == null) return;
            if (property.propertyType == SerializedPropertyType.Enum) property.enumValueIndex = value;
            else property.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetFloat(Object target, string path, float value)
        {
            var so = new SerializedObject(target);
            var property = Prop(so, path);
            if (property == null) return;
            property.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetBool(Object target, string path, bool value)
        {
            var so = new SerializedObject(target);
            var property = Prop(so, path);
            if (property == null) return;
            property.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetObjectArray(Object target, string path, Object[] values)
        {
            var so = new SerializedObject(target);
            var property = Prop(so, path);
            if (property == null) return;
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
