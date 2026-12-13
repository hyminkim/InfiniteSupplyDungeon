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
    /// GameSceneBuilder의 선물 거래 부분: 선물 카드 프리팹, 거래 탭의 현물|선물 탭 바와 선물 패널, 정보 탭의 계약 카드·계약 패널.
    /// 좌표는 여기가 단일 진실이다(위쪽-왼쪽 기준 캔버스 단위).
    /// </summary>
    public static partial class GameSceneBuilder
    {
        const float FuturesCardHeight = 430f; // 칩 영역(166)·여백과 합쳐 iPad 선물 뷰포트(패널 760 - 탭 여백 60 - 바 84 = 616)에 스크롤 없이 들어간다
        const float FuturesChipHeight = 80f;
        static readonly Color SelectedChipDot = new Color32(0xFF, 0xB0, 0x40, 0xFF);
        const float ModeBarHeight = TradeTab.ModeBarHeight;

        // ── 선물 카드 ───────────────────────────────────────────

        static GameObject BuildFuturesCardPrefab()
        {
            var root = NewRect("FuturesCard", null);
            root.sizeDelta = new Vector2(980f, FuturesCardHeight);
            AddImage(root, SkinKeys.CardBg, true);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = FuturesCardHeight;
            layout.preferredHeight = FuturesCardHeight;
            var card = root.gameObject.AddComponent<FuturesCard>();

            // 머리: 아이콘 + 이름 + 계약가
            var slot = NewRect("IconSlot", root);
            TL(slot, 16f, 10f, 100f, 100f);
            AddImage(slot, SkinKeys.IconSlot, true);
            var tileRect = NewRect("Tile", slot);
            Stretch(tileRect, 8f, 8f, 8f, 8f);
            AddImage(tileRect, SkinKeys.Tile(ItemId.IronOre), false).preserveAspect = true;
            var title = Label(root, "Title", 132f, 10f, 820f, 54f, "", UiType.SectionTitle, UiType.SectionTitleColor.light, TextAlignmentOptions.MidlineLeft, true);
            var price = Label(root, "Price", 132f, 62f, 820f, 40f, "", UiType.Minor, UiType.MinorColor.light, TextAlignmentOptions.MidlineLeft, false);

            // 배율 줄
            Label(root, "LeverageCaption", 16f, 114f, 90f, 64f, "배율", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, true);
            var levSlider = BuildSlider(root, 110f, 116f, 430f, 60f);
            var levMinus = BuildRepeatButton(root, "LeverageMinus", SkinKeys.BtnMinus, 556f, 114f, 60f, 64f);
            var levBox = NewRect("LeverageBox", root);
            TL(levBox, 622f, 114f, 128f, 64f);
            var levBoxImage = AddImage(levBox, SkinKeys.ValueBox, true);
            var levInput = BuildValueInput(levBox, levBoxImage);
            levInput.contentType = TMP_InputField.ContentType.DecimalNumber;
            levInput.keyboardType = TouchScreenKeyboardType.DecimalPad;
            levInput.characterLimit = 4;
            levInput.text = "2.0";
            var levPlus = BuildRepeatButton(root, "LeveragePlus", SkinKeys.BtnPlus, 756f, 114f, 60f, 64f);
            Label(root, "LeverageUnit", 824f, 114f, 60f, 64f, "배", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, true);

            // 수량 줄
            Label(root, "QuantityCaption", 16f, 188f, 90f, 64f, "수량", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, true);
            var qtySlider = BuildSlider(root, 110f, 190f, 430f, 60f);
            var qtyMinus = BuildRepeatButton(root, "QuantityMinus", SkinKeys.BtnMinus, 556f, 188f, 60f, 64f);
            var qtyBox = NewRect("QuantityBox", root);
            TL(qtyBox, 622f, 188f, 128f, 64f);
            var qtyBoxImage = AddImage(qtyBox, SkinKeys.ValueBox, true);
            var qtyInput = BuildValueInput(qtyBox, qtyBoxImage);
            var qtyPlus = BuildRepeatButton(root, "QuantityPlus", SkinKeys.BtnPlus, 756f, 188f, 60f, 64f);
            var qtyMax = BuildBlankButton(root, "QuantityMax", 824f, 188f, 140f, 64f, "MAX");

            // 만기 줄 (2~5일 = FuturesMinTerm..FuturesMaxTerm 기본값 4칸. 카드가 보드의 범위로 숨기거나 보인다)
            Label(root, "TermCaption", 16f, 262f, 90f, 70f, "만기", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, true);
            const int termCount = 4;
            var termButtons = new Button[termCount];
            var termLabels = new TMP_Text[termCount];
            var termImages = new Image[termCount];
            for (int i = 0; i < termCount; i++)
            {
                var button = BuildBlankButton(root, "Term_" + i, 110f + i * 180f, 262f, 170f, 70f, (2 + i) + "일");
                termButtons[i] = button;
                termImages[i] = (Image)button.targetGraphic;
                termLabels[i] = button.GetComponentInChildren<TMP_Text>();
            }

            // 아래 줄: 증거금 / 계약 금액 / [계약]
            Label(root, "MarginCaption", 16f, 360f, 100f, 40f, "증거금", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, false);
            var margin = Label(root, "MarginValue", 116f, 356f, 250f, 48f, "", UiType.Number, UiType.NumberColor.light, TextAlignmentOptions.MidlineLeft, true);
            Label(root, "AmountCaption", 380f, 360f, 140f, 40f, "계약 금액", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, false);
            var amount = Label(root, "AmountValue", 520f, 356f, 230f, 48f, "", UiType.Number, UiType.NumberColor.light, TextAlignmentOptions.MidlineLeft, true);

            var contractRect = NewRect("ContractButton", root);
            TL(contractRect, 770f, 346f, 194f, 72f);
            var contractImage = AddImage(contractRect, SkinKeys.CtaGreen, true);
            contractImage.raycastTarget = true;
            var contractButton = contractRect.gameObject.AddComponent<Button>();
            contractButton.targetGraphic = contractImage;
            var contractLabelRect = NewRect("Label", contractRect);
            Stretch(contractLabelRect, 10f, 6f, 10f, 6f);
            AddText(contractLabelRect, "계약", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            Refs(card,
                ("tile", tileRect.GetComponent<SkinImage>()), ("title", title), ("priceText", price),
                ("leverageSlider", levSlider), ("leverageMinus", levMinus), ("leveragePlus", levPlus), ("leverageInput", levInput),
                ("quantitySlider", qtySlider), ("quantityMinus", qtyMinus), ("quantityPlus", qtyPlus), ("quantityInput", qtyInput),
                ("quantityMax", qtyMax),
                ("marginValue", margin), ("amountValue", amount), ("contractButton", contractButton));
            SetObjectArray(card, "termButtons", termButtons);
            SetObjectArray(card, "termLabels", termLabels);
            SetObjectArray(card, "termImages", termImages);

            return SaveWidgetPrefab(root.gameObject, "FuturesCard");
        }

        // ── 거래 탭: 현물 | 선물 ────────────────────────────────

        /// <summary>
        /// 이미 만든 거래 탭(Scroll + SummaryBar)을 SpotRoot로 감싸고, 위에 현물|선물 탭 바(해금 전에는 꺼 둠)와 선물 패널을 붙인다.
        /// 선물 패널은 품목 칩 8개(2줄)와 선택 품목의 카드 1장이 든 스크롤이다.
        /// </summary>
        static void AddFuturesToTradeTab(GameObject tabObject, GameObject futuresCardPrefab)
        {
            var tab = (RectTransform)tabObject.transform;
            var component = tabObject.GetComponent<TradeTab>();

            var spot = NewRect("SpotRoot", tab);
            Stretch(spot);
            while (tab.childCount > 1)
            {
                // SpotRoot는 방금 만들어 맨 뒤에 있다 — 앞의 형제(Scroll, SummaryBar)를 옮긴다.
                tab.GetChild(0).SetParent(spot, false);
            }

            // 현물 | 선물 탭 바
            var bar = NewRect("ModeBar", tab);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.anchoredPosition = Vector2.zero;
            bar.sizeDelta = new Vector2(0f, ModeBarHeight);
            var barLayout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            barLayout.padding = new RectOffset(16, 16, 8, 8);
            barLayout.spacing = 8f;
            barLayout.childControlWidth = true;
            barLayout.childControlHeight = true;
            barLayout.childForceExpandWidth = true;
            barLayout.childForceExpandHeight = true;
            string[] labels = { "현물", "선물" };
            var buttons = new Button[2];
            var images = new SkinImage[2];
            var texts = new TMP_Text[2];
            for (int i = 0; i < 2; i++)
            {
                var rect = NewRect("Mode_" + i, bar);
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
                texts[i] = AddText(labelRect, labels[i], UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, true);
                buttons[i] = button;
                images[i] = rect.GetComponent<SkinImage>();
            }
            bar.gameObject.SetActive(false); // 선물 거래 해금 전에는 탭 바 자체를 숨긴다(TradeTab이 켠다).

            // 선물 패널: 품목 칩 2줄(선매입 4 / 선매도 4) + 선택 품목의 카드 1장. 스크롤은 안전장치일 뿐 정상 크기에서는 움직이지 않는다.
            var futures = NewRect("FuturesRoot", tab);
            Stretch(futures);
            var content = BuildScroll(futures, "Scroll", 0f, 0f, 0f, 0f, out _);
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.padding = new RectOffset(16, 16, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            int rawCount = ShopCatalog.CraftMaterials.Count; // 원재료 4종(마석 제외)
            int chipCount = rawCount + ItemIds.Products.Length;
            var chipButtons = new Button[chipCount];
            var chipImages = new SkinImage[chipCount];
            var chipIcons = new SkinImage[chipCount];
            var chipLabels = new TMP_Text[chipCount];
            var chipMarkers = new GameObject[chipCount];
            BuildFuturesChipRow(content, "BuyChips", FuturesText.BuyHeader, SkinKeys.SectionHeaderGreen, 0, rawCount,
                chipButtons, chipImages, chipIcons, chipLabels, chipMarkers);
            BuildFuturesChipRow(content, "SellChips", FuturesText.SellHeader, SkinKeys.SectionHeaderBlue, rawCount, chipCount,
                chipButtons, chipImages, chipIcons, chipLabels, chipMarkers);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(futuresCardPrefab, content);
            instance.name = "FuturesCard";
            futures.gameObject.SetActive(false);

            Refs(component, ("tabBar", bar.gameObject), ("spotRoot", spot), ("futuresRoot", futures), ("futuresCard", instance.GetComponent<FuturesCard>()));
            SetObjectArray(component, "modeButtons", buttons);
            SetObjectArray(component, "modeImages", images);
            SetObjectArray(component, "modeLabels", texts);
            SetObjectArray(component, "chipButtons", chipButtons);
            SetObjectArray(component, "chipImages", chipImages);
            SetObjectArray(component, "chipIcons", chipIcons);
            SetObjectArray(component, "chipLabels", chipLabels);
            SetObjectArray(component, "chipMarkers", chipMarkers);
        }

        /// <summary>구분 라벨(왼쪽) + 품목 칩 [from, to)개. 칩은 가로로 균등하다.</summary>
        static void BuildFuturesChipRow(RectTransform parent, string name, string header, string tagKey, int from, int to,
            Button[] buttons, SkinImage[] images, SkinImage[] icons, TMP_Text[] labels, GameObject[] markers)
        {
            var row = NewRect(name, parent);
            var rowElement = row.gameObject.AddComponent<LayoutElement>();
            rowElement.minHeight = FuturesChipHeight;
            rowElement.preferredHeight = FuturesChipHeight;
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            var tag = NewRect("Tag", row);
            var tagElement = tag.gameObject.AddComponent<LayoutElement>();
            tagElement.minWidth = 112f;
            tagElement.preferredWidth = 112f;
            AddImage(tag, tagKey, true);
            var tagLabel = NewRect("Label", tag);
            Stretch(tagLabel, 4f, 4f, 4f, 4f);
            AddText(tagLabel, header, UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, true);

            for (int i = from; i < to; i++)
            {
                var chip = NewRect("Chip_" + i, row);
                var flex = chip.gameObject.AddComponent<LayoutElement>();
                flex.flexibleWidth = 1f;
                flex.preferredWidth = 0f;
                var image = AddImage(chip, SkinKeys.Subtab, true);
                image.raycastTarget = true;
                var button = chip.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                AddSoundHook(chip.gameObject, UiSoundKind.Switch);

                var iconRect = NewRect("Icon", chip);
                TL(iconRect, 10f, 14f, 52f, 52f);
                var iconImage = AddImage(iconRect, SkinKeys.Tile(ItemId.IronOre), false);
                iconImage.preserveAspect = true;

                var labelRect = NewRect("Label", chip);
                Stretch(labelRect, 66f, 4f, 4f, 4f);
                var text = AddText(labelRect, "", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineLeft, true);

                var marker = NewRect("Marker", chip);
                TR(marker, 8f, 8f, 18f, 18f);
                var markerImage = AddImage(marker, SkinKeys.LoadingDot, false);
                markerImage.color = SelectedChipDot;
                marker.gameObject.SetActive(false);

                buttons[i] = button;
                images[i] = chip.GetComponent<SkinImage>();
                icons[i] = iconRect.GetComponent<SkinImage>();
                labels[i] = text;
                markers[i] = marker.gameObject;
            }
        }

        // ── 정보 탭: 계약 ───────────────────────────────────────

        static GameObject BuildContractCardPrefab()
        {
            const float h = 184f;
            var root = NewRect("ContractCard", null);
            root.sizeDelta = new Vector2(980f, h);
            var background = AddImage(root, SkinKeys.CardBg, true);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = h;
            layout.preferredHeight = h;
            var card = root.gameObject.AddComponent<ContractCard>();

            var slot = NewRect("IconSlot", root);
            TL(slot, 16f, 16f, 100f, 100f);
            AddImage(slot, SkinKeys.IconSlot, true);
            var tileRect = NewRect("Tile", slot);
            Stretch(tileRect, 8f, 8f, 8f, 8f);
            AddImage(tileRect, SkinKeys.Tile(ItemId.IronOre), false).preserveAspect = true;

            var title = Label(root, "Title", 134f, 10f, 560f, 46f, "", UiType.SectionTitle, UiType.SectionTitleColor.light, TextAlignmentOptions.MidlineLeft, true);
            var status = NewRect("Status", root);
            TR(status, 24f, 10f, 220f, 46f);
            var statusText = AddText(status, "", UiType.Number, UiType.NumberColor.light, TextAlignmentOptions.MidlineRight, true);
            var priceLine = Label(root, "PriceLine", 134f, 58f, 820f, 36f, "", UiType.Minor, UiType.MinorColor.light, TextAlignmentOptions.MidlineLeft, false);
            var pnlLine = Label(root, "PnlLine", 134f, 94f, 820f, 38f, "", UiType.Label, UiType.LabelColor.light, TextAlignmentOptions.MidlineLeft, true);
            var requirement = Label(root, "RequirementLine", 134f, 134f, 820f, 38f, "", UiType.Minor, UiType.MinorColor.light, TextAlignmentOptions.MidlineLeft, false);

            Refs(card, ("tile", tileRect.GetComponent<SkinImage>()), ("background", background), ("title", title), ("status", statusText),
                ("priceLine", priceLine), ("pnlLine", pnlLine), ("requirementLine", requirement));
            return SaveWidgetPrefab(root.gameObject, "ContractCard");
        }

        static ContractPanel BuildContractPanel(RectTransform parent, GameObject cardPrefab)
        {
            var root = NewRect("ContractPanel", parent);
            Stretch(root);
            var panel = root.gameObject.AddComponent<ContractPanel>();

            var content = BuildScroll(root, "Scroll", 0f, 0f, 0f, 0f, out var scroll);
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var emptyRect = NewRect("Empty", root);
            Stretch(emptyRect, 0f, 300f, 0f, 300f);
            var empty = AddText(emptyRect, FuturesText.EmptyContracts, UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.Midline, false);

            SetRef(panel, "scroll", scroll);
            SetRef(panel, "content", content);
            SetRef(panel, "cardPrefab", cardPrefab.GetComponent<ContractCard>());
            SetRef(panel, "emptyText", empty);
            return panel;
        }
    }
}
