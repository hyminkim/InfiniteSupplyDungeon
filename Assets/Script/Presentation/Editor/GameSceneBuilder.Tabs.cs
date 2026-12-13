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
        const float CompactCardHeight = 190f; // 매입·가공·진열 공용 카드 높이. 매입은 넘치면 스크롤한다.
        const float SummaryHeight = 140f;

        // ── 탭 호스트 ───────────────────────────────────────────

        /// <summary>ShopTab 순서(정보, 거래, 공방, 매대, 창고, 연구소)대로 탭 오브젝트를 만든다.</summary>
        static GameObject[] BuildTabs(RectTransform tabHost)
        {
            var cardPrefab = BuildQuantityCardPrefab("QuantityCard", false);
            var compactCardPrefab = BuildQuantityCardPrefab("QuantityCardCompact", true);
            var summaryPrefab = BuildSummaryBarPrefab();
            var dayBannerPrefab = BuildDayBannerPrefab();
            var contractCardPrefab = BuildContractCardPrefab();
            var rumourCardPrefab = BuildRumourCardPrefab();

            var info = BuildInfoTab(tabHost, dayBannerPrefab, rumourCardPrefab, contractCardPrefab);
            var trade = BuildCardTab<TradeTab>("TradeTab", tabHost, compactCardPrefab, summaryPrefab, ShopCatalog.TradeMaterials.Count, out _, 8f); // 거래 목록도 다른 탭처럼 넘치면 스크롤(축소 맞춤 제거)
            AddFuturesToTradeTab(trade, BuildFuturesCardPrefab());
            var workshop = BuildCardTab<WorkshopTab>("WorkshopTab", tabHost, compactCardPrefab, summaryPrefab, ShopCatalog.CraftMaterials.Count, out _);
            var counter = BuildCardTab<CounterTab>("CounterTab", tabHost, compactCardPrefab, summaryPrefab, ItemIds.Products.Length, out _);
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

            var content = BuildScroll(tab, "Scroll", 0f, SummaryHeight + 10f, 0f, 0f, out _);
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
        static RectTransform BuildScroll(RectTransform parent, string name, float left, float bottom, float right, float top, out ScrollRect scroll, bool indicator = true)
        {
            var root = NewRect(name, parent);
            Stretch(root, left, bottom, right, top);
            scroll = root.gameObject.AddComponent<ScrollRect>();

            var viewport = NewRect("Viewport", root);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            // 카드 바탕 그림은 터치를 받지 않으므로, 빈 곳을 끌거나 휠을 굴려도 스크롤되도록 투명한 터치 면을 깐다.
            var viewportHit = viewport.gameObject.AddComponent<Image>();
            viewportHit.color = new Color(1f, 1f, 1f, 0f);
            viewportHit.raycastTarget = true;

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
            // UI점검 §2.4: 스크롤 목록은 스크롤할 수 있다는 표시(아래 페이드 + 오른쪽 막대)를 항상 붙인다.
            // 호출자가 자기 여백에 맞춰 따로 붙이면 indicator:false.
            if (indicator) AddScrollIndicator(root, scroll, new Vector2(10f, 0f), new Vector2(26f, 0f), DarkFrameFade);
            return content;
        }

        // ── 수량 카드 프리팹 ────────────────────────────────────

        // 글자 크기는 8의 배수, 애매하면 4의 배수로 둔다.
        // 매입·가공·진열은 모두 compact 카드 하나를 쓴다(창고 정리 팝업만 큰 카드).
        static GameObject BuildQuantityCardPrefab(string prefabName, bool compact)
        {
            float h = compact ? CompactCardHeight : CardHeight;
            var root = NewRect(prefabName, null);
            root.sizeDelta = new Vector2(980f, h);
            // 가로형 아이템 카드 아트.
            AddImage(root, SkinKeys.SliderCard, true);
            var layoutElement = root.gameObject.AddComponent<LayoutElement>();
            layoutElement.minHeight = h;
            layoutElement.preferredHeight = h;
            var card = root.gameObject.AddComponent<QuantityCard>();

            // 왼쪽: 아이콘 칸 + 제목
            var slot = NewRect("IconSlot", root);
            if (compact) TL(slot, 22f, 35f, 120f, 120f); else TL(slot, 14f, 24f, 140f, 148f);
            AddImage(slot, SkinKeys.SliderCardSlot, true);
            var tileRect = NewRect("Tile", slot);
            Stretch(tileRect, 8f, 8f, 8f, 8f);
            var tile = AddImage(tileRect, SkinKeys.Tile(ItemId.IronOre), false);
            tile.preserveAspect = true;

            var title = Label(root, "Title", 172f, compact ? 20f : 14f, 400f, compact ? 42f : 46f, "", UiType.SectionTitle, UiType.SectionTitleColor.light, TextAlignmentOptions.MidlineLeft, true);

            // 정보 줄 모드(매입·가공·진열): 라벨 24 / 값 28 굵게
            var infoGroup = NewRect("InfoGroup", root);
            Stretch(infoGroup);
            var info1Label = Label(infoGroup, "Info1Label", 172f, compact ? 60f : 74f, 130f, compact ? 34f : 36f, "시세", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, false);
            var info1Value = Label(infoGroup, "Info1Value", 288f, compact ? 60f : 74f, 104f, compact ? 34f : 36f, "", UiType.Number, UiType.NumberColor.light, TextAlignmentOptions.MidlineRight, true);
            var deltaText = Label(infoGroup, "DeltaText", 404f, compact ? 60f : 74f, 170f, compact ? 34f : 36f, "", UiType.Number, UiColors.Rise, TextAlignmentOptions.MidlineLeft, true);
            var info2Label = Label(infoGroup, "Info2Label", 172f, compact ? 94f : 116f, 130f, compact ? 34f : 36f, "남은 물량", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, false);
            var info2Value = Label(infoGroup, "Info2Value", 288f, compact ? 94f : 116f, 104f, compact ? 34f : 36f, "", UiType.Number, UiType.NumberColor.light, TextAlignmentOptions.MidlineRight, true);

            // 정보 줄 아래 보조 한 줄(24, 가운데 블록 앞까지): 거래 '→ 철검 4,936 G' · 공방 '철광석 2개 → 철검 1개' · 매대 '평단가 320 G'
            var note = Label(infoGroup, "Note", 172f, compact ? 130f : 158f, 396f, 32f, "", UiType.Minor, UiType.MinorColor.light, TextAlignmentOptions.MidlineLeft, false);
            note.gameObject.SetActive(false);

            // 설명 모드: 두 줄 말줄임
            var descRect = NewRect("Description", root);
            if (compact) TL(descRect, 172f, 80f, 232f, 84f); else TL(descRect, 172f, 66f, 232f, 100f);
            var description = AddText(descRect, "", UiType.Minor, UiType.MinorColor.light, TextAlignmentOptions.TopLeft, false);
            description.textWrappingMode = TextWrappingModes.Normal;
            description.overflowMode = TextOverflowModes.Ellipsis;
            AutoSize(description, UiType.Minor, 20);
            description.maxVisibleLines = 3;
            descRect.gameObject.SetActive(false);

            // 가운데(선택): 아이콘 + 두 줄
            var middle = NewRect("MiddleGroup", root);
            Stretch(middle);
            var middleIconRect = NewRect("Icon", middle);
            if (compact) TL(middleIconRect, 404f, 45f, 50f, 52f); else TL(middleIconRect, 404f, 26f, 56f, 60f);
            AddImage(middleIconRect, SkinKeys.IconTopbarWarehouse, false).preserveAspect = true;
            var middleLine1 = Label(middle, "Line1", compact ? 460f : 466f, compact ? 53f : 38f, 116f, compact ? 36f : 40f, "", UiType.Label, UiColors.Ink, TextAlignmentOptions.MidlineLeft, true);
            var middleLine2 = Label(middle, "Line2", 400f, compact ? 109f : 104f, 172f, compact ? 36f : 40f, "", UiType.Minor, UiType.MinorColor.light, TextAlignmentOptions.Midline, false);
            middle.gameObject.SetActive(false);

            // 오른쪽: 수량 조작
            var controls = NewRect("Controls", root);
            if (compact) TR(controls, 18f, 6f, 380f, 190f); else TR(controls, 18f, 8f, 380f, 240f);
            float by = compact ? 36f : 34f, bh = compact ? 52f : 84f;

            var caption = Label(controls, "Caption", 0f, compact ? 4f : 0f, 380f, 30f, "", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, false);

            var zero = BuildBlankButton(controls, "Zero", 0f, by, 50f, bh, "0");
            var minus = BuildRepeatButton(controls, "Minus", SkinKeys.BtnMinus, 56f, by, 56f, bh);

            var valueBox = NewRect("ValueBox", controls);
            TL(valueBox, 118f, by, 110f, bh);
            var valueBoxImage = AddImage(valueBox, SkinKeys.ValueBox, true);
            var valueInput = BuildValueInput(valueBox, valueBoxImage);

            var plus = BuildRepeatButton(controls, "Plus", SkinKeys.BtnPlus, 234f, by, 56f, bh);

            // MAX 글자가 박힌 버튼 그림은 가로로 긴 9-슬라이스라, 84×54 칸에 늘리면 글자가 찌그러진다 → 빈 버튼 + 글자로 만든다.
            var maxButton = BuildBlankButton(controls, "Max", 296f, by, 84f, bh, "MAX");

            var slider = compact ? BuildSlider(controls, 0f, 94f, 380f, 46f, 20f) : BuildSlider(controls, 0f, 126f, 380f, 80f, 34f);

            var footerCaption = Label(controls, "FooterCaption", 0f, compact ? 146f : 208f, 190f, compact ? 34f : 0f, "", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, false);
            var footerValue = Label(controls, "FooterValue", 180f, compact ? 146f : 204f, 200f, compact ? 34f : 8f, "", UiType.Number, UiType.NumberColor.light, TextAlignmentOptions.MidlineRight, true);

            Refs(card,
                ("tile", tileRect.GetComponent<SkinImage>()),
                ("title", title),
                ("infoGroup", infoGroup.gameObject),
                ("info1Label", info1Label), ("info1Value", info1Value),
                ("deltaText", deltaText),
                ("info2Label", info2Label), ("info2Value", info2Value),
                ("note", note), ("description", description),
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
            var text = AddText(textRect, "0", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, true);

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
            AddText(labelRect, label, UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, true);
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

            // 줄 기준(바 위에서): 캡션 줄 y 22~54(중심 38), 값 줄 중심 y 88. 왼쪽·가운데 블록이 같은 두 줄을 쓴다.
            // 틀 스프라이트의 위·아래 테두리(~20)를 피해 내용은 y 20~120 안에 둔다.

            // 왼쪽: 캡션 + (아이콘 + 큰 값)
            // 폭 256 = 아이콘 52 + 간격 10 + "99,999G"(44 굵게 ~194). 폰 바 폭이 1012라 가운데 블록에 폭을 넘긴다.
            var leftArea = NewRect("LeftArea", root); // 튜토리얼 하이라이트용 투명 영역(캡션 + 값 줄)
            TL(leftArea, 24f, 8f, 270f, 124f);
            var leftCaption = Label(root, "LeftCaption", 36f, 22f, 256f, 32f, "", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, false);
            var row = NewRect("LeftRow", root);
            TL(row, 36f, 52f, 256f, 56f); // 값 줄 중심 y 80: 가운데 블록의 값 줄과 같은 높이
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
            var leftValue = AddText(leftValueRect, "", UiType.BigNumber, UiType.BigNumberColor.dark, TextAlignmentOptions.MidlineLeft, true);

            var divider = NewRect("Divider", root);
            TL(divider, 300f, 34f, 3f, 72f);
            var dividerImage = divider.gameObject.AddComponent<Image>();
            dividerImage.color = LineColor;
            dividerImage.raycastTarget = false;

            // 가운데: [아이콘 캡션 ······ 값] 한 줄 + 그 아래 캡션 시작점부터 오른쪽 끝까지 게이지.
            // 구분선 뒤에서 CTA 앞(오른쪽 20 + 300 + 간격 16)까지 늘어나므로 넓은 화면에서 게이지도 길어진다.
            // 폰(바 폭 1012)에서 캡션+값 칸은 ~304: "구매 후 창고" + "120 / 150"이 들어가는 폭이다.
            // 안쪽 좌표는 그룹 위(바 y 8) 기준이다.
            var middle = NewRect("MiddleGroup", root);
            Stretch(middle, 316f, 8f, 336f, 8f);
            // 배치: 아이콘은 두 글자 줄 사이(중심 바 y 77), 캡션 · 값(왼쪽 정렬) · 게이지가 같은 x(64)에서 시작해 세 줄로 쌓인다.
            var middleIconRect = NewRect("Icon", middle);
            TL(middleIconRect, 0f, 43f, 52f, 52f);
            AddImage(middleIconRect, SkinKeys.IconTopbarWarehouse, false).preserveAspect = true;
            var middleCaption = Label(middle, "Caption", 0f, 0f, 0f, 0f, "", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, false);
            InsetRow(middleCaption.rectTransform, 14f, 32f, 64f);
            // 값 없이 캡션만 쓰는 긴 안내("창고 초과분을 먼저 정리하세요")가 칸을 넘을 때만 줄어든다.
            AutoSize(middleCaption, UiType.Label);
            var middleValue = Label(middle, "Value", 0f, 0f, 0f, 0f, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineLeft, true);
            InsetRow(middleValue.rectTransform, 52f, 22f, 64f);
            var gauge = NewRect("Gauge", middle);
            InsetRow(gauge, 85f, 18f, 60f); // 바 y 102~120: 아래 테두리(~125) 안쪽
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

            // 가운데 오른쪽 보조 두 줄(캡션 24 / 값 28): 매대 '예상 이익', 공방 '내일부터 판매'. 평소엔 꺼 둔다.
            var extra = NewRect("Extra", middle);
            extra.anchorMin = new Vector2(1f, 0f);
            extra.anchorMax = new Vector2(1f, 1f);
            extra.pivot = new Vector2(1f, 0.5f);
            extra.anchoredPosition = Vector2.zero;
            extra.sizeDelta = new Vector2(230f, 0f);
            var extraCaption = Label(extra, "Caption", 0f, 0f, 0f, 0f, "", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineRight, false);
            InsetRow(extraCaption.rectTransform, 14f, 32f, 0f);
            var extraValue = Label(extra, "Value", 0f, 0f, 0f, 0f, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineRight, true);
            InsetRow(extraValue.rectTransform, 52f, 26f, 0f);
            extra.gameObject.SetActive(false);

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
            var ctaLabel = AddText(ctaLabelRect, "확정 →", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            Refs(bar,
                ("leftArea", leftArea), ("leftCaption", leftCaption), ("leftIcon", leftIcon.gameObject), ("leftValue", leftValue),
                ("middleGroup", middle.gameObject), ("middleIcon", middleIconRect.GetComponent<SkinImage>()),
                ("middleCaption", middleCaption), ("middleValue", middleValue),
                ("gaugeGroup", gauge.gameObject), ("gaugeFill", fillImage), ("gaugeFillSkin", fillRect.GetComponent<SkinImage>()),
                ("extraGroup", extra.gameObject), ("extraCaption", extraCaption), ("extraValue", extraValue),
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
            dimImage.color = new Color(0f, 0f, 0f, UiColors.PopupDimAlpha);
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
            var titleText = AddText(titleRect, "확인", UiType.PopupTitle, UiType.PopupTitleColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(titleText, UiType.PopupTitle);

            // 본문(스크롤): 위에서 아래로 [본문 글][아이콘 줄 목록][마무리 글]. 내용 높이에 맞춰 늘고 넘치면 스크롤된다.
            var content = BuildScroll(frame, "BodyScroll", 56f, 190f, 56f, 110f, out var scroll);
            var contentVlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            contentVlg.spacing = 8f;
            contentVlg.childAlignment = TextAnchor.UpperLeft;
            contentVlg.childControlWidth = true;
            contentVlg.childControlHeight = true;
            contentVlg.childForceExpandWidth = true;
            contentVlg.childForceExpandHeight = false;
            var bodyFitter = content.gameObject.AddComponent<ContentSizeFitter>();
            bodyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var head = NewRect("Head", content);
            var bodyText = AddText(head, "", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.TopLeft, false);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.richText = true;
            bodyText.lineSpacing = 8f;
            bodyText.margin = new Vector4(0f, 8f, 0f, 8f);

            var linesRoot = NewRect("Lines", content);
            var linesVlg = linesRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            linesVlg.spacing = 8f;
            linesVlg.childAlignment = TextAnchor.UpperLeft;
            linesVlg.childControlWidth = true;
            linesVlg.childControlHeight = true;
            linesVlg.childForceExpandWidth = true;
            linesVlg.childForceExpandHeight = false;

            // 줄 한 개(복제용, 꺼 둔다): [아이콘 64][글자]
            var lineTemplate = NewRect("LineTemplate", linesRoot);
            var lineHlg = lineTemplate.gameObject.AddComponent<HorizontalLayoutGroup>();
            lineHlg.spacing = 16f;
            lineHlg.childAlignment = TextAnchor.MiddleLeft;
            lineHlg.childControlWidth = true;
            lineHlg.childControlHeight = true;
            lineHlg.childForceExpandWidth = false;
            lineHlg.childForceExpandHeight = false;
            lineTemplate.gameObject.AddComponent<LayoutElement>().minHeight = 64f;
            var lineIcon = NewRect("Icon", lineTemplate);
            var lineIconImage = lineIcon.gameObject.AddComponent<Image>();
            lineIconImage.raycastTarget = false;
            lineIconImage.preserveAspect = true;
            lineIcon.gameObject.AddComponent<SkinImage>();
            var lineIconLayout = lineIcon.gameObject.AddComponent<LayoutElement>();
            lineIconLayout.preferredWidth = lineIconLayout.preferredHeight = 64f;
            lineIconLayout.minWidth = lineIconLayout.minHeight = 64f;
            var lineTextRect = NewRect("Text", lineTemplate);
            var lineText = AddText(lineTextRect, "", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.MidlineLeft, false);
            lineText.richText = true;
            lineTextRect.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            lineTemplate.gameObject.SetActive(false);

            var tail = NewRect("Tail", content);
            var tailText = AddText(tail, "", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.TopLeft, false);
            tailText.textWrappingMode = TextWrappingModes.Normal;
            tailText.richText = true;
            tailText.lineSpacing = 8f;
            tailText.margin = new Vector4(0f, 8f, 0f, 8f);

            // 버튼
            var cancelRect = NewRect("CancelButton", frame);
            cancelRect.anchorMin = cancelRect.anchorMax = new Vector2(0.5f, 0f);
            cancelRect.pivot = new Vector2(0.5f, 0f); // 가로 위치는 ConfirmPopup.PlaceButtons가 정한다
            cancelRect.anchoredPosition = new Vector2(202f, 46f);
            cancelRect.sizeDelta = new Vector2(320f, 110f);
            var cancelImage = AddImage(cancelRect, SkinKeys.BtnGray, true);
            cancelImage.raycastTarget = true;
            var cancelButton = cancelRect.gameObject.AddComponent<Button>();
            cancelButton.targetGraphic = cancelImage;
            var cancelLabelRect = NewRect("Label", cancelRect);
            Stretch(cancelLabelRect, 10f, 6f, 10f, 6f);
            var cancelLabel = AddText(cancelLabelRect, "취소", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(cancelLabel, UiType.Button);

            var confirmRect = NewRect("ConfirmButton", frame);
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(0.5f, 0f);
            confirmRect.pivot = new Vector2(0.5f, 0f);
            confirmRect.anchoredPosition = new Vector2(-172f, 46f);
            confirmRect.sizeDelta = new Vector2(380f, 110f);
            var confirmImage = AddImage(confirmRect, SkinKeys.CtaGreen, true);
            confirmImage.raycastTarget = true;
            var confirmButton = confirmRect.gameObject.AddComponent<Button>();
            confirmButton.targetGraphic = confirmImage;
            AddSoundHook(confirmRect.gameObject, UiSoundKind.None); // 소리는 ConfirmPopup이 직접 낸다(영업 개시는 문 소리).
            var confirmLabelRect = NewRect("Label", confirmRect);
            Stretch(confirmLabelRect, 30f, 8f, 30f, 8f);
            var confirmLabel = AddText(confirmLabelRect, "확인", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(confirmLabel, UiType.Button);

            // 도움말 [?]: 틀 오른쪽 위 안쪽 모서리(제목판 오른쪽). 기본 꺼짐 — ConfirmPopup.SetHelp가 켠다.
            var confirmHelp = AddHelpButton(frame, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), null);

            Refs(popup,
                ("helpButton", confirmHelp),
                ("modal", modal.gameObject), ("frame", frame), ("titleText", titleText), ("bodyText", bodyText), ("bodyScroll", scroll),
                ("linesRoot", linesRoot), ("lineTemplate", lineTemplate), ("tailText", tailText),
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

            // 세로 배치: (초과 안내) → (손상 안내) → 표. 안내가 꺼지면 표가 올라온다.
            // 사용량 게이지·수리 버튼은 아래 요약 줄이 맡는다(다른 탭과 같은 자리).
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
            AddText(cleanupLabel, "정리하기", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, true);
            var damaged = NoticeLine(stack, "DamagedText", false);
            overflow.gameObject.SetActive(false);
            damaged.gameObject.SetActive(false);

            // 표
            var table = NewRect("Table", stack);
            table.gameObject.AddComponent<LayoutElement>().preferredHeight = 720f;
            AddImage(table, SkinKeys.TableFrame, true);

            // 열: 아이템 | 전체 | 창고 | 매대 | 공방 | 평단가
            // 숫자 열은 오른쪽에 붙은 고정 폭이고, 아이템 열이 남는 폭을 다 가진다. 화면이 넓어지면(아이패드)
            // 아이템 이름과 [전체] 사이만 벌어진다. 폰(안쪽 폭 ~920)에서는 아이템 열이 ~370이다.
            float[] numWidths = { 120f, 120f, 120f, 120f, 190f }; // 이름 칸을 좁히고(UI-021) 값 칸에 폭을 나눠 줬다(글자는 수치 계층 32 그대로)
            string[] numHeaders = { "전체", "창고", "매대", "공방", "평단가" };
            float numTotal = 0f;
            foreach (var w in numWidths) numTotal += w;
            var inner = NewRect("Inner", table);
            Stretch(inner, 46f, 40f, 46f, 40f);

            var header = NewRect("Header", inner);
            StretchRow(header, 0f, 64f);
            var nameHeader = NewRect("H0", header);
            Anchor(nameHeader, 0f, 0f, 1f, 1f);
            nameHeader.offsetMax = new Vector2(-numTotal, 0f);
            AddText(nameHeader, "아이템", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
            for (int c = 0; c < numWidths.Length; c++)
            {
                var cell = NumCell(header, "H" + (c + 1), numWidths, c);
                AddText(cell, numHeaders[c], UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
            }
            StretchRow(AddLine(inner, "HeaderLine", 0f, 0f, 0f, 0f).rectTransform, 64f, 2f);

            int materialRows = ShopCatalog.TradeMaterials.Count;
            int totalRows = materialRows + ItemIds.Products.Length;
            float y = 70f;
            for (int i = 0; i < totalRows; i++)
            {
                if (i == materialRows)
                {
                    var separator = AddLine(inner, "GroupSeparator", 0f, 0f, 0f, 0f);
                    separator.color = new Color(1f, 0.78f, 0.4f, 0.55f);
                    StretchRow(separator.rectTransform, y + 2f, 3f);
                    y += 8f;
                }
                var rowRect = NewRect("Row_" + i, inner);
                StretchRow(rowRect, y, 62f);
                var iconRect = NewRect("Icon", rowRect);
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.anchoredPosition = new Vector2(16f, 0f);
                iconRect.sizeDelta = new Vector2(44f, 44f);
                AddImage(iconRect, SkinKeys.Icon(ItemId.IronOre), false).preserveAspect = true;

                var name = RowCell(rowRect, "Name", 0f, 1f, UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineLeft, 70f);
                name.rectTransform.offsetMax = new Vector2(-numTotal, 0f);
                var total = AddText(NumCell(rowRect, "Total", numWidths, 0), "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, false);
                var wh = AddText(NumCell(rowRect, "Warehouse", numWidths, 1), "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, false);
                var counter = AddText(NumCell(rowRect, "Counter", numWidths, 2), "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, false);
                var workshop = AddText(NumCell(rowRect, "Workshop", numWidths, 3), "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, false);
                var average = AddText(NumCell(rowRect, "Average", numWidths, 4), "", UiType.Number, Gold, TextAlignmentOptions.Midline, false);

                y += 62f;
                // 직렬화 배선은 아래에서 한꺼번에
                rowRefs[i] = (iconRect.GetComponent<SkinImage>(), name, total, wh, counter, workshop, average);
            }

            Refs(component,
                ("overflowText", overflow), ("damagedText", damaged), ("cleanupButton", cleanupButton),
                ("tableRect", table));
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
            }
            return tab.gameObject;
        }

        static TMP_Text NoticeLine(RectTransform parent, string name, bool bold)
        {
            var rect = NewRect(name, parent);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            var text = AddText(rect, "", UiType.Label, Warn, TextAlignmentOptions.MidlineLeft, bold);
            text.margin = new Vector4(30f, 0f, 0f, 0f);
            return text;
        }

        static readonly (SkinImage icon, TMP_Text name, TMP_Text total, TMP_Text warehouse, TMP_Text counter, TMP_Text workshop, TMP_Text average)[] rowRefs =
            new (SkinImage, TMP_Text, TMP_Text, TMP_Text, TMP_Text, TMP_Text, TMP_Text)[16];

        /// <summary>부모 폭을 따라 늘어나는 가로 줄: 위에서 y 아래, 높이 h.</summary>
        static void StretchRow(RectTransform rt, float y, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(0f, -y - h);
            rt.offsetMax = new Vector2(0f, -y);
        }

        /// <summary><see cref="StretchRow"/>에 왼쪽 여백만 더한 것: 왼쪽 left 안쪽부터 오른쪽 끝까지.</summary>
        static void InsetRow(RectTransform rt, float y, float h, float left)
        {
            StretchRow(rt, y, h);
            rt.offsetMin = new Vector2(left, rt.offsetMin.y);
        }

        /// <summary>오른쪽에 붙은 고정 폭 열 칸. widths의 c번째 열(왼쪽부터), 마지막 열이 오른쪽 끝에 닿는다.</summary>
        static RectTransform NumCell(RectTransform row, string name, float[] widths, int c)
        {
            float right = 0f;
            for (int k = c + 1; k < widths.Length; k++) right += widths[k];
            var cell = NewRect(name, row);
            cell.anchorMin = new Vector2(1f, 0f);
            cell.anchorMax = new Vector2(1f, 1f);
            cell.pivot = new Vector2(1f, 0.5f);
            cell.offsetMin = new Vector2(-right - widths[c], 0f);
            cell.offsetMax = new Vector2(-right, 0f);
            return cell;
        }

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

            // 하위 탭 바(시세 | 소문 | 던전 | 계약). 계약 버튼을 해금 전에 끄면 나머지 둘이 폭을 채운다.
            string[] labels = { "시세", "소문", "던전", "계약" };
            int subTabCount = labels.Length;
            var buttons = new Button[subTabCount];
            var images = new SkinImage[subTabCount];
            var texts = new TMP_Text[subTabCount];
            var bar = NewRect("SubTabBar", tab);
            // 패널 틀 안쪽으로 들인다(좌우 SubTabInsetX, 위 SubTabInsetTop): 탭 3개가 틀의 나무 테두리·모서리 장식을 넘지 않게.
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.offsetMin = new Vector2(SubTabInsetX, -SubTabInsetTop - SubTabHeight);
            bar.offsetMax = new Vector2(-SubTabInsetX, -SubTabInsetTop);
            var barLayout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            barLayout.spacing = SubTabSpacing;
            barLayout.childControlWidth = true;
            barLayout.childControlHeight = true;
            barLayout.childForceExpandWidth = true;
            barLayout.childForceExpandHeight = true;
            for (int i = 0; i < subTabCount; i++)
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
                var text = AddText(labelRect, labels[i], UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, true);
                buttons[i] = button;
                images[i] = rect.GetComponent<SkinImage>();
                texts[i] = text;
            }
            buttons[(int)InfoSubTab.Contract].gameObject.SetActive(false); // 선물 거래 해금 전에는 숨긴다(InfoTab.Refresh가 켠다).

            var area = NewRect("Panels", tab);
            Stretch(area, 0f, 0f, 0f, SubTabInsetTop + SubTabHeight + 10f);

            var quote = BuildQuotePanel(area);
            var board = BuildBoardPanel(area, dayBannerPrefab, rumourCardPrefab);
            var dungeon = BuildDungeonPanel(area, BuildExpeditionLogRowPrefab());
            var contract = BuildContractPanel(area, contractCardPrefab);

            SetObjectArray(component, "subTabButtons", buttons);
            SetObjectArray(component, "subTabImages", images);
            SetObjectArray(component, "subTabLabels", texts);
            SetObjectArray(component, "panels", new UnityEngine.Object[] { quote, board, dungeon, contract });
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
            AddText(plateLabel, "오늘의 시세", UiType.SectionTitle, UiType.SectionTitleColor.dark, TextAlignmentOptions.Midline, true);

            var table = NewRect("Table", root);
            // 행 9줄(재료 5 + 완제품 4). 표는 제목판 아래부터 패널 바닥까지 늘어나고, 행은 남는 높이를 나눠 가진다(UI-016).
            table.anchorMin = new Vector2(0.5f, 0f);
            table.anchorMax = new Vector2(0.5f, 1f);
            table.pivot = new Vector2(0.5f, 1f);
            table.offsetMin = new Vector2(-506f, 6f);
            table.offsetMax = new Vector2(506f, -100f);
            AddImage(table, SkinKeys.TableFrame, true);
            var inner = NewRect("Inner", table);
            Stretch(inner, 40f, 36f, 40f, 36f); // 안쪽 폭 932
            var innerLayout = inner.gameObject.AddComponent<VerticalLayoutGroup>();
            innerLayout.childControlWidth = true;
            innerLayout.childControlHeight = true;
            innerLayout.childForceExpandWidth = true;
            innerLayout.childForceExpandHeight = true;
            innerLayout.spacing = 0f;

            var prev1Headers = new TMP_Text[2];
            var prev2Headers = new TMP_Text[2];
            var rowList = new (SkinImage icon, TMP_Text name, TMP_Text price, TMP_Text delta, TMP_Text p1, TMP_Text p2)[QuotePanel.RowCount];

            // 열(안쪽 폭 932): 아이콘 20~64 · 이름 76~256(좁힘, UI-015) · 시세 256~446 · 변동 446~616 · 1일 전 616~774 · 2일 전 774~932.
            // 글자는 이미 수치 계층(32)이라 더 키우지 않고, 이름 칸에서 줄인 폭을 값 칸에 나눠 줬다.
            for (int section = 0; section < 2; section++)
            {
                bool material = section == 0;
                var headerRow = NewRect(material ? "MaterialHeader" : "ProductHeader", inner);
                var headerLayout = headerRow.gameObject.AddComponent<LayoutElement>();
                headerLayout.minHeight = 58f;
                headerLayout.flexibleHeight = 1.1f;
                var tag = NewRect("Tag", headerRow);
                tag.anchorMin = new Vector2(0f, 0.5f);
                tag.anchorMax = new Vector2(0f, 0.5f);
                tag.pivot = new Vector2(0f, 0.5f);
                tag.anchoredPosition = Vector2.zero;
                tag.sizeDelta = new Vector2(250f, 54f);
                AddImage(tag, material ? SkinKeys.SectionHeaderGreen : SkinKeys.SectionHeaderBlue, true);
                var tagLabel = NewRect("Label", tag);
                Stretch(tagLabel, 30f, 4f, 22f, 4f);
                AddText(tagLabel, material ? "매입가 (원재료)" : "판매가 (가공품)", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, true);
                ColumnLabel(headerRow, "PriceHeader", 256f, 190f, "시세", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
                ColumnLabel(headerRow, "DeltaHeader", 446f, 170f, "변동", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
                prev1Headers[section] = ColumnLabel(headerRow, "Prev1Header", 616f, 158f, "1일 전", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
                prev2Headers[section] = ColumnLabel(headerRow, "Prev2Header", 774f, 158f, "2일 전", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);

                int sectionRows = material ? QuotePanel.QuotedMaterials.Count : ItemIds.Products.Length;
                for (int i = 0; i < sectionRows; i++)
                {
                    int index = material ? i : QuotePanel.QuotedMaterials.Count + i;
                    var row = NewRect("Row_" + index, inner);
                    var rowLayout = row.gameObject.AddComponent<LayoutElement>();
                    rowLayout.minHeight = 54f;
                    rowLayout.flexibleHeight = 1f;
                    if (i > 0)
                    {
                        var line = AddLine(row, "Line", 10f, 0f, 912f, 2f);
                        line.rectTransform.anchorMin = new Vector2(0f, 1f);
                        line.rectTransform.anchorMax = new Vector2(1f, 1f);
                        line.rectTransform.offsetMin = new Vector2(10f, -2f);
                        line.rectTransform.offsetMax = new Vector2(-10f, 0f);
                    }

                    var iconRect = NewRect("Icon", row);
                    iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
                    iconRect.pivot = new Vector2(0f, 0.5f);
                    iconRect.anchoredPosition = new Vector2(20f, 0f);
                    iconRect.sizeDelta = new Vector2(44f, 44f);
                    AddImage(iconRect, SkinKeys.Icon(ItemId.IronOre), false).preserveAspect = true;
                    var name = ColumnLabel(row, "Name", 76f, 180f, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineLeft, false);
                    var price = ColumnLabel(row, "Price", 256f, 190f, "", UiType.Number, Gold, TextAlignmentOptions.Midline, true);
                    var delta = ColumnLabel(row, "Delta", 446f, 170f, "", UiType.Number, UiColors.PriceUp, TextAlignmentOptions.MidlineLeft, true);
                    var p1 = ColumnLabel(row, "Prev1", 616f, 158f, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, false);
                    var p2 = ColumnLabel(row, "Prev2", 774f, 158f, "", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, false);
                    rowList[index] = (iconRect.GetComponent<SkinImage>(), name, price, delta, p1, p2);
                }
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
            vlg.spacing = 14f;
            vlg.padding = new RectOffset(0, 0, 8, 8); // 소문 항목 영역 넓힘(UI-018)
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 스크롤바는 두지 않는다: 손가락으로 끌어 위/아래로 넘긴다(슬라이더 오류 제거).
            // 카드·배너는 raycastTarget이 꺼져 있다 — 끌기는 BuildScroll이 뷰포트에 깐 투명 터치 면이 ScrollRect로 보낸다.

            var emptyRect = NewRect("Empty", root);
            Stretch(emptyRect, 0f, 300f, 0f, 300f);
            var empty = AddText(emptyRect, "아직 소문이 없습니다.", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.Midline, false);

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
            var label = AddText(labelRect, "DAY 1", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.Midline, true);

            SetRef(component, "label", label);
            return SaveWidgetPrefab(root.gameObject, "DayBanner");
        }

        static GameObject BuildRumourCardPrefab()
        {
            var root = NewRect("RumourCard", null);
            root.sizeDelta = new Vector2(900f, 100f);
            AddImage(root, SkinKeys.RumourCard, true);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = 120f;
            var hlg = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(24, 24, 20, 20);
            hlg.spacing = 20f;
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
            var text = AddText(textRect, "", UiType.Body, UiType.BodyColor.light, TextAlignmentOptions.MidlineLeft, false);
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

        /// <summary>표 칸: 왼쪽 x에서 폭 w, 높이는 부모 행 전체(세로 늘임).</summary>
        static TextMeshProUGUI ColumnLabel(RectTransform parent, string name, float x, float w, string text, float size,
            Color color, TextAlignmentOptions align, bool bold)
        {
            var rect = NewRect(name, parent);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = new Vector2(x, 0f);
            rect.offsetMax = new Vector2(x + w, 0f);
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
