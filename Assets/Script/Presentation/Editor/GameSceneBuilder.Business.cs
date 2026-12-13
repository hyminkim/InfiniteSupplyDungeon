using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// GameSceneBuilder의 6d 부분: 영업 화면(연출), 결산 창, 창고 정리 창.
    /// 좌표는 여기가 단일 진실이다(영업 화면의 손님 줄 위치·간격은 BusinessScreen 인스펙터 값). 연출 앵커는 배경 그림 안의 정규화 좌표(왼쪽-아래 원점)다.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        // 배경 그림 안의 정규화 좌표(왼쪽-아래 원점). 대기열 앵커·말풍선은 런타임에 BusinessScreen이 맨 앞 손님 머리 위로 옮긴다(초기값일 뿐).
        static readonly Vector2 QueueHeadAnchor = new Vector2(0.80f, 0.52f);
        static readonly Vector2 CounterAnchor = new Vector2(0.50f, 0.30f);

        // ── 영업 화면 ───────────────────────────────────────────

        static GameObject BuildBusinessScreen(RectTransform parent)
        {
            var root = NewRect("BusinessScreen", parent);
            Stretch(root);
            var screen = root.gameObject.AddComponent<BusinessScreen>();

            // 장면: 화면 전체를 배경(cover)으로 덮고, 점원(배경과 같은 크기로 포갬)과 손님 자리 4장(맨 앞 → 줄 끝 뒤)을 겹친다.
            // 배치 규칙은 다른 탭 일러스트와 같은 LayeredIllustration(fitInside, 0번 기본 cover). 조정값·키는 BusinessScreen이 넣는다.
            var scene = NewRect("Scene", root);
            Stretch(scene);
            scene.gameObject.AddComponent<RectMask2D>();
            var layers = NewRect("Layers", scene);
            Stretch(layers);
            var layered = layers.gameObject.AddComponent<LayeredIllustration>();
            SetBool(layered, "fitInside", true);
            SetFloat(layered, "topInset", 0f);
            SetFloat(layered, "maxFitHeight", 0f);
            var layerKeys = new[]
            {
                SkinKeys.IllustSaleBack, SkinKeys.IllustSaleClerk,
                SkinKeys.IllustSaleCustomers[0], SkinKeys.IllustSaleCustomers[1], SkinKeys.IllustSaleCustomers[2], SkinKeys.IllustSaleCustomers[3],
            };
            var layerNames = new[] { "Back", "Clerk", "Customer0", "Customer1", "Customer2", "Customer3" };
            var layerSkins = new Object[layerKeys.Length];
            var layerImages = new Image[layerKeys.Length];
            for (int i = 0; i < layerKeys.Length; i++)
            {
                var layerRect = NewRect(layerNames[i], layers);
                var layerImage = AddImage(layerRect, layerKeys[i], false);
                layerImage.preserveAspect = false;
                layerImage.raycastTarget = i == 0; // 배경이 뒤쪽(비활성 화면)이 눌리지 않게 막는다.
                if (i >= 2) layerImage.color = new Color(1f, 1f, 1f, 0f); // 손님은 연출이 시작될 때 보인다
                layerSkins[i] = layerRect.GetComponent<SkinImage>();
                layerImages[i] = layerImage;
            }
            SetObjectArray(layered, "layers", layerSkins);

            // 연출 무대: 배경 레이어와 같은 크기·위치를 따라가는 빈 사각형(BusinessScreen이 매 프레임 맞춘다). 손님 레이어보다 뒤에 둬 위에 그려진다.
            var art = NewRect("Stage", layers);
            art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(1080f, 1620f);

            // 연출 앵커(크기 0, 무대의 정규화 위치)
            var queue = NewRect("QueueAnchor", art);
            queue.anchorMin = queue.anchorMax = QueueHeadAnchor;
            queue.sizeDelta = Vector2.zero;
            queue.anchoredPosition = Vector2.zero;
            var counter = NewRect("CounterAnchor", art);
            counter.anchorMin = counter.anchorMax = CounterAnchor;
            counter.sizeDelta = Vector2.zero;
            counter.anchoredPosition = Vector2.zero;

            // 말풍선: 대기열 머리 위. 크기는 런타임에 글에 맞춘다.
            var bubble = NewRect("SpeechBubble", art);
            bubble.anchorMin = bubble.anchorMax = QueueHeadAnchor;
            bubble.pivot = new Vector2(0.8f, 0f); // 맨 앞 손님이 오른쪽이라 풍선은 왼쪽으로 뻗는다
            bubble.anchoredPosition = Vector2.zero; // 위치는 BusinessScreen.bubbleOffset(인스펙터)으로 맞춘다
            bubble.sizeDelta = new Vector2(420f, 110f);
            var bubbleImage = AddImage(bubble, "ui_speech_bubble", true);
            bubbleImage.pixelsPerUnitMultiplier = 0.3f;
            var bubbleGroup = bubble.gameObject.AddComponent<CanvasGroup>();
            bubbleGroup.blocksRaycasts = false;
            bubbleGroup.interactable = false;
            var bubbleLabel = NewRect("Label", bubble);
            Stretch(bubbleLabel, 18f, 40f, 18f, 14f); // 아래 40은 스프라이트 하단 장식선 자리
            var bubbleText = AddText(bubbleLabel, "", UiType.Body, UiType.BodyColor.light, TextAlignmentOptions.Midline, false);
            bubbleText.textWrappingMode = TextWrappingModes.Normal;
            bubble.gameObject.SetActive(false);

            // 팝 템플릿(꺼 둔다)
            var coin = NewRect("CoinTemplate", art);
            coin.sizeDelta = new Vector2(84f, 90f);
            AddImage(coin, "icon_coin_pop", false).preserveAspect = true;
            coin.gameObject.AddComponent<CanvasGroup>();
            coin.gameObject.SetActive(false);
            var itemPop = NewRect("ItemTemplate", art);
            itemPop.sizeDelta = new Vector2(104f, 104f);
            AddImage(itemPop, SkinKeys.Icon(ItemId.IronSword), false).preserveAspect = true;
            itemPop.gameObject.AddComponent<CanvasGroup>();
            itemPop.gameObject.SetActive(false);

            // 콘텐츠 열(머리글·판·건너뛰기)
            var column = NewRect("Column", root);
            Stretch(column);
            SetFloat(column.gameObject.AddComponent<ContentColumn>(), "maxWidth", 0f); // 폭 상한 없음(화면 전체 폭)

            // 머리글: BannerPlate(어두운 판, 양 끝 금색 뾰족) + 위·아래 가장자리 중앙의 다이아몬드 장식.
            // 제목과 "N일차 - 오후"는 판 안쪽 가운데에 두고, 글자는 자동 크기(최대값 제한)라 넘치지 않는다.
            var header = BuildBannerPlate(column, "Header", new Vector2(720f, 170f), out _);
            header.anchorMin = header.anchorMax = new Vector2(0.5f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -40f);
            var titleRect = NewRect("Title", header);
            Anchor(titleRect, 0.2f, 0.47f, 0.8f, 0.9f);
            var titleText = AddText(titleRect, "영업 중", UiType.ScreenTitle, UiType.ScreenTitleColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(titleText, UiType.ScreenTitle);
            var subRect = NewRect("Sub", header);
            Anchor(subRect, 0.2f, 0.14f, 0.8f, 0.44f);
            var subText = AddText(subRect, "DAY 1", UiType.ScreenTitle, UiType.ScreenTitleColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(subText, UiType.ScreenTitle);

            // 건너뛰기: 머리글보다 한참 아래, 일러스트 위 오른쪽(회색 버튼). 일러스트 위에 얹는다.
            var skip = NewRect("SkipButton", column);
            TR(skip, 24f, 316f, 250f, 76f);
            var skipImage = AddImage(skip, SkinKeys.BtnGray, true);
            skipImage.raycastTarget = true;
            var skipButton = skip.gameObject.AddComponent<Button>();
            skipButton.targetGraphic = skipImage;
            var skipLabel = NewRect("Label", skip);
            Stretch(skipLabel, 10f, 4f, 10f, 4f);
            var skipText = AddText(skipLabel, "건너뛰기 ▶▶", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(skipText, UiType.Label);

            // 판매 현황 판
            var board = NewRect("SalesBoard", column);
            board.anchorMin = board.anchorMax = new Vector2(0.5f, 0f);
            board.pivot = new Vector2(0.5f, 0f);
            board.anchoredPosition = new Vector2(0f, 24f);
            board.sizeDelta = new Vector2(1000f, 350f);
            AddImage(board, SkinKeys.SalesBoard, true).pixelsPerUnitMultiplier = 0.75f;
            // 프레임 + 제목 바를 아트 가이드대로 합쳤다: 제목 바가 판의 위쪽 가장자리에 걸쳐 놓인다.
            var titlePlate = NewRect("TitlePlate", board);
            titlePlate.anchorMin = titlePlate.anchorMax = new Vector2(0.5f, 1f);
            titlePlate.pivot = new Vector2(0.5f, 0.5f);
            titlePlate.anchoredPosition = new Vector2(0f, -10f);
            titlePlate.sizeDelta = new Vector2(560f, 93f);
            AddImage(titlePlate, SkinKeys.SalesBoardTitle, true).pixelsPerUnitMultiplier = 0.75f;
            var boardTitle = NewRect("Label", titlePlate);
            Stretch(boardTitle, 60f, 8f, 60f, 8f);
            AddText(boardTitle, "오늘의 판매 현황", UiType.SectionTitle, UiType.SectionTitleColor.dark, TextAlignmentOptions.Midline, true);

            var columnRefs = new (SkinImage tile, TMP_Text name, TMP_Text count, Image fill)[ItemIds.Products.Length];
            for (int i = 0; i < columnRefs.Length; i++)
            {
                var cell = NewRect("Column_" + i, board);
                TL(cell, 60f + 220f * i, 76f, 220f, 250f);

                var tile = NewRect("Tile", cell);
                TL(tile, 62f, 0f, 96f, 96f);
                AddImage(tile, SkinKeys.Tile(ItemIds.Products[i]), false).preserveAspect = true;
                var name = Label(cell, "Name", 0f, 100f, 220f, 38f, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, true);
                var count = Label(cell, "Count", 0f, 138f, 220f, 38f, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, false);

                var gauge = NewRect("Gauge", cell);
                TL(gauge, 30f, 184f, 160f, 20f);
                var track = NewRect("Track", gauge);
                Stretch(track);
                AddImage(track, SkinKeys.GaugeTrack, true);
                var fillRect = NewRect("Fill", track);
                Stretch(fillRect, 3f, 3f, 3f, 3f);
                var fill = AddImage(fillRect, SkinKeys.GaugeFillYellow, false);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                fill.fillAmount = 1f;
                columnRefs[i] = (tile.GetComponent<SkinImage>(), name, count, fill);
            }

            SetRef(screen, "layered", layered);
            SetRef(screen, "backLayer", layerImages[0]);
            SetObjectArray(screen, "customerLayers", new Object[] { layerImages[2], layerImages[3], layerImages[4], layerImages[5] });
            Refs(screen,
                ("subText", subText), ("stage", art), ("queueAnchor", queue), ("counterAnchor", counter),
                ("bubble", bubble), ("bubbleText", bubbleText), ("bubbleGroup", bubbleGroup),
                ("coinTemplate", coin), ("itemTemplate", itemPop), ("skipButton", skipButton));
            SetArraySize(screen, "columns", columnRefs.Length);
            for (int i = 0; i < columnRefs.Length; i++)
            {
                string p = $"columns.Array.data[{i}].";
                SetRef(screen, p + "tile", columnRefs[i].tile);
                SetRef(screen, p + "itemName", columnRefs[i].name);
                SetRef(screen, p + "count", columnRefs[i].count);
                SetRef(screen, p + "gaugeFill", columnRefs[i].fill);
            }

            return SavePrefab(root.gameObject, "BusinessScreen");
        }

        /// <summary>
        /// 제목 판: BannerPlate(9-slice, 높이에 맞춰 캡을 키운다) + 위·아래 가장자리 중앙의 다이아몬드(늘리지 않은 별도 Image).
        /// 반환값은 판 RectTransform이고 크기만 정해져 있다(앵커·위치는 호출자가 정한다). 글자는 호출자가 판 안에 넣는다.
        /// </summary>
        static RectTransform BuildBannerPlate(RectTransform parent, string name, Vector2 size, out RectTransform diamondTop)
        {
            var plate = NewRect(name, parent);
            plate.sizeDelta = size;
            AddImage(plate, SkinKeys.BannerPlate, true);
            plate.gameObject.AddComponent<SliceFitHeight>();
            float diamondHeight = Mathf.Round(size.y * 0.34f);
            var diamondSize = new Vector2(diamondHeight * 40f / 48f, diamondHeight);
            diamondTop = NewRect("DiamondTop", plate);
            diamondTop.anchorMin = diamondTop.anchorMax = new Vector2(0.5f, 1f);
            diamondTop.sizeDelta = diamondSize;
            diamondTop.anchoredPosition = Vector2.zero;
            AddImage(diamondTop, SkinKeys.BannerDiamond, false).preserveAspect = true;
            var diamondBottom = NewRect("DiamondBottom", plate);
            diamondBottom.anchorMin = diamondBottom.anchorMax = new Vector2(0.5f, 0f);
            diamondBottom.sizeDelta = diamondSize;
            diamondBottom.anchoredPosition = Vector2.zero;
            AddImage(diamondBottom, SkinKeys.BannerDiamond, false).preserveAspect = true;
            return plate;
        }

        /// <summary>HorizontalLayoutGroup 안의 버튼(미리 정한 폭·높이). 꺼진 버튼은 자리를 차지하지 않는다.</summary>
        static Button BuildLayoutButton(RectTransform parent, string name, string key, string label, float fontSize, float width, float height,
            out CanvasGroup group)
        {
            var rect = NewRect(name, parent);
            var layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = height;
            group = rect.gameObject.AddComponent<CanvasGroup>();
            var image = AddImage(rect, key, true);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var labelRect = NewRect("Label", rect);
            Stretch(labelRect, 14f, 8f, 14f, 8f);
            AddText(labelRect, label, fontSize, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);
            return button;
        }

        // ── 창고 정리 창 ────────────────────────────────────────

        static GameObject BuildCleanupPopup(RectTransform parent)
        {
            var cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/QuantityCard.prefab");

            var root = NewRect("CleanupPopup", parent);
            Stretch(root);
            var popup = root.gameObject.AddComponent<CleanupPopup>();

            var modal = NewRect("Modal", root);
            Stretch(modal);

            var dim = NewRect("Dim", modal);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, UiColors.PopupDimAlpha);
            dimImage.raycastTarget = true;

            var frame = NewRect("Frame", modal);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(960f, 1600f);
            AddImage(frame, SkinKeys.PopupFrame, true).raycastTarget = true;

            var plate = NewRect("TitlePlate", frame);
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 0.5f);
            plate.anchoredPosition = new Vector2(0f, -30f);
            plate.sizeDelta = new Vector2(560f, 100f);
            AddImage(plate, SkinKeys.PopupTitle, true);
            var titleRect = NewRect("Title", plate);
            Stretch(titleRect, 96f, 8f, 96f, 8f);
            AutoSize(AddText(titleRect, "창고 정리", UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true), UiType.PopupTitle);

            var status = Label(frame, "Status", 48f, 100f, 864f, 44f, "", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.Midline, false);
            var step = Label(frame, "Step", 48f, 148f, 864f, 40f, "", UiType.Body, UiColors.Gold, TextAlignmentOptions.Midline, true);

            // 카드 스크롤(재사용 카드 8장)
            var content = BuildScroll(frame, "Cards", 30f, 252f, 30f, 200f, out var scroll);
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(0, 0, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var cards = new QuantityCard[ItemIds.Materials.Length + ItemIds.Products.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, content);
                instance.name = "Card_" + i;
                cards[i] = instance.GetComponent<QuantityCard>();
            }

            // 요약·오류·버튼
            var summaryRect = NewRect("Summary", frame);
            Anchor(summaryRect, 0f, 0f, 1f, 0f);
            summaryRect.offsetMin = new Vector2(48f, 196f);
            summaryRect.offsetMax = new Vector2(-48f, 244f);
            var summary = AddText(summaryRect, "", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.Midline, true);

            var errorRect = NewRect("Error", frame);
            Anchor(errorRect, 0f, 0f, 1f, 0f);
            errorRect.offsetMin = new Vector2(48f, 150f);
            errorRect.offsetMax = new Vector2(-48f, 192f);
            var error = AddText(errorRect, "", UiType.Label, UiColors.Warning, TextAlignmentOptions.Midline, false);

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

            var close = BuildLayoutButton(bar, "CloseButton", SkinKeys.BtnGray, "닫기", UiType.Button, 180f, 110f, out _);
            var secondary = BuildLayoutButton(bar, "SecondaryButton", SkinKeys.BtnRed, "폐기로 넘어가기", UiType.Button, 340f, 110f, out _);
            var primary = BuildLayoutButton(bar, "PrimaryButton", SkinKeys.CtaGreen, "매대로 옮기기", UiType.Button, 300f, 110f, out var primaryGroup);

            Refs(popup,
                ("modal", modal.gameObject), ("stepText", step), ("statusText", status), ("summaryText", summary),
                ("errorText", error), ("cardScroll", scroll),
                ("primaryButton", primary), ("primarySkin", primary.GetComponent<SkinImage>()), ("primaryLabel", primary.GetComponentInChildren<TMP_Text>()), ("primaryGroup", primaryGroup),
                ("secondaryButton", secondary), ("secondaryLabel", secondary.GetComponentInChildren<TMP_Text>()),
                ("closeButton", close));
            SetObjectArray(popup, "cards", cards);

            SavePrefab(root.gameObject, "CleanupPopup");
            modal.gameObject.SetActive(false);
            return root.gameObject;
        }
    }
}
