using System;
using InfiniteSupplyDungeon.Domain;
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

        const float CardHeight = 195f;
        const float SummaryHeight = 140f;

        // ── 탭 호스트 ───────────────────────────────────────────

        /// <summary>ShopTab 순서(정보, 거래, 공방, 매대, 창고)대로 탭 오브젝트를 만든다.</summary>
        static GameObject[] BuildTabs(RectTransform tabHost)
        {
            var cardPrefab = BuildQuantityCardPrefab();
            var summaryPrefab = BuildSummaryBarPrefab();
            var dayBannerPrefab = BuildDayBannerPrefab();
            var rumourCardPrefab = BuildRumourCardPrefab();

            var info = BuildInfoTab(tabHost, dayBannerPrefab, rumourCardPrefab);
            var trade = BuildCardTab<TradeTab>("TradeTab", tabHost, cardPrefab, summaryPrefab, ItemIds.Materials.Length, out _);
            var workshop = BuildCardTab<WorkshopTab>("WorkshopTab", tabHost, cardPrefab, summaryPrefab, ItemIds.Materials.Length, out _);
            var counter = BuildCardTab<CounterTab>("CounterTab", tabHost, cardPrefab, summaryPrefab, ItemIds.Products.Length, out _);
            var warehouse = BuildWarehouseTab(tabHost, summaryPrefab);

            return new[] { info, trade, workshop, counter, warehouse };
        }

        /// <summary>카드 N장이 든 스크롤 + 아래에 붙는 요약 줄. 탭 컴포넌트의 cards/summary 필드를 배선한다.</summary>
        static GameObject BuildCardTab<T>(string name, RectTransform tabHost, GameObject cardPrefab, GameObject summaryPrefab, int cardCount, out QuantityCard[] cards)
            where T : ShopTabView
        {
            var tab = NewRect(name, tabHost);
            Stretch(tab);
            var component = tab.gameObject.AddComponent<T>();

            var content = BuildScroll(tab, "Scroll", 0f, SummaryHeight + 10f, 0f, 0f, out _);
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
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

        static GameObject BuildQuantityCardPrefab()
        {
            var root = NewRect("QuantityCard", null);
            root.sizeDelta = new Vector2(980f, CardHeight);
            AddImage(root, SkinKeys.CardBg, true);
            var layoutElement = root.gameObject.AddComponent<LayoutElement>();
            layoutElement.minHeight = CardHeight;
            layoutElement.preferredHeight = CardHeight;
            var card = root.gameObject.AddComponent<QuantityCard>();

            // 왼쪽: 아이콘 칸 + 제목
            var slot = NewRect("IconSlot", root);
            TL(slot, 14f, 24f, 140f, 148f);
            AddImage(slot, SkinKeys.IconSlot, true);
            var tileRect = NewRect("Tile", slot);
            Stretch(tileRect, 8f, 8f, 8f, 8f);
            var tile = AddImage(tileRect, SkinKeys.Tile(ItemId.IronOre), false);
            tile.preserveAspect = true;

            var title = Label(root, "Title", 172f, 14f, 360f, 46f, "", 34, UiColors.Ink, TextAlignmentOptions.MidlineLeft, true);

            // 정보 줄 모드(거래)
            var infoGroup = NewRect("InfoGroup", root);
            Stretch(infoGroup);
            var info1Label = Label(infoGroup, "Info1Label", 172f, 74f, 130f, 36f, "시장가", 26, InkSoft, TextAlignmentOptions.MidlineLeft, false);
            var info1Value = Label(infoGroup, "Info1Value", 288f, 74f, 104f, 36f, "", 28, UiColors.Ink, TextAlignmentOptions.MidlineRight, true);
            var arrowRect = NewRect("DeltaArrow", infoGroup);
            TL(arrowRect, 404f, 79f, 28f, 26f);
            AddImage(arrowRect, SkinKeys.ArrowUp, false).preserveAspect = true;
            var deltaText = Label(infoGroup, "DeltaText", 438f, 74f, 100f, 36f, "", 28, UiColors.Rise, TextAlignmentOptions.MidlineLeft, true);
            var info2Label = Label(infoGroup, "Info2Label", 172f, 116f, 130f, 36f, "남은 물량", 26, InkSoft, TextAlignmentOptions.MidlineLeft, false);
            var info2Value = Label(infoGroup, "Info2Value", 288f, 116f, 104f, 36f, "", 28, UiColors.Ink, TextAlignmentOptions.MidlineRight, true);

            // 설명 모드(가공·진열): 두 줄 말줄임
            var descRect = NewRect("Description", root);
            TL(descRect, 172f, 66f, 232f, 100f);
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
            TL(middleIconRect, 404f, 26f, 56f, 60f);
            AddImage(middleIconRect, SkinKeys.IconTopbarWarehouse, false).preserveAspect = true;
            var middleLine1 = Label(middle, "Line1", 466f, 38f, 116f, 40f, "", 22, UiColors.Ink, TextAlignmentOptions.MidlineLeft, true);
            var middleLine2 = Label(middle, "Line2", 400f, 104f, 172f, 40f, "", 20, UiColors.Ink, TextAlignmentOptions.Midline, false);
            middle.gameObject.SetActive(false);

            // 오른쪽: 수량 조작
            var controls = NewRect("Controls", root);
            TR(controls, 18f, 8f, 380f, 180f);

            var caption = Label(controls, "Caption", 0f, 0f, 380f, 30f, "", 24, UiColors.Ink, TextAlignmentOptions.MidlineLeft, false);

            var zero = BuildBlankButton(controls, "Zero", 0f, 32f, 50f, 54f, "0");
            var minus = BuildRepeatButton(controls, "Minus", SkinKeys.BtnMinus, 56f, 32f, 56f, 54f);

            var valueBox = NewRect("ValueBox", controls);
            TL(valueBox, 118f, 32f, 110f, 54f);
            var valueBoxImage = AddImage(valueBox, SkinKeys.ValueBox, true);
            var valueInput = BuildValueInput(valueBox, valueBoxImage);

            var plus = BuildRepeatButton(controls, "Plus", SkinKeys.BtnPlus, 234f, 32f, 56f, 54f);

            var maxRect = NewRect("Max", controls);
            TL(maxRect, 296f, 32f, 84f, 54f);
            var maxImage = AddImage(maxRect, SkinKeys.BtnMax, true);
            maxImage.raycastTarget = true;
            var maxButton = maxRect.gameObject.AddComponent<Button>();
            maxButton.targetGraphic = maxImage;

            var slider = BuildSlider(controls, 0f, 92f, 380f, 36f);

            var footerCaption = Label(controls, "FooterCaption", 0f, 134f, 190f, 38f, "", 22, InkSoft, TextAlignmentOptions.MidlineLeft, false);
            var footerValue = Label(controls, "FooterValue", 180f, 130f, 200f, 44f, "", 30, UiColors.Ink, TextAlignmentOptions.MidlineRight, true);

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

            return SaveWidgetPrefab(root.gameObject, "QuantityCard");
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

        static Slider BuildSlider(RectTransform parent, float x, float y, float w, float h)
        {
            var rect = NewRect("Slider", parent);
            TL(rect, x, y, w, h);
            var slider = rect.gameObject.AddComponent<Slider>();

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
            Stretch(handleArea, 14f, 0f, 14f, 0f);
            var handle = NewRect("Handle", handleArea);
            handle.anchorMin = new Vector2(0f, 0f);
            handle.anchorMax = new Vector2(0f, 1f);
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.sizeDelta = new Vector2(30f, 0f);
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
                ("leftCaption", leftCaption), ("leftIcon", leftIcon.gameObject), ("leftValue", leftValue),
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
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(900f, 800f);
            var frameImage = AddImage(frame, SkinKeys.PopupFrame, true);
            frameImage.raycastTarget = true;

            var plate = NewRect("TitlePlate", frame);
            plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 1f);
            plate.pivot = new Vector2(0.5f, 0.5f);
            plate.anchoredPosition = new Vector2(0f, -30f);
            plate.sizeDelta = new Vector2(560f, 100f);
            AddImage(plate, SkinKeys.PopupTitle, true);
            var titleRect = NewRect("Title", plate);
            Stretch(titleRect, 40f, 8f, 40f, 8f);
            var titleText = AddText(titleRect, "확인", 44, UiColors.Bright, TextAlignmentOptions.Midline, true);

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
            cancelRect.pivot = new Vector2(1f, 0f);
            cancelRect.anchoredPosition = new Vector2(-12f, 46f);
            cancelRect.sizeDelta = new Vector2(320f, 110f);
            var cancelImage = AddImage(cancelRect, SkinKeys.BtnBlank, true);
            cancelImage.raycastTarget = true;
            var cancelButton = cancelRect.gameObject.AddComponent<Button>();
            cancelButton.targetGraphic = cancelImage;
            var cancelLabelRect = NewRect("Label", cancelRect);
            Stretch(cancelLabelRect, 10f, 6f, 10f, 6f);
            AddText(cancelLabelRect, "취소", 38, UiColors.Bright, TextAlignmentOptions.Midline, true);

            var confirmRect = NewRect("ConfirmButton", frame);
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(0.5f, 0f);
            confirmRect.pivot = new Vector2(0f, 0f);
            confirmRect.anchoredPosition = new Vector2(12f, 46f);
            confirmRect.sizeDelta = new Vector2(380f, 110f);
            var confirmImage = AddImage(confirmRect, SkinKeys.CtaGreen, true);
            confirmImage.raycastTarget = true;
            var confirmButton = confirmRect.gameObject.AddComponent<Button>();
            confirmButton.targetGraphic = confirmImage;
            var confirmLabelRect = NewRect("Label", confirmRect);
            Stretch(confirmLabelRect, 30f, 8f, 30f, 8f);
            var confirmLabel = AddText(confirmLabelRect, "확인", 40, UiColors.Bright, TextAlignmentOptions.Midline, true);

            Refs(popup,
                ("modal", modal.gameObject), ("titleText", titleText), ("bodyText", bodyText), ("bodyScroll", scroll),
                ("confirmButton", confirmButton), ("confirmLabel", confirmLabel), ("cancelButton", cancelButton));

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
            var usage = Label(box, "Usage", 600f, 28f, 380f, 44f, "0 / 0", 32, UiColors.Bright, TextAlignmentOptions.MidlineRight, false);
            var gauge = NewRect("Gauge", box);
            TL(gauge, 112f, 78f, 868f, 24f);
            var track = NewRect("Track", gauge);
            Stretch(track);
            AddImage(track, SkinKeys.GaugeTrack, true);
            var fill = NewRect("Fill", track);
            Stretch(fill, 3f, 3f, 3f, 3f);
            var fillImage = AddImage(fill, SkinKeys.GaugeFillYellow, false);
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = 0;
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
            table.gameObject.AddComponent<LayoutElement>().preferredHeight = 650f;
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

            var rows = new WarehouseTab.Row[8];
            string[] noteLabels = { "원재료", "제품" };
            float y = 70f;
            for (int i = 0; i < 8; i++)
            {
                if (i == 4)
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
                ("overflowText", overflow), ("damagedText", damaged), ("cleanupButton", cleanupButton));
            var summaryObject = AddSummaryBar(tab, summaryPrefab);
            SetRef(component, "summary", summaryObject.GetComponent<SummaryBar>());
            SetArraySize(component, "rows", 8);
            for (int i = 0; i < 8; i++)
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
            new (SkinImage, TMP_Text, TMP_Text, TMP_Text, TMP_Text, TMP_Text, TMP_Text, TMP_Text)[8];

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

        static GameObject BuildInfoTab(RectTransform tabHost, GameObject dayBannerPrefab, GameObject rumourCardPrefab)
        {
            var tab = NewRect("InfoTab", tabHost);
            Stretch(tab);
            var component = tab.gameObject.AddComponent<InfoTab>();

            // 하위 탭 바
            string[] labels = { "정보공개", "시장 가격 공시", "길드 게시판", "아침 결과" };
            var buttons = new Button[4];
            var images = new SkinImage[4];
            var texts = new TMP_Text[4];
            float tabWidth = (1012f - 3f * 8f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                var rect = NewRect("SubTab_" + i, tab);
                TL(rect, i * (tabWidth + 8f), 0f, tabWidth, 62f);
                var image = AddImage(rect, SkinKeys.Subtab, true);
                image.raycastTarget = true;
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var labelRect = NewRect("Label", rect);
                Stretch(labelRect, 8f, 4f, 8f, 4f);
                var text = AddText(labelRect, labels[i], 24, UiColors.Cream, TextAlignmentOptions.Midline, true);
                buttons[i] = button;
                images[i] = rect.GetComponent<SkinImage>();
                texts[i] = text;
            }

            var area = NewRect("Panels", tab);
            Stretch(area, 0f, 0f, 0f, 72f);

            var disclosure = BuildDisclosurePanel(area);
            var quote = BuildQuotePanel(area);
            var board = BuildBoardPanel(area, dayBannerPrefab, rumourCardPrefab);
            var morning = BuildMorningPanel(area);

            SetObjectArray(component, "subTabButtons", buttons);
            SetObjectArray(component, "subTabImages", images);
            SetObjectArray(component, "subTabLabels", texts);
            SetObjectArray(component, "panels", new UnityEngine.Object[] { disclosure, quote, board, morning });
            return tab.gameObject;
        }

        static DisclosurePanel BuildDisclosurePanel(RectTransform parent)
        {
            var root = NewRect("DisclosurePanel", parent);
            Stretch(root);
            var panel = root.gameObject.AddComponent<DisclosurePanel>();

            var header = Label(root, "Header", 0f, 4f, 1012f, 40f, "오늘 공개된 정보입니다.", 26, UiColors.Cream, TextAlignmentOptions.Midline, false);

            // 상자 1: 오늘의 예상 수익
            var box1 = NewRect("RevenueBox", root);
            TL(box1, 0f, 56f, 420f, 236f);
            AddImage(box1, SkinKeys.InfoboxFrame, true);
            Label(box1, "Title", 34f, 26f, 352f, 40f, "오늘의 예상 수익", 28, Gold, TextAlignmentOptions.MidlineLeft, true);
            var goldIcon = NewRect("Icon", box1);
            TL(goldIcon, 84f, 96f, 52f, 52f);
            AddImage(goldIcon, SkinKeys.IconGold, false).preserveAspect = true;
            var revenueValue = Label(box1, "Value", 148f, 90f, 250f, 64f, "0G", 44, UiColors.Bright, TextAlignmentOptions.MidlineLeft, true);
            var revenueNote = Label(box1, "Note", 0f, 164f, 420f, 40f, "", 26, UiColors.Cream, TextAlignmentOptions.Midline, false);

            // 상자 2: 주요 상품 현황
            var box2 = NewRect("ProductBox", root);
            TL(box2, 436f, 56f, 576f, 236f);
            AddImage(box2, SkinKeys.InfoboxFrame, true);
            Label(box2, "Title", 34f, 26f, 500f, 40f, "주요 상품 현황", 28, Gold, TextAlignmentOptions.MidlineLeft, true);
            var productRows = new (SkinImage icon, TMP_Text name, TMP_Text count, Image fill)[4];
            for (int i = 0; i < 4; i++)
            {
                float y = 74f + i * 36f;
                var iconRect = NewRect("Icon_" + i, box2);
                TL(iconRect, 34f, y, 32f, 32f);
                AddImage(iconRect, SkinKeys.Icon(ItemIds.Products[i]), false).preserveAspect = true;
                var name = Label(box2, "Name_" + i, 76f, y, 160f, 32f, "", 24, UiColors.Cream, TextAlignmentOptions.MidlineLeft, false);
                var count = Label(box2, "Count_" + i, 236f, y, 110f, 32f, "", 22, UiColors.Bright, TextAlignmentOptions.MidlineRight, false);
                var gauge = NewRect("Gauge_" + i, box2);
                TL(gauge, 358f, y + 8f, 184f, 18f);
                var track = NewRect("Track", gauge);
                Stretch(track);
                AddImage(track, SkinKeys.GaugeTrack, true);
                var fillRect = NewRect("Fill", track);
                Stretch(fillRect, 3f, 3f, 3f, 3f);
                var fill = AddImage(fillRect, SkinKeys.GaugeFillYellow, false);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                productRows[i] = (iconRect.GetComponent<SkinImage>(), name, count, fill);
            }

            // 상자 3: 상인들의 소문
            var box3 = NewRect("RumourBox", root);
            box3.anchorMin = new Vector2(0f, 0f);
            box3.anchorMax = new Vector2(1f, 1f);
            box3.offsetMin = Vector2.zero;
            box3.offsetMax = new Vector2(0f, -304f);
            AddImage(box3, SkinKeys.InfoboxFrame, true);
            Label(box3, "Title", 34f, 26f, 300f, 40f, "상인들의 소문", 28, Gold, TextAlignmentOptions.MidlineLeft, true);
            var pageRect = NewRect("Page", box3);
            TR(pageRect, 150f, 26f, 100f, 40f);
            var pageText = AddText(pageRect, "1 / 1", 26, UiColors.Bright, TextAlignmentOptions.Midline, false);
            var prev = BuildPageButton(box3, "Prev", "<", 92f);
            var next = BuildPageButton(box3, "Next", ">", 30f);

            var rumourRows = new (GameObject root, SkinImage icon, TMP_Text text)[3];
            for (int i = 0; i < 3; i++)
            {
                float y = 84f + i * 94f;
                var row = NewRect("Rumour_" + i, box3);
                TL(row, 0f, y, 1012f, 88f);
                var iconRect = NewRect("Icon", row);
                TL(iconRect, 40f, 14f, 60f, 56f);
                AddImage(iconRect, SkinKeys.IconRumourGuild, false).preserveAspect = true;
                var textRect = NewRect("Text", row);
                TL(textRect, 116f, 4f, 860f, 80f);
                var text = AddText(textRect, "", 26, UiColors.Bright, TextAlignmentOptions.MidlineLeft, false);
                text.textWrappingMode = TextWrappingModes.Normal;
                if (i > 0) AddLine(row, "Line", 34f, -2f, 944f, 2f);
                rumourRows[i] = (row.gameObject, iconRect.GetComponent<SkinImage>(), text);
            }
            var empty = Label(box3, "Empty", 30f, 150f, 950f, 60f, "아직 들려온 소문이 없습니다.", 28, UiColors.Cream, TextAlignmentOptions.Midline, false);

            Refs(panel,
                ("headerText", header), ("revenueValue", revenueValue), ("revenueNote", revenueNote),
                ("pageText", pageText), ("prevButton", prev), ("nextButton", next), ("emptyText", empty));
            SetArraySize(panel, "productRows", 4);
            for (int i = 0; i < 4; i++)
            {
                string p = $"productRows.Array.data[{i}].";
                SetRef(panel, p + "icon", productRows[i].icon);
                SetRef(panel, p + "itemName", productRows[i].name);
                SetRef(panel, p + "count", productRows[i].count);
                SetRef(panel, p + "gaugeFill", productRows[i].fill);
            }
            SetArraySize(panel, "rumourRows", 3);
            for (int i = 0; i < 3; i++)
            {
                string p = $"rumourRows.Array.data[{i}].";
                SetRef(panel, p + "root", rumourRows[i].root);
                SetRef(panel, p + "icon", rumourRows[i].icon);
                SetRef(panel, p + "text", rumourRows[i].text);
            }
            return panel;
        }

        static Button BuildPageButton(RectTransform parent, string name, string glyph, float xFromRight)
        {
            var rect = NewRect(name, parent);
            TR(rect, xFromRight, 24f, 56f, 48f);
            var image = AddImage(rect, SkinKeys.BtnBlank, true);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var labelRect = NewRect("Label", rect);
            Stretch(labelRect);
            AddText(labelRect, glyph, 30, UiColors.Bright, TextAlignmentOptions.Midline, true);
            return button;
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
            AddText(plateLabel, "시장 가격 공시", 36, UiColors.Bright, TextAlignmentOptions.Midline, true);

            var table = NewRect("Table", root);
            TL(table, 0f, 100f, 1012f, 616f);
            AddImage(table, SkinKeys.TableFrame, true);
            var inner = NewRect("Inner", table);
            Stretch(inner, 40f, 36f, 40f, 36f); // 안쪽 폭 932

            var prev1Headers = new TMP_Text[2];
            var prev2Headers = new TMP_Text[2];
            var rowList = new (SkinImage icon, TMP_Text name, TMP_Text price, SkinImage arrow, TMP_Text delta, TMP_Text p1, TMP_Text p2)[8];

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

                for (int i = 0; i < 4; i++)
                {
                    int index = section * 4 + i;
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

            SetObjectArray(panel, "previous1Headers", prev1Headers);
            SetObjectArray(panel, "previous2Headers", prev2Headers);
            SetArraySize(panel, "rows", 8);
            for (int i = 0; i < 8; i++)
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

            var content = BuildScroll(root, "Scroll", 0f, 0f, 34f, 0f, out var scroll);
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
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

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

        // 아침 결과: 임시 화면이라 Unity 기본 UI 모양(내장 스프라이트·기본 색)으로 만든다. SkinImage 규칙에서 제외되는 유일한 곳.
        static MorningResultPanel BuildMorningPanel(RectTransform parent)
        {
            var root = NewRect("MorningResultPanel", parent);
            Stretch(root);
            var panel = root.gameObject.AddComponent<MorningResultPanel>();

            var defaultPanel = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var defaultBackground = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            var dark = new Color(0.2f, 0.2f, 0.2f, 1f);

            var frame = root.gameObject.AddComponent<Image>();
            frame.sprite = defaultPanel;
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = false;

            var title = Label(root, "Title", 40f, 30f, 932f, 60f, "지난 밤 결과", 40, dark, TextAlignmentOptions.MidlineLeft, true);

            var gradeRect = NewRect("Grade", root);
            TL(gradeRect, 40f, 100f, 932f, 50f);
            var grade = AddText(gradeRect, "", 34, dark, TextAlignmentOptions.MidlineLeft, true);

            var bodyBox = NewRect("BodyBox", root);
            TL(bodyBox, 30f, 170f, 952f, 560f);
            var boxImage = bodyBox.gameObject.AddComponent<Image>();
            boxImage.sprite = defaultBackground;
            boxImage.type = Image.Type.Sliced;
            boxImage.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            boxImage.raycastTarget = false;

            var bodyRect = NewRect("Body", bodyBox);
            Stretch(bodyRect, 24f, 20f, 24f, 20f);
            var body = AddText(bodyRect, "", 30, dark, TextAlignmentOptions.TopLeft, false);
            body.textWrappingMode = TextWrappingModes.Normal;

            Refs(panel, ("titleText", title), ("gradeText", grade), ("bodyText", body));
            return panel;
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
