using System;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.Audio;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// GameSceneBuilder의 6c-2 부분: ShopOps 탭 내용(거래·공방·매대·창고·정보), 공용 위젯 프리팹(수량 카드·요약 줄·확인 창·게시판 줄)을 만든다.
    /// 좌표는 전부 여기가 단일 진실이다. 카드·표의 좌표는 위쪽-왼쪽(TL)/위쪽-오른쪽(TR) 기준 캔버스 단위다.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        static readonly Color InkSoft = new Color32(0x6B, 0x55, 0x3A, 0xFF);
        static readonly Color Gold = new Color32(0xE8, 0xB0, 0x4A, 0xFF);
        static readonly Color Warn = new Color32(0xE0, 0x5A, 0x4A, 0xFF);
        static readonly Color LineColor = new Color(1f, 0.85f, 0.55f, 0.18f);

        const float CardHeight = 240f;
        const float CompactCardHeight = 190f; // 거래 탭 전용: 카드 5장이 스크롤 없이 들어가도록 (폰 패널 1200 기준 뷰포트 990; 넘치면 FitContentToViewport가 축소)
        const float SummaryHeight = 140f;

        // ── 탭 호스트 ───────────────────────────────────────────

        /// <summary>ShopTab 순서(정보, 거래, 공방, 매대, 창고, 연구소)대로 탭 오브젝트를 만든다.</summary>
        static GameObject[] BuildTabs(RectTransform tabHost)
        {
            var cardPrefab = BuildQuantityCardPrefab("QuantityCard", false);
            var workshopCardPrefab = BuildQuantityCardPrefab("QuantityCardWorkshop", false, true); // SliderCard 바탕 + SliderCardSlot 아이콘 칸
            var compactCardPrefab = BuildQuantityCardPrefab("QuantityCardCompact", true);
            var summaryPrefab = BuildSummaryBarPrefab();
            var dayBannerPrefab = BuildDayBannerPrefab();
            var contractCardPrefab = BuildContractCardPrefab();
            var rumourCardPrefab = BuildRumourCardPrefab();

            var info = BuildInfoTab(tabHost, dayBannerPrefab, rumourCardPrefab, contractCardPrefab);
            var trade = BuildCardTab<TradeTab>("TradeTab", tabHost, compactCardPrefab, summaryPrefab, ShopCatalog.TradeMaterials.Count, out _, 8f);
            AddFuturesToTradeTab(trade, BuildFuturesCardPrefab());
            var workshop = BuildCardTab<WorkshopTab>("WorkshopTab", tabHost, workshopCardPrefab, summaryPrefab, ShopCatalog.CraftMaterials.Count, out _);
            var counter = BuildCardTab<CounterTab>("CounterTab", tabHost, cardPrefab, summaryPrefab, ItemIds.Products.Length, out _);
            var warehouse = BuildWarehouseTab(tabHost, summaryPrefab);

            var lab = BuildLabTab(tabHost, BuildResearchCardPrefab());

            return new[] { info, trade, workshop, counter, warehouse, lab };
        }

        /// <summary>카드 N장이 든 스크롤 + 아래에 붙는 요약 줄. 탭 컴포넌트의 cards/summary 필드를 배선한다.</summary>
        static GameObject BuildCardTab<T>(string name, RectTransform tabHost, GameObject cardPrefab, GameObject summaryPrefab, int cardCount, out QuantityCard[] cards, float spacing = 8f)
            where T : ShopTabView
        {
            var tab = NewRect(name, tabHost);
            Stretch(tab);
            var component = tab.gameObject.AddComponent<T>();

            var content = BuildScroll(tab, "Scroll", 0f, SummaryHeight + 10f, 0f, 0f, out var cardScroll);
            cardScroll.gameObject.AddComponent<FitContentToViewport>(); // 카드 목록이 뷰포트보다 높으면 균등 축소해 스크롤 없이 맞춘다
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = new RectOffset(16, 16, 6, 6);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            cards = new QuantityCard[cardCount];
            for (int i = 0; i < cardCount; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, content);
                instance.name = "Card_" + i;
                cards[i] = instance.GetComponent<QuantityCard>();
            }

            var summaryObject = AddSummaryBar(tab, summaryPrefab);

            SetObjectArray(component, "cards", cards);
            SetRef(component, "summary", summaryObject.GetComponent<SummaryBar>());
            return tab.gameObject;
        }

        /// <summary>탭 아래쪽에 요약 줄(SummaryHeight)을 붙인다. 위쪽 내용은 SummaryHeight + 10 만큼 비워 둔다.</summary>
        static GameObject AddSummaryBar(RectTransform tab, GameObject summaryPrefab)
        {
            var summaryObject = (GameObject)PrefabUtility.InstantiatePrefab(summaryPrefab, tab);
            summaryObject.name = "SummaryBar";
            var summaryRect = (RectTransform)summaryObject.transform;
            summaryRect.anchorMin = new Vector2(0f, 0f);
            summaryRect.anchorMax = new Vector2(1f, 0f);
            summaryRect.pivot = new Vector2(0.5f, 0f);
            summaryRect.anchoredPosition = Vector2.zero;
            summaryRect.sizeDelta = new Vector2(0f, SummaryHeight);
            return summaryObject;
        }

        /// <summary>세로 ScrollRect(뷰포트는 RectMask2D). 반환값은 Content. 좌·아래·오른쪽·위 여백으로 배치한다.</summary>
        static RectTransform BuildScroll(RectTransform parent, string name, float left, float bottom, float right, float top, out ScrollRect scroll)
        {
            var root = NewRect(name, parent);
            Stretch(root, left, bottom, right, top);
            scroll = root.gameObject.AddComponent<ScrollRect>();

            var viewport = NewRect("Viewport", root);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            return content;
        }

        // ── 수량 카드 프리팹 ────────────────────────────────────

        static GameObject BuildQuantityCardPrefab(string prefabName, bool compact, bool workshop = false)
        {
            float h = compact ? CompactCardHeight : CardHeight;
            var root = NewRect(prefabName, null);
            root.sizeDelta = new Vector2(980f, h);
            // 거래(compact)·매대·공방 카드 모두 가로형 아이템 카드 아트를 쓴다.
            AddImage(root, SkinKeys.SliderCard, true);
            var layoutElement = root.gameObject.AddComponent<LayoutElement>();
            layoutElement.minHeight = h;
            layoutElement.preferredHeight = h;
            var card = root.gameObject.AddComponent<QuantityCard>();

            // 왼쪽: 아이콘 칸 + 제목
            var slot = NewRect("IconSlot", root);
            if (workshop) TL(slot, 14f, 24f, 140f, 148f); // SliderCardSlot(94x88)의 비율
            else if (compact) TL(slot, 22f, 16f, 120f, 120f); else TL(slot, 14f, 24f, 140f, 148f);
            AddImage(slot, SkinKeys.SliderCardSlot, true);
            var tileRect = NewRect("Tile", slot);
            Stretch(tileRect, 8f, 8f, 8f, 8f);
            var tile = AddImage(tileRect, SkinKeys.Tile(ItemId.IronOre), false);
            tile.preserveAspect = true;

            var title = Label(root, "Title", 172f, workshop ? 12f : compact ? 8f : 14f, 400f, workshop ? 54f : compact ? 42f : 46f, "", workshop ? 42 : compact ? 32 : 42, UiColors.Ink, TextAlignmentOptions.MidlineLeft, true);
            if (workshop) // 이름은 카드에서 가장 크게. 긴 이름은 줄여서 들어가게 한다.
            {
                title.enableAutoSizing = true;
                title.fontSizeMin = 28f;
                title.fontSizeMax = 42f;
                title.overflowMode = TextOverflowModes.Ellipsis;
            }

            // 정보 줄 모드(거래)
            var infoGroup = NewRect("InfoGroup", root);
            Stretch(infoGroup);
            var info1Label = Label(infoGroup, "Info1Label", 172f, compact ? 56f : 74f, 130f, compact ? 34f : 36f, "시장가", 26, InkSoft, TextAlignmentOptions.MidlineLeft, false);
            var info1Value = Label(infoGroup, "Info1Value", 288f, compact ? 56f : 74f, 104f, compact ? 34f : 36f, "", 28, UiColors.Ink, TextAlignmentOptions.MidlineRight, true);
            var arrowRect = NewRect("DeltaArrow", infoGroup);
            if (compact) TL(arrowRect, 404f, 61f, 28f, 24f); else TL(arrowRect, 404f, 79f, 28f, 26f);
            AddImage(arrowRect, SkinKeys.ArrowUp, false).preserveAspect = true;
            var deltaText = Label(infoGroup, "DeltaText", 438f, compact ? 56f : 74f, 100f, compact ? 34f : 36f, "", 28, UiColors.Rise, TextAlignmentOptions.MidlineLeft, true);
            var info2Label = Label(infoGroup, "Info2Label", 172f, compact ? 96f : 116f, 130f, compact ? 34f : 36f, "남은 물량", 26, InkSoft, TextAlignmentOptions.MidlineLeft, false);
            var info2Value = Label(infoGroup, "Info2Value", 288f, compact ? 96f : 116f, 104f, compact ? 34f : 36f, "", 28, UiColors.Ink, TextAlignmentOptions.MidlineRight, true);

            // 설명 모드(가공·진열): 두 줄 말줄임
            var descRect = NewRect("Description", root);
            if (workshop) TL(descRect, 172f, 68f, 400f, 60f); // 설명은 두 줄까지, 이름보다 작고 흐리게
            else if (compact) TL(descRect, 172f, 54f, 232f, 90f); else TL(descRect, 172f, 66f, 232f, 100f);
            var description = AddText(descRect, "", 22, InkSoft, TextAlignmentOptions.TopLeft, false);
            description.textWrappingMode = TextWrappingModes.Normal;
            description.overflowMode = TextOverflowModes.Ellipsis;
            description.enableAutoSizing = true;
            description.fontSizeMin = 18f;
            description.fontSizeMax = 22f;
            description.maxVisibleLines = 3;
            descRect.gameObject.SetActive(false);

            // 가운데(선택): 아이콘 + 두 줄
            var middle = NewRect("MiddleGroup", root);
            Stretch(middle);
            var middleIconRect = NewRect("Icon", middle);
            if (workshop) TL(middleIconRect, 172f, 134f, 50f, 50f); // 공방은 아이콘 없이 왼쪽 열(172~572)에 두 줄만 쓴다(SetMiddle(null, ...))
            else if (compact) TL(middleIconRect, 404f, 20f, 50f, 52f); else TL(middleIconRect, 404f, 26f, 56f, 60f);
            AddImage(middleIconRect, SkinKeys.IconTopbarWarehouse, false).preserveAspect = true;
            TMP_Text middleLine1, middleLine2;
            if (workshop)
            {
                // 크기 위계: 이름(42) > 제품 보유(28 굵게) > 설명(22)·재료 보유(24, 흐림). 두 줄 모두 왼쪽 정렬.
                middleLine1 = Label(middle, "Line1", 172f, 132f, 400f, 38f, "", 28, UiColors.Ink, TextAlignmentOptions.MidlineLeft, true);
                middleLine2 = Label(middle, "Line2", 172f, 174f, 400f, 34f, "", 24, InkSoft, TextAlignmentOptions.MidlineLeft, false);
            }
            else
            {
                middleLine1 = Label(middle, "Line1", compact ? 460f : 466f, compact ? 28f : 38f, 116f, compact ? 36f : 40f, "", 22, UiColors.Ink, TextAlignmentOptions.MidlineLeft, true);
                middleLine2 = Label(middle, "Line2", 400f, compact ? 84f : 104f, 172f, compact ? 36f : 40f, "", 20, UiColors.Ink, TextAlignmentOptions.Midline, false);
            }
            middle.gameObject.SetActive(false);

            // 오른쪽: 수량 조작
            var controls = NewRect("Controls", root);
            if (workshop) TR(controls, 18f, 6f, 380f, 228f);
            else if (compact) TR(controls, 18f, 6f, 380f, 190f); else TR(controls, 18f, 8f, 380f, 240f);
            float by = workshop ? 32f : compact ? 26f : 34f, bh = workshop ? 76f : compact ? 68f : 84f;

            var caption = Label(controls, "Caption", 0f, 0f, 380f, compact ? 26f : 30f, "", compact ? 22 : 24, UiColors.Ink, TextAlignmentOptions.MidlineLeft, false);

            var zero = BuildBlankButton(controls, "Zero", 0f, by, 50f, bh, "0");
            var minus = BuildRepeatButton(controls, "Minus", SkinKeys.BtnMinus, 56f, by, 56f, bh);

            var valueBox = NewRect("ValueBox", controls);
            TL(valueBox, 118f, by, 110f, bh);
            var valueBoxImage = AddImage(valueBox, SkinKeys.ValueBox, true);
            var valueInput = BuildValueInput(valueBox, valueBoxImage);

            var plus = BuildRepeatButton(controls, "Plus", SkinKeys.BtnPlus, 234f, by, 56f, bh);

            // MAX 글자가 박힌 버튼 그림은 가로로 긴 9-슬라이스라, 84×54 칸에 늘리면 글자가 찌그러진다 → 빈 버튼 + 글자로 만든다.
            var maxButton = BuildBlankButton(controls, "Max", 296f, by, 84f, bh, "MAX");

            var slider = workshop ? BuildSlider(controls, 0f, 112f, 380f, 64f, 34f) : compact ? BuildSlider(controls, 0f, 98f, 380f, 58f, 34f) : BuildSlider(controls, 0f, 126f, 380f, 80f, 34f);

            TMP_Text footerCaption, footerValue;
            if (workshop)
            {
                // 같은 높이·같은 줄 칸에 중앙 정렬로 두어 글자 기준선이 맞는다(라벨 24 흐림 / 값 28 굵게).
                footerCaption = Label(controls, "FooterCaption", 0f, 190f, 170f, 36f, "", 24, InkSoft, TextAlignmentOptions.MidlineLeft, false);
                footerValue = Label(controls, "FooterValue", 170f, 190f, 210f, 36f, "", 28, UiColors.Ink, TextAlignmentOptions.MidlineRight, true);
            }
            else
            {
                footerCaption = Label(controls, "FooterCaption", 0f, compact ? 158f : 208f, 190f, compact ? 16f : 0f, "", compact ? 20 : 22, InkSoft, TextAlignmentOptions.MidlineLeft, false);
                footerValue = Label(controls, "FooterValue", 180f, compact ? 156f : 204f, 200f, compact ? 8f : 8f, "", compact ? 26 : 30, UiColors.Ink, TextAlignmentOptions.MidlineRight, true);
            }

            Refs(card,
                ("tile", tileRect.GetComponent<SkinImage>()),
                ("title", title),
                ("infoGroup", infoGroup.gameObject),
                ("info1Label", info1Label), ("info1Value", info1Value),
                ("deltaArrow", arrowRect.GetComponent<SkinImage>()), ("deltaText", deltaText),
                ("info2Label", info2Label), ("info2Value", info2Value),
                ("description", description),
                ("middleGroup", middle.gameObject),
                ("middleIcon", middleIconRect.GetComponent<SkinImage>()),
                ("middleLine1", middleLine1), ("middleLine2", middleLine2),
                ("caption", caption),
                ("zeroButton", zero), ("minusButton", minus), ("valueInput", valueInput),
                ("plusButton", plus), ("maxButton", maxButton), ("slider", slider),
                ("footerCaption", footerCaption), ("footerValue", footerValue));

            return SaveWidgetPrefab(root.gameObject, prefabName);
        }

        /// <summary>
        /// 값 칸의 숫자 입력(TMP_InputField). ValueBox 이미지가 배경이고 입력 칸은 그 안을 채운다.
        /// 눌림을 받으려면 입력 칸에 레이캐스트가 되는 그래픽이 있어야 하므로 투명 이미지를 깔고, 시각 반응(targetGraphic)은 ValueBox 이미지에 준다.
        /// </summary>
        static TMP_InputField BuildValueInput(RectTransform valueBox, Image valueBoxImage)
        {
            var inputRect = NewRect("Input", valueBox);
            Stretch(inputRect, 4f, 4f, 4f, 4f);
            var hit = inputRect.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;

            var areaRect = NewRect("Text Area", inputRect);
            Stretch(areaRect);
            areaRect.gameObject.AddComponent<RectMask2D>();

            var textRect = NewRect("Text", areaRect);
            Stretch(textRect);
            var text = AddText(textRect, "0", 32, UiColors.Bright, TextAlignmentOptions.Midline, true);

            var input = inputRect.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = areaRect;
            input.textComponent = text;
            input.fontAsset = fontBold;
            input.targetGraphic = valueBoxImage;
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = 5;
            input.keyboardType = TouchScreenKeyboardType.NumberPad;
            input.onFocusSelectAll = true;
            input.customCaretColor = true;
            input.caretColor = UiColors.Bright;
            var selection = UiColors.Bright;
            selection.a = 0.35f;
            input.selectionColor = selection;
            input.placeholder = null;
            input.text = "0";
            return input;
        }

        static Button BuildBlankButton(RectTransform parent, string name, float x, float y, float w, float h, string label)
        {
            var rect = NewRect(name, parent);
            TL(rect, x, y, w, h);
            var image = AddImage(rect, SkinKeys.BtnBlank, true);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var labelRect = NewRect("Label", rect);
            Stretch(labelRect, 2f, 2f, 2f, 2f);
            AddText(labelRect, label, 28, UiColors.Bright, TextAlignmentOptions.Midline, true);
            return button;
        }

        static RepeatButton BuildRepeatButton(RectTransform parent, string name, string key, float x, float y, float w, float h)
        {
            var rect = NewRect(name, parent);
            TL(rect, x, y, w, h);
            var image = AddImage(rect, key, true);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            return rect.gameObject.AddComponent<RepeatButton>();
        }

        /// <param name="hitExtraBottom">슬라이더 모양은 그대로 두고, 아래쪽(푸터 글자 자리)까지 투명한 터치 영역을 늘린다.</param>
        static Slider BuildSlider(RectTransform parent, float x, float y, float w, float h, float hitExtraBottom = 0f)
        {
            var rect = NewRect("Slider", parent);
            TL(rect, x, y, w, h);
            var slider = rect.gameObject.AddComponent<Slider>();

            if (hitExtraBottom > 0f)
            {
                var hitRect = NewRect("HitArea", rect);
                hitRect.anchorMin = Vector2.zero;
                hitRect.anchorMax = Vector2.one;
                hitRect.offsetMin = new Vector2(0f, -hitExtraBottom);
                hitRect.offsetMax = Vector2.zero;
                var hit = hitRect.gameObject.AddComponent<Image>();
                hit.color = new Color(1f, 1f, 1f, 0f);
                hit.raycastTarget = true;
            }

            var background = NewRect("Background", rect);
            background.anchorMin = new Vector2(0f, 0.5f);
            background.anchorMax = new Vector2(1f, 0.5f);
            background.pivot = new Vector2(0.5f, 0.5f);
            background.offsetMin = new Vector2(0f, -11f);
            background.offsetMax = new Vector2(0f, 11f);
            var backgroundImage = AddImage(background, SkinKeys.SliderTrack, true);
            backgroundImage.raycastTarget = true; // 트랙을 눌러도 값이 움직이게

            var fillArea = NewRect("Fill Area", rect);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.pivot = new Vector2(0.5f, 0.5f);
            fillArea.offsetMin = new Vector2(8f, -8f);
            fillArea.offsetMax = new Vector2(-8f, 8f);
            var fill = NewRect("Fill", fillArea);
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.pivot = new Vector2(0.5f, 0.5f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = new Vector2(10f, 0f);
            AddImage(fill, SkinKeys.SliderFill, true);

            var handleArea = NewRect("Handle Slide Area", rect);
            Stretch(handleArea, 26f, 0f, 26f, 0f);
            var handle = NewRect("Handle", handleArea);
            handle.anchorMin = new Vector2(0f, 0f);
            handle.anchorMax = new Vector2(0f, 1f);
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.sizeDelta = new Vector2(52f, 0f);
            var handleImage = AddImage(handle, SkinKeys.SliderKnob, false);
            handleImage.preserveAspect = true;
            handleImage.raycastTarget = true;

            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.wholeNumbers = true;
            slider.value = 0;
            return slider;
        }

        // ── 요약 줄 프리팹 ──────────────────────────────────────

        static GameObject BuildSummaryBarPrefab()
        {
            var root = NewRect("SummaryBar", null);
            root.sizeDelta = new Vector2(1012f, SummaryHeight);
            AddImage(root, SkinKeys.SummaryBar, true);
            var bar = root.gameObject.AddComponent<SummaryBar>();

            // 왼쪽: 캡션 + (아이콘 + 큰 값)
            var leftArea = NewRect("LeftArea", root); // 튜토리얼 하이라이트용 투명 영역(캡션 + 값 줄)
            TL(leftArea, 24f, 8f, 316f, 124f);
            var leftCaption = Label(root, "LeftCaption", 36f, 14f, 300f, 30f, "", 24, UiColors.Cream, TextAlignmentOptions.MidlineLeft, false);
            var row = NewRect("LeftRow", root);
            TL(row, 36f, 52f, 300f, 70f);
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            var leftIcon = NewRect("Icon", row);
            AddImage(leftIcon, SkinKeys.IconGold, false).preserveAspect = true;
            var iconLayout = leftIcon.gameObject.AddComponent<LayoutElement>();
            iconLayout.preferredWidth = 52f;
            iconLayout.preferredHeight = 52f;
            var leftValueRect = NewRect("Value", row);
            var leftValue = AddText(leftValueRect, "", 44, UiColors.Bright, TextAlignmentOptions.MidlineLeft, true);

            var divider = NewRect("Divider", root);
            TL(divider, 344f, 34f, 3f, 72f);
            var dividerImage = divider.gameObject.AddComponent<Image>();
            dividerImage.color = LineColor;
            dividerImage.raycastTarget = false;

            // 가운데: 아이콘 + 캡션 + 값 + 게이지
            var middle = NewRect("MiddleGroup", root);
            TL(middle, 360f, 8f, 322f, 124f);
            var middleIconRect = NewRect("Icon", middle);
            TL(middleIconRect, 0f, 30f, 62f, 66f);
            AddImage(middleIconRect, SkinKeys.IconTopbarWarehouse, false).preserveAspect = true;
            var middleCaption = Label(middle, "Caption", 74f, 14f, 248f, 32f, "", 22, UiColors.Cream, TextAlignmentOptions.MidlineLeft, false);
            var middleValue = Label(middle, "Value", 74f, 46f, 248f, 32f, "", 26, UiColors.Bright, TextAlignmentOptions.MidlineLeft, true);
            var gauge = NewRect("Gauge", middle);
            TL(gauge, 74f, 86f, 240f, 22f);
            var track = NewRect("Track", gauge);
            Stretch(track);
            AddImage(track, SkinKeys.GaugeTrack, true);
            var fillRect = NewRect("Fill", track);
            Stretch(fillRect, 3f, 3f, 3f, 3f);
            var fillImage = AddImage(fillRect, SkinKeys.GaugeFillYellow, false);
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = 0;
            fillImage.fillAmount = 0.5f;

            // 오른쪽: CTA
            var cta = NewRect("Cta", root);
            TR(cta, 20f, 22f, 300f, 96f);
            var ctaGroup = cta.gameObject.AddComponent<CanvasGroup>();
            var ctaImage = AddImage(cta, SkinKeys.CtaGreen, true);
            ctaImage.raycastTarget = true;
            var ctaButton = cta.gameObject.AddComponent<Button>();
            ctaButton.targetGraphic = ctaImage;
            var ctaLabelRect = NewRect("Label", cta);
            Stretch(ctaLabelRect, 24f, 8f, 24f, 8f);
            var ctaLabel = AddText(ctaLabelRect, "확정 →", 36, UiColors.Bright, TextAlignmentOptions.Midline, true);

            Refs(bar,
                ("leftArea", leftArea), ("leftCaption", leftCaption), ("leftIcon", leftIcon.gameObject), ("leftValue", leftValue),
                ("middleGroup", middle.gameObject), ("middleIcon", middleIconRect.GetComponent<SkinImage>()),
                ("middleCaption", middleCaption), ("middleValue", middleValue),
                ("gaugeGroup", gauge.gameObject), ("gaugeFill", fillImage), ("gaugeFillSkin", fillRect.GetComponent<SkinImage>()),
                ("ctaButton", ctaButton), ("ctaLabel", ctaLabel), ("ctaGroup", ctaGroup));

            return SaveWidgetPrefab(root.gameObject, "SummaryBar");
        }

        // ── 확인 창 ─────────────────────────────────────────────

        static void BuildConfirmPopup(RectTransform parent)
        {
            var root = NewRect("ConfirmPopup", parent);
            Stretch(root);
            var popup = root.gameObject.AddComponent<ConfirmPopup>();

            var modal = NewRect("Modal", root);
            Stretch(modal);

            var dim = NewRect("Dim", modal);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.6f);
            dimImage.raycastTarget = true; // 뒤쪽 UI를 막는다

            var frame = NewRect("Frame", modal);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.58f); // 화면 높이 58% 지점(살짝 위)
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(900f, 560f); // 높이는 ConfirmPopup이 본문에 맞춰 정한다(최소~최대)
            var frameImage = AddImage(frame, SkinKeys.PopupFrame, true);
            frameImage.raycastTarget = true;

            var plate = NewRect("TitlePlate", frame);
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 0.5f);
            plate.anchoredPosition = new Vector2(0f, -30f);
            plate.sizeDelta = new Vector2(560f, 100f);
            AddImage(plate, SkinKeys.PopupTitle, true);
            var titleRect = NewRect("Title", plate);
            Stretch(titleRect, 96f, 8f, 96f, 8f);
            var titleText = AddText(titleRect, "확인", 44, UiColors.Bright, TextAlignmentOptions.Midline, true);
            titleText.enableAutoSizing = true;
            titleText.fontSizeMax = 44f;
            titleText.fontSizeMin = 26f;

            // 본문(스크롤)
            var content = BuildScroll(frame, "BodyScroll", 56f, 190f, 56f, 110f, out var scroll);
            var bodyText = AddText(content, "", 32, UiColors.Cream, TextAlignmentOptions.TopLeft, false);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.richText = true;
            bodyText.lineSpacing = 8f;
            bodyText.margin = new Vector4(0f, 8f, 0f, 8f);
            var bodyFitter = content.gameObject.AddComponent<ContentSizeFitter>();
            bodyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 버튼
            var cancelRect = NewRect("CancelButton", frame);
            cancelRect.anchorMin = cancelRect.anchorMax = new Vector2(0.5f, 0f);
            cancelRect.pivot = new Vector2(0.5f, 0f); // 가로 위치는 ConfirmPopup.PlaceButtons가 정한다
            cancelRect.anchoredPosition = new Vector2(-202f, 46f);
            cancelRect.sizeDelta = new Vector2(320f, 110f);
            var cancelImage = AddImage(cancelRect, SkinKeys.BtnGray, true);
            cancelImage.raycastTarget = true;
            var cancelButton = cancelRect.gameObject.AddComponent<Button>();
            cancelButton.targetGraphic = cancelImage;
            var cancelLabelRect = NewRect("Label", cancelRect);
            Stretch(cancelLabelRect, 10f, 6f, 10f, 6f);
            var cancelLabel = AddText(cancelLabelRect, "취소", 38, UiColors.Bright, TextAlignmentOptions.Midline, true);
            cancelLabel.enableAutoSizing = true; // "모인 만큼 받는다" 같은 긴 선택지도 버튼에 들어가게
            cancelLabel.fontSizeMin = 24f;
            cancelLabel.fontSizeMax = 38f;

            var confirmRect = NewRect("ConfirmButton", frame);
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(0.5f, 0f);
            confirmRect.pivot = new Vector2(0.5f, 0f);
            confirmRect.anchoredPosition = new Vector2(172f, 46f);
            confirmRect.sizeDelta = new Vector2(380f, 110f);
            var confirmImage = AddImage(confirmRect, SkinKeys.CtaGreen, true);
            confirmImage.raycastTarget = true;
            var confirmButton = confirmRect.gameObject.AddComponent<Button>();
            confirmButton.targetGraphic = confirmImage;
            AddSoundHook(confirmRect.gameObject, UiSoundKind.None); // 소리는 ConfirmPopup이 직접 낸다(영업 개시는 문 소리).
            var confirmLabelRect = NewRect("Label", confirmRect);
            Stretch(confirmLabelRect, 30f, 8f, 30f, 8f);
            var confirmLabel = AddText(confirmLabelRect, "확인", 40, UiColors.Bright, TextAlignmentOptions.Midline, true);
            confirmLabel.enableAutoSizing = true;
            confirmLabel.fontSizeMin = 24f;
            confirmLabel.fontSizeMax = 40f;

            // 도움말 [?]: 틀 오른쪽 위 안쪽 모서리(제목판 오른쪽). 기본 꺼짐 — ConfirmPopup.SetHelp가 켠다.
            var confirmHelp = AddHelpButton(frame, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), null);

            Refs(popup,
                ("helpButton", confirmHelp),
                ("modal", modal.gameObject), ("frame", frame), ("titleText", titleText), ("bodyText", bodyText), ("bodyScroll", scroll),
                ("confirmButton", confirmButton), ("confirmLabel", confirmLabel), ("cancelButton", cancelButton), ("cancelLabel", cancelLabel));

            SaveWidgetPrefab(root.gameObject, "ConfirmPopup", keepInScene: true);
            modal.gameObject.SetActive(false);
        }

        // ── 창고 탭 ─────────────────────────────────────────────

        static GameObject BuildWarehouseTab(RectTransform tabHost, GameObject summaryPrefab)
        {
            var tab = NewRect("WarehouseTab", tabHost);
            Stretch(tab);
            var component = tab.gameObject.AddComponent<WarehouseTab>();

            // 현황 상자
            // 세로 배치: 현황 상자 → (초과 안내) → (손상 안내) → 표. 안내가 꺼지면 표가 올라온다.
            // 아래 SummaryHeight + 10은 요약 줄 자리. 내용이 남는 높이를 넘으면 스크롤된다.
            var stack = BuildScroll(tab, "Scroll", 0f, SummaryHeight + 10f, 0f, 0f, out _);
            stack.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var vlg = stack.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var box = NewRect("StatusBox", stack);
            box.gameObject.AddComponent<LayoutElement>().preferredHeight = 130f;
            AddImage(box, SkinKeys.InfoboxFrame, true);
            var icon = NewRect("Icon", box);
            TL(icon, 34f, 26f, 60f, 64f);
            AddImage(icon, SkinKeys.IconTopbarWarehouse, false).preserveAspect = true;
            Label(box, "Title", 112f, 28f, 400f, 44f, "창고 현황", 32, UiColors.Bright, TextAlignmentOptions.MidlineLeft, true);
            // 사용량 글자와 게이지는 상자 폭을 따라간다(가로 늘림 앵커, 위쪽 기준). 오른쪽 안쪽 여백 48.
            var usage = Label(box, "Usage", 600f, 28f, 380f, 44f, "0 / 0", 32, UiColors.Bright, TextAlignmentOptions.MidlineRight, false);
            usage.rectTransform.anchorMin = new Vector2(0f, 1f);
            usage.rectTransform.anchorMax = new Vector2(1f, 1f);
            usage.rectTransform.pivot = new Vector2(1f, 1f);
            usage.rectTransform.offsetMin = new Vector2(600f, -72f);
            usage.rectTransform.offsetMax = new Vector2(-48f, -28f);
            var gauge = NewRect("Gauge", box);
            gauge.anchorMin = new Vector2(0f, 1f);
            gauge.anchorMax = new Vector2(1f, 1f);
            gauge.pivot = new Vector2(0.5f, 1f);
            gauge.offsetMin = new Vector2(112f, -102f);
            gauge.offsetMax = new Vector2(-48f, -78f);
            var track = NewRect("Track", gauge);
            Stretch(track);
            AddImage(track, SkinKeys.GaugeTrack, true);
            var fill = NewRect("Fill", track);
            Stretch(fill, 3f, 3f, 3f, 3f);
            var fillImage = AddImage(fill, SkinKeys.GaugeFillYellow, false);
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = 0;

            // 창고 수리 버튼(손상됐을 때만 보임): 현황 상자 바로 아래
            var repairRect = NewRect("RepairButton", stack);
            repairRect.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;
            var repairImage = AddImage(repairRect, SkinKeys.BtnOrange, true);
            repairImage.raycastTarget = true;
            var repairButton = repairRect.gameObject.AddComponent<Button>();
            repairButton.targetGraphic = repairImage;
            var repairLabelRect = NewRect("Label", repairRect);
            Stretch(repairLabelRect, 20f, 6f, 20f, 6f);
            var repairLabel = AddText(repairLabelRect, "창고 수리", 34, UiColors.Bright, TextAlignmentOptions.Midline, true);
            repairRect.gameObject.SetActive(false);

            // 고양이 칸: 멀쩡할 때 수리 버튼 자리를 대신 채운다(같은 높이 84, 오른쪽 정렬). 프레임 순환은 SkinFrameLoop가 한다.
            var catSlot = NewRect("RepairCat", stack);
            catSlot.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;
            var catImageRect = NewRect("Image", catSlot);
            catImageRect.anchorMin = catImageRect.anchorMax = new Vector2(1f, 0.5f);
            catImageRect.pivot = new Vector2(1f, 0.5f);
            catImageRect.anchoredPosition = new Vector2(-24f, 0f);
            catImageRect.sizeDelta = new Vector2(84f, 84f);
            var catImage = AddImage(catImageRect, SkinKeys.IllustWarehouseCat[0], false);
            catImage.preserveAspect = true;
            catImage.raycastTarget = false;
            var catLoop = catImageRect.gameObject.AddComponent<SkinFrameLoop>();

            var overflow = NoticeLine(stack, "OverflowText", true);
            overflow.GetComponent<LayoutElement>().preferredHeight = 56f;
            var cleanupRect = NewRect("CleanupButton", overflow.rectTransform);
            cleanupRect.anchorMin = cleanupRect.anchorMax = new Vector2(1f, 0.5f);
            cleanupRect.pivot = new Vector2(1f, 0.5f);
            cleanupRect.anchoredPosition = new Vector2(-8f, 0f);
            cleanupRect.sizeDelta = new Vector2(170f, 52f);
            var cleanupImage = AddImage(cleanupRect, SkinKeys.BtnBlank, true);
            cleanupImage.raycastTarget = true;
            var cleanupButton = cleanupRect.gameObject.AddComponent<Button>();
            cleanupButton.targetGraphic = cleanupImage;
            var cleanupLabel = NewRect("Label", cleanupRect);
            Stretch(cleanupLabel, 4f, 2f, 4f, 2f);
            AddText(cleanupLabel, "정리하기", 26, UiColors.Bright, TextAlignmentOptions.Midline, true);
            var damaged = NoticeLine(stack, "DamagedText", false);
            overflow.gameObject.SetActive(false);
            damaged.gameObject.SetActive(false);

            // 표
            var table = NewRect("Table", stack);
            table.gameObject.AddComponent<LayoutElement>().preferredHeight = 720f;
            AddImage(table, SkinKeys.TableFrame, true);

            // 열: 아이템 | 전체 | 창고 | 매대 | 공방 | 평단가 | 비고  (안쪽 폭 920 = 1012 − 46×2)
            float[] edges = { 0f, 0.30f, 0.40f, 0.50f, 0.60f, 0.70f, 0.85f, 1f };
            string[] headers = { "아이템", "전체", "창고", "매대", "공방", "평단가(G)", "비고" };
            var inner = NewRect("Inner", table);
            Stretch(inner, 46f, 40f, 46f, 40f);

            var header = NewRect("Header", inner);
            TL(header, 0f, 0f, 920f, 64f);
            for (int c = 0; c < 7; c++)
            {
                var cell = NewRect("H" + c, header);
                Anchor(cell, edges[c], 0f, edges[c + 1], 1f);
                AddText(cell, headers[c], 24, UiColors.Cream, TextAlignmentOptions.Midline, false);
            }
            AddLine(inner, "HeaderLine", 0f, 64f, 920f, 2f);

            int materialRows = ShopCatalog.TradeMaterials.Count;
            int totalRows = materialRows + ItemIds.Products.Length;
            var rows = new WarehouseTab.Row[totalRows];
            string[] noteLabels = { "원재료", "제품" };
            float y = 70f;
            for (int i = 0; i < totalRows; i++)
            {
                if (i == materialRows)
                {
                    AddLine(inner, "GroupSeparator", 0f, y + 2f, 920f, 3f).color = new Color(1f, 0.78f, 0.4f, 0.55f);
                    y += 8f;
                }
                var rowRect = NewRect("Row_" + i, inner);
                TL(rowRect, 0f, y, 920f, 62f);
                var iconRect = NewRect("Icon", rowRect);
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.anchoredPosition = new Vector2(16f, 0f);
                iconRect.sizeDelta = new Vector2(44f, 44f);
                AddImage(iconRect, SkinKeys.Icon(ItemId.IronOre), false).preserveAspect = true;

                var name = RowCell(rowRect, "Name", edges[0], edges[1], 26, UiColors.Bright, TextAlignmentOptions.MidlineLeft, 70f);
                var total = RowCell(rowRect, "Total", edges[1], edges[2], 26, UiColors.Bright, TextAlignmentOptions.Midline, 0f);
                var wh = RowCell(rowRect, "Warehouse", edges[2], edges[3], 26, UiColors.Bright, TextAlignmentOptions.Midline, 0f);
                var counter = RowCell(rowRect, "Counter", edges[3], edges[4], 26, UiColors.Bright, TextAlignmentOptions.Midline, 0f);
                var workshop = RowCell(rowRect, "Workshop", edges[4], edges[5], 26, UiColors.Bright, TextAlignmentOptions.Midline, 0f);
                var average = RowCell(rowRect, "Average", edges[5], edges[6], 26, Gold, TextAlignmentOptions.Midline, 0f);
                var note = RowCell(rowRect, "Note", edges[6], edges[7], 24, UiColors.Cream, TextAlignmentOptions.Midline, 0f);

                y += 62f;
                // 직렬화 배선은 아래에서 한꺼번에
                rowRefs[i] = (iconRect.GetComponent<SkinImage>(), name, total, wh, counter, workshop, average, note);
            }

            Refs(component,
                ("usageText", usage), ("gaugeFill", fillImage), ("gaugeFillSkin", fill.GetComponent<SkinImage>()),
                ("overflowText", overflow), ("damagedText", damaged), ("cleanupButton", cleanupButton),
                ("repairButton", repairButton), ("repairLabel", repairLabel), ("tableRect", table),
                ("repairCat", catSlot.gameObject), ("repairCatLoop", catLoop));
            var summaryObject = AddSummaryBar(tab, summaryPrefab);
            SetRef(component, "summary", summaryObject.GetComponent<SummaryBar>());
            SetArraySize(component, "rows", totalRows);
            for (int i = 0; i < totalRows; i++)
            {
                var r = rowRefs[i];
                string p = $"rows.Array.data[{i}].";
                SetRef(component, p + "icon", r.icon);
                SetRef(component, p + "itemName", r.name);
                SetRef(component, p + "total", r.total);
                SetRef(component, p + "warehouse", r.warehouse);
                SetRef(component, p + "counter", r.counter);
                SetRef(component, p + "workshop", r.workshop);
                SetRef(component, p + "averageCost", r.average);
                SetRef(component, p + "note", r.note);
            }
            return tab.gameObject;
        }

        static TMP_Text NoticeLine(RectTransform parent, string name, bool bold)
        {
            var rect = NewRect(name, parent);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            var text = AddText(rect, "", 26, Warn, TextAlignmentOptions.MidlineLeft, bold);
            text.margin = new Vector4(30f, 0f, 0f, 0f);
            return text;
        }

        static readonly (SkinImage icon, TMP_Text name, TMP_Text total, TMP_Text warehouse, TMP_Text counter, TMP_Text workshop, TMP_Text average, TMP_Text note)[] rowRefs =
            new (SkinImage, TMP_Text, TMP_Text, TMP_Text, TMP_Text, TMP_Text, TMP_Text, TMP_Text)[16];

        static TMP_Text RowCell(RectTransform row, string name, float x0, float x1, float size, Color color, TextAlignmentOptions align, float leftInset)
        {
            var cell = NewRect(name, row);
            Anchor(cell, x0, 0f, x1, 1f);
            cell.offsetMin = new Vector2(leftInset, 0f);
            return AddText(cell, "", size, color, align, false);
        }

        static Image AddLine(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rect = NewRect(name, parent);
            TL(rect, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = LineColor;
            image.raycastTarget = false;
            return image;
        }

        // ── 정보 탭 ─────────────────────────────────────────────

        static GameObject BuildInfoTab(RectTransform tabHost, GameObject dayBannerPrefab, GameObject rumourCardPrefab, GameObject contractCardPrefab)
        {
            var tab = NewRect("InfoTab", tabHost);
            Stretch(tab);
            var component = tab.gameObject.AddComponent<InfoTab>();

            // 하위 탭 바(시세 | 게시판 | 계약). 계약 버튼을 해금 전에 끄면 나머지 둘이 폭을 채운다.
            string[] labels = { "오늘의 시세", "길드 게시판", "계약" };
            var buttons = new Button[3];
            var images = new SkinImage[3];
            var texts = new TMP_Text[3];
            var bar = NewRect("SubTabBar", tab);
            // 패널 틀 안쪽으로 들인다(좌우 SubTabInsetX, 위 SubTabInsetTop): 탭 3개가 틀의 나무 테두리·모서리 장식을 넘지 않게.
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.offsetMin = new Vector2(SubTabInsetX, -SubTabInsetTop - 62f);
            bar.offsetMax = new Vector2(-SubTabInsetX, -SubTabInsetTop);
            var barLayout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            barLayout.spacing = SubTabSpacing;
            barLayout.childControlWidth = true;
            barLayout.childControlHeight = true;
            barLayout.childForceExpandWidth = true;
            barLayout.childForceExpandHeight = true;
            for (int i = 0; i < 3; i++)
            {
                var rect = NewRect("SubTab_" + i, bar);
                var flex = rect.gameObject.AddComponent<LayoutElement>();
                flex.flexibleWidth = 1f;
                flex.preferredWidth = 0f;
                var image = AddImage(rect, SkinKeys.Subtab, true);
                image.raycastTarget = true;
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                AddSoundHook(rect.gameObject, UiSoundKind.Switch);
                var labelRect = NewRect("Label", rect);
                Stretch(labelRect, 8f, 4f, 8f, 4f);
                var text = AddText(labelRect, labels[i], 24, UiColors.Cream, TextAlignmentOptions.Midline, true);
                buttons[i] = button;
                images[i] = rect.GetComponent<SkinImage>();
                texts[i] = text;
            }
            buttons[2].gameObject.SetActive(false); // 선물 거래 해금 전에는 숨긴다(InfoTab.Refresh가 켠다).

            var area = NewRect("Panels", tab);
            Stretch(area, 0f, 0f, 0f, SubTabInsetTop + 62f + 10f);

            var quote = BuildQuotePanel(area);
            var board = BuildBoardPanel(area, dayBannerPrefab, rumourCardPrefab);
            var contract = BuildContractPanel(area, contractCardPrefab);

            SetObjectArray(component, "subTabButtons", buttons);
            SetObjectArray(component, "subTabImages", images);
            SetObjectArray(component, "subTabLabels", texts);
            SetObjectArray(component, "panels", new UnityEngine.Object[] { quote, board, contract });
            return tab.gameObject;
        }

        static QuotePanel BuildQuotePanel(RectTransform parent)
        {
            var root = NewRect("QuotePanel", parent);
            Stretch(root);
            var panel = root.gameObject.AddComponent<QuotePanel>();

            var plate = NewRect("TitlePlate", root);
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 1f);
            plate.anchoredPosition = new Vector2(0f, -2f);
            plate.sizeDelta = new Vector2(460f, 84f);
            AddImage(plate, SkinKeys.TitlePlate, true);
            var plateLabel = NewRect("Label", plate);
            Stretch(plateLabel, 50f, 6f, 50f, 6f);
            AddText(plateLabel, "오늘의 시세", 36, UiColors.Bright, TextAlignmentOptions.Midline, true);

            var table = NewRect("Table", root);
            // 행 9줄(재료 5 + 완제품 4). 열 위치가 절대값인 표라 폭은 고정하되, 넓은 화면에서는 가운데에 둔다.
            table.anchorMin = table.anchorMax = new Vector2(0.5f, 1f);
            table.pivot = new Vector2(0.5f, 1f);
            table.anchoredPosition = new Vector2(0f, -100f);
            table.sizeDelta = new Vector2(1012f, 616f + 54f);
            AddImage(table, SkinKeys.TableFrame, true);
            var inner = NewRect("Inner", table);
            Stretch(inner, 40f, 36f, 40f, 36f); // 안쪽 폭 932

            var prev1Headers = new TMP_Text[2];
            var prev2Headers = new TMP_Text[2];
            var rowList = new (SkinImage icon, TMP_Text name, TMP_Text price, SkinImage arrow, TMP_Text delta, TMP_Text p1, TMP_Text p2)[QuotePanel.RowCount];

            float y = 0f;
            for (int section = 0; section < 2; section++)
            {
                bool material = section == 0;
                var headerRow = NewRect(material ? "MaterialHeader" : "ProductHeader", inner);
                TL(headerRow, 0f, y, 932f, 58f);
                var tag = NewRect("Tag", headerRow);
                TL(tag, 0f, 2f, 330f, 54f);
                AddImage(tag, material ? SkinKeys.SectionHeaderGreen : SkinKeys.SectionHeaderBlue, true);
                var tagLabel = NewRect("Label", tag);
                Stretch(tagLabel, 36f, 4f, 30f, 4f);
                AddText(tagLabel, material ? "매입가 (원재료)" : "판매가 (가공품)", 26, UiColors.Bright, TextAlignmentOptions.MidlineLeft, true);
                Label(headerRow, "PriceHeader", 340f, 0f, 160f, 58f, "현재가", 24, UiColors.Cream, TextAlignmentOptions.Midline, false);
                Label(headerRow, "DeltaHeader", 520f, 0f, 170f, 58f, "변동", 24, UiColors.Cream, TextAlignmentOptions.Midline, false);
                prev1Headers[section] = Label(headerRow, "Prev1Header", 696f, 0f, 112f, 58f, "D-1", 24, UiColors.Cream, TextAlignmentOptions.Midline, false);
                prev2Headers[section] = Label(headerRow, "Prev2Header", 812f, 0f, 112f, 58f, "D-2", 24, UiColors.Cream, TextAlignmentOptions.Midline, false);
                y += 58f;

                int sectionRows = material ? QuotePanel.QuotedMaterials.Count : ItemIds.Products.Length;
                for (int i = 0; i < sectionRows; i++)
                {
                    int index = material ? i : QuotePanel.QuotedMaterials.Count + i;
                    var row = NewRect("Row_" + index, inner);
                    TL(row, 0f, y, 932f, 54f);
                    if (i > 0) AddLine(row, "Line", 10f, 0f, 912f, 2f);

                    var iconRect = NewRect("Icon", row);
                    TL(iconRect, 24f, 5f, 44f, 44f);
                    AddImage(iconRect, SkinKeys.Icon(ItemId.IronOre), false).preserveAspect = true;
                    var name = Label(row, "Name", 84f, 0f, 240f, 54f, "", 26, UiColors.Bright, TextAlignmentOptions.MidlineLeft, false);
                    var price = Label(row, "Price", 340f, 0f, 160f, 54f, "", 28, Gold, TextAlignmentOptions.Midline, true);
                    var arrowRect = NewRect("Arrow", row);
                    TL(arrowRect, 540f, 14f, 28f, 26f);
                    AddImage(arrowRect, SkinKeys.ArrowUp, false).preserveAspect = true;
                    var delta = Label(row, "Delta", 576f, 0f, 120f, 54f, "", 26, UiColors.Rise, TextAlignmentOptions.MidlineLeft, true);
                    var p1 = Label(row, "Prev1", 696f, 0f, 112f, 54f, "", 24, UiColors.Cream, TextAlignmentOptions.Midline, false);
                    var p2 = Label(row, "Prev2", 812f, 0f, 112f, 54f, "", 24, UiColors.Cream, TextAlignmentOptions.Midline, false);
                    rowList[index] = (iconRect.GetComponent<SkinImage>(), name, price, arrowRect.GetComponent<SkinImage>(), delta, p1, p2);
                    y += 54f;
                }
                y += 16f;
            }

            SetRef(panel, "tableRect", table);
            SetObjectArray(panel, "previous1Headers", prev1Headers);
            SetObjectArray(panel, "previous2Headers", prev2Headers);
            SetArraySize(panel, "rows", QuotePanel.RowCount);
            for (int i = 0; i < QuotePanel.RowCount; i++)
            {
                string p = $"rows.Array.data[{i}].";
                SetRef(panel, p + "icon", rowList[i].icon);
                SetRef(panel, p + "itemName", rowList[i].name);
                SetRef(panel, p + "price", rowList[i].price);
                SetRef(panel, p + "arrow", rowList[i].arrow);
                SetRef(panel, p + "delta", rowList[i].delta);
                SetRef(panel, p + "previous1", rowList[i].p1);
                SetRef(panel, p + "previous2", rowList[i].p2);
            }
            return panel;
        }

        static RumourBoardPanel BuildBoardPanel(RectTransform parent, GameObject dayBannerPrefab, GameObject rumourCardPrefab)
        {
            var root = NewRect("RumourBoardPanel", parent);
            Stretch(root);
            var panel = root.gameObject.AddComponent<RumourBoardPanel>();

            var content = BuildScroll(root, "Scroll", 0f, 0f, 0f, 0f, out var scroll); // 오른쪽 여백은 ScrollRect가 스크롤바가 보일 때만 뷰포트를 줄여 만든다
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 스크롤바
            var barRect = NewRect("Scrollbar", root);
            barRect.anchorMin = new Vector2(1f, 0f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(1f, 0.5f);
            barRect.sizeDelta = new Vector2(24f, 0f);
            barRect.anchoredPosition = Vector2.zero;
            var trackImage = AddImage(barRect, SkinKeys.ScrollbarTrack, true);
            trackImage.raycastTarget = true;
            var scrollbar = barRect.gameObject.AddComponent<Scrollbar>();
            var slidingArea = NewRect("Sliding Area", barRect);
            Stretch(slidingArea, 0f, 8f, 0f, 8f);
            var handle = NewRect("Handle", slidingArea);
            Stretch(handle);
            var handleImage = AddImage(handle, SkinKeys.ScrollbarThumb, true);
            handleImage.raycastTarget = true;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            // 내용이 넘칠 때만 스크롤바를 보이고, 그때만 뷰포트를 스크롤바 폭만큼 줄인다.
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.verticalScrollbarSpacing = 10f;

            var emptyRect = NewRect("Empty", root);
            Stretch(emptyRect, 0f, 300f, 0f, 300f);
            var empty = AddText(emptyRect, "아직 소문이 없습니다.", 30, UiColors.Cream, TextAlignmentOptions.Midline, false);

            SetRef(panel, "scroll", scroll);
            SetRef(panel, "content", content);
            SetRef(panel, "dayBannerPrefab", dayBannerPrefab.GetComponent<BoardDayBanner>());
            SetRef(panel, "rumourCardPrefab", rumourCardPrefab.GetComponent<BoardRumourCard>());
            SetRef(panel, "emptyText", empty);
            return panel;
        }

        static GameObject BuildDayBannerPrefab()
        {
            var root = NewRect("DayBanner", null);
            root.sizeDelta = new Vector2(900f, 60f);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = 60f;
            layout.preferredHeight = 60f;
            var component = root.gameObject.AddComponent<BoardDayBanner>();

            var banner = NewRect("Banner", root);
            TL(banner, 0f, 4f, 300f, 54f);
            AddImage(banner, SkinKeys.DayBanner, true);
            var sun = NewRect("Sun", banner);
            sun.anchorMin = sun.anchorMax = new Vector2(0f, 0.5f);
            sun.pivot = new Vector2(0f, 0.5f);
            sun.anchoredPosition = new Vector2(50f, 0f);
            sun.sizeDelta = new Vector2(40f, 40f);
            AddImage(sun, SkinKeys.IconSun, false).preserveAspect = true;
            var labelRect = NewRect("Label", banner);
            Anchor(labelRect, 0.30f, 0f, 0.90f, 1f);
            var label = AddText(labelRect, "DAY 1", 32, UiColors.Bright, TextAlignmentOptions.Midline, true);

            SetRef(component, "label", label);
            return SaveWidgetPrefab(root.gameObject, "DayBanner");
        }

        static GameObject BuildRumourCardPrefab()
        {
            var root = NewRect("RumourCard", null);
            root.sizeDelta = new Vector2(900f, 100f);
            AddImage(root, SkinKeys.RumourCard, true);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = 100f;
            var hlg = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(32, 32, 16, 16);
            hlg.spacing = 24f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            var component = root.gameObject.AddComponent<BoardRumourCard>();

            var iconRect = NewRect("Icon", root);
            AddImage(iconRect, SkinKeys.IconRumourGuild, false).preserveAspect = true;
            var iconLayout = iconRect.gameObject.AddComponent<LayoutElement>();
            iconLayout.preferredWidth = 66f;
            iconLayout.preferredHeight = 58f;
            iconLayout.flexibleWidth = 0f;

            var textRect = NewRect("Text", root);
            var text = AddText(textRect, "", 28, UiColors.Ink, TextAlignmentOptions.MidlineLeft, false);
            text.textWrappingMode = TextWrappingModes.Normal;
            var textLayout = textRect.gameObject.AddComponent<LayoutElement>();
            textLayout.flexibleWidth = 1f;

            SetRef(component, "icon", iconRect.GetComponent<SkinImage>());
            SetRef(component, "text", text);
            return SaveWidgetPrefab(root.gameObject, "RumourCard");
        }

        // ── 배치·배선 도우미 ────────────────────────────────────

        /// <summary>위쪽-왼쪽 기준: 부모의 왼쪽 위에서 (x, y) 아래·오른쪽.</summary>
        static void TL(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>위쪽-오른쪽 기준: 부모의 오른쪽 위에서 (x 안쪽, y 아래).</summary>
        static void TR(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static TextMeshProUGUI Label(RectTransform parent, string name, float x, float y, float w, float h, string text, float size,
            Color color, TextAlignmentOptions align, bool bold)
        {
            var rect = NewRect(name, parent);
            TL(rect, x, y, w, h);
            return AddText(rect, text, size, color, align, bold);
        }

        static void Refs(UnityEngine.Object target, params (string path, UnityEngine.Object value)[] pairs)
        {
            foreach (var (path, value) in pairs) SetRef(target, path, value);
        }

        static void SetArraySize(UnityEngine.Object target, string path, int size)
        {
            var so = new SerializedObject(target);
            var property = Prop(so, path);
            if (property == null) return;
            property.arraySize = size;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>위젯을 프리팹 에셋으로 저장한다. 기본은 씬의 임시 원본을 지우고 에셋을 돌려준다(인스턴스는 호출자가 만든다).</summary>
        static GameObject SaveWidgetPrefab(GameObject root, string name, bool keepInScene = false)
        {
            AddSoundHooks(root);
            string path = $"{PrefabFolder}/{name}.prefab";
            if (keepInScene)
            {
                PrefabUtility.SaveAsPrefabAssetAndConnect(root, path, InteractionMode.AutomatedAction);
                return root;
            }
            var asset = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return asset;
        }
    }
}
