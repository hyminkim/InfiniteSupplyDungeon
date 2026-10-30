using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>GameSceneBuilder의 연구소 부분: 연구소 탭(하위 탭 3 + 보유 마석 줄 + 카드 스크롤)과 연구 카드 프리팹. 좌표의 단일 진실이다.</summary>
    public static partial class GameSceneBuilder
    {
        const float ResearchCardHeight = 210f;

        static GameObject BuildLabTab(RectTransform tabHost, GameObject researchCardPrefab)
        {
            var tab = NewRect("LabTab", tabHost);
            Stretch(tab);
            var component = tab.gameObject.AddComponent<LabTab>();

            // 하위 탭 바(확장 | 품질 | 계약)
            string[] labels = { "확장", "품질", "계약" };
            var buttons = new Button[3];
            var images = new SkinImage[3];
            var texts = new TMP_Text[3];
            float tabWidth = (1012f - 16f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var rect = NewRect("SubTab_" + i, tab);
                TL(rect, i * (tabWidth + 8f), 0f, tabWidth, 62f);
                var image = AddImage(rect, SkinKeys.Subtab, true);
                image.raycastTarget = true;
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                AddSoundHook(rect.gameObject, UiSoundKind.Switch);
                var labelRect = NewRect("Label", rect);
                Stretch(labelRect, 8f, 4f, 8f, 4f);
                var text = AddText(labelRect, labels[i], 26, UiColors.Cream, TextAlignmentOptions.Midline, true);
                buttons[i] = button;
                images[i] = rect.GetComponent<SkinImage>();
                texts[i] = text;
            }

            // 보유 마석 줄
            var manaRow = NewRect("ManaRow", tab);
            TL(manaRow, 0f, 72f, 1012f, 68f);
            AddImage(manaRow, SkinKeys.InfoboxFrame, true);
            var manaIconRect = NewRect("Icon", manaRow);
            TL(manaIconRect, 32f, 8f, 52f, 52f);
            AddImage(manaIconRect, SkinKeys.Icon(ItemId.ManaStone), false).preserveAspect = true;
            var manaText = Label(manaRow, "Text", 100f, 10f, 860f, 48f, "보유 마석 0개", 32, UiColors.Bright, TextAlignmentOptions.MidlineLeft, true);

            // 카드 스크롤
            var content = BuildScroll(tab, "Scroll", 0f, 0f, 0f, 150f, out _);
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(16, 16, 6, 6);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            SetObjectArray(component, "subTabButtons", buttons);
            SetObjectArray(component, "subTabImages", images);
            SetObjectArray(component, "subTabLabels", texts);
            Refs(component,
                ("manaIcon", manaIconRect.GetComponent<SkinImage>()), ("manaText", manaText),
                ("content", content), ("cardPrefab", researchCardPrefab.GetComponent<ResearchCard>()));
            return tab.gameObject;
        }

        static GameObject BuildResearchCardPrefab()
        {
            var root = NewRect("ResearchCard", null);
            root.sizeDelta = new Vector2(980f, ResearchCardHeight);
            AddImage(root, SkinKeys.CardBg, true);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = ResearchCardHeight;
            layout.preferredHeight = ResearchCardHeight;
            var card = root.gameObject.AddComponent<ResearchCard>();

            var slot = NewRect("IconSlot", root);
            TL(slot, 14f, 31f, 148f, 148f);
            AddImage(slot, SkinKeys.IconSlot, true);
            var iconRect = NewRect("Icon", slot);
            Stretch(iconRect, 10f, 10f, 10f, 10f);
            AddImage(iconRect, SkinKeys.IconRndWarehouse, false).preserveAspect = true;

            var title = Label(root, "Title", 182f, 12f, 520f, 46f, "", 34, UiColors.Ink, TextAlignmentOptions.MidlineLeft, true);

            var descRect = NewRect("Description", root);
            TL(descRect, 182f, 60f, 520f, 98f);
            var description = AddText(descRect, "", 24, UiColors.Ink, TextAlignmentOptions.TopLeft, false);
            description.textWrappingMode = TextWrappingModes.Normal;
            description.overflowMode = TextOverflowModes.Ellipsis;
            description.enableAutoSizing = true;
            description.fontSizeMin = 18f;
            description.fontSizeMax = 24f;
            description.maxVisibleLines = 3;

            var note = Label(root, "Note", 182f, 164f, 520f, 36f, "", 21, InkSoft, TextAlignmentOptions.MidlineLeft, false);

            // 오른쪽: 비용 줄(위) + [연구] 버튼(아래)
            var costGroup = NewRect("Cost", root);
            TR(costGroup, 18f, 28f, 250f, 56f);
            var costIconRect = NewRect("Icon", costGroup);
            TL(costIconRect, 0f, 4f, 48f, 48f);
            AddImage(costIconRect, SkinKeys.Icon(ItemId.ManaStone), false).preserveAspect = true;
            var costText = Label(costGroup, "Text", 56f, 4f, 194f, 48f, "", 28, UiColors.Ink, TextAlignmentOptions.MidlineLeft, true);

            var buttonRect = NewRect("Button", root);
            TR(buttonRect, 18f, 96f, 250f, 92f);
            var buttonImage = AddImage(buttonRect, SkinKeys.CtaGreen, true);
            buttonImage.raycastTarget = true;
            var button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            var colors = button.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.85f);
            button.colors = colors;
            var buttonLabelRect = NewRect("Label", buttonRect);
            Stretch(buttonLabelRect, 16f, 8f, 16f, 8f);
            var buttonLabel = AddText(buttonLabelRect, "연구", 36, UiColors.Bright, TextAlignmentOptions.Midline, true);

            Refs(card,
                ("icon", iconRect.GetComponent<SkinImage>()), ("title", title), ("description", description), ("note", note),
                ("costGroup", costGroup.gameObject), ("costIcon", costIconRect.GetComponent<SkinImage>()), ("costText", costText),
                ("button", button), ("buttonLabel", buttonLabel));

            return SaveWidgetPrefab(root.gameObject, "ResearchCard");
        }
    }
}
