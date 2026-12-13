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
        const float ResearchCardHeight = 190f; // = 아이콘 칸(150) + 위아래 여백 20씩. 글 영역은 이 칸의 높이를 넘지 않는다.
        const float SubTabInsetX = 12f;     // 하위 탭 바를 패널 틀 안쪽으로 들이는 여백(탭 호스트 기준)
        const float SubTabInsetTop = 10f;
        const float SubTabSpacing = 10f;
        const float SubTabHeight = 84f;     // 하위 탭 높이(터치하기 쉽게). 정보·연구소 공통
        const float ManaRowHeight = 112f;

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
            for (int i = 0; i < 3; i++)
            {
                // 세 탭 같은 폭, 사이 간격 일정. 폭이 고정이 아니라 부모 폭을 3등분하는 앵커(i/3 ~ (i+1)/3)에 안쪽 여백을 더해, 화면 폭이 달라도 따라간다.
                var rect = NewRect("SubTab_" + i, tab);
                rect.anchorMin = new Vector2(i / 3f, 1f);
                rect.anchorMax = new Vector2((i + 1) / 3f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                float left = SubTabInsetX * (1f - 2f * i / 3f) + i * SubTabSpacing / 3f;
                float right = left - (2f * SubTabInsetX + 2f * SubTabSpacing) / 3f;
                rect.offsetMin = new Vector2(left, -SubTabInsetTop - SubTabHeight);
                rect.offsetMax = new Vector2(right, -SubTabInsetTop);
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

            // 보유 마석 줄: 카드가 적을 때 눈에 띄도록 머리띠처럼 크게(아이콘 + 큰 숫자). 글은 LabTab이 "보유 마석 <size>n</size>개"로 채운다.
            float manaTop = SubTabInsetTop + SubTabHeight + 10f;
            var manaRow = NewRect("ManaRow", tab);
            manaRow.anchorMin = new Vector2(0f, 1f); // 부모 폭을 따라 늘어난다
            manaRow.anchorMax = new Vector2(1f, 1f);
            manaRow.pivot = new Vector2(0.5f, 1f);
            manaRow.offsetMin = new Vector2(0f, -manaTop - ManaRowHeight);
            manaRow.offsetMax = new Vector2(0f, -manaTop);
            AddImage(manaRow, SkinKeys.InfoboxFrame, true);
            var manaIconRect = NewRect("Icon", manaRow);
            TL(manaIconRect, 40f, (ManaRowHeight - 76f) * 0.5f, 76f, 76f);
            AddImage(manaIconRect, SkinKeys.Icon(ItemId.ManaStone), false).preserveAspect = true;
            var manaText = Label(manaRow, "Text", 136f, 12f, 470f, ManaRowHeight - 24f, "보유 마석 0개", UiType.BigNumber, UiColors.Gold, TextAlignmentOptions.MidlineLeft, true);
            manaText.richText = true;

            // UX-012: 마석을 어디서 사는지 — 거래 탭으로 가는 작은 버튼(보유 마석 줄 오른쪽)
            var buyRect = NewRect("BuyManaButton", manaRow);
            buyRect.anchorMin = buyRect.anchorMax = new Vector2(1f, 0.5f);
            buyRect.pivot = new Vector2(1f, 0.5f);
            buyRect.anchoredPosition = new Vector2(-32f, 0f);
            buyRect.sizeDelta = new Vector2(420f, 88f); // Button 계층(40) 글자가 들어가는 폭(UI: 넘침 수정)
            var buyImage = AddImage(buyRect, SkinKeys.BtnGreen, true);
            buyImage.raycastTarget = true;
            var buyButton = buyRect.gameObject.AddComponent<Button>();
            buyButton.targetGraphic = buyImage;
            AddSoundHook(buyRect.gameObject, UiSoundKind.Switch);
            var buyLabelRect = NewRect("Label", buyRect);
            Stretch(buyLabelRect, 8f, 6f, 8f, 6f);
            AutoSize(AddText(buyLabelRect, "매입하러 가기", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true), UiType.Button);

            // 카드 스크롤
            var content = BuildScroll(tab, "Scroll", 0f, 0f, 0f, manaTop + ManaRowHeight + 10f, out _);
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
                ("manaIcon", manaIconRect.GetComponent<SkinImage>()), ("manaText", manaText), ("buyManaButton", buyButton),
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

            // 칸 구성(세로 20..170): 왼쪽 아이콘 칸(150), 가운데 글 영역(칸 높이 안으로 제한), 오른쪽 비용 + 버튼.
            var slot = NewRect("IconSlot", root);
            TL(slot, 16f, 20f, 150f, 150f);
            AddImage(slot, SkinKeys.IconSlot, true);
            var iconRect = NewRect("Icon", slot);
            Stretch(iconRect, 10f, 10f, 10f, 10f);
            AddImage(iconRect, SkinKeys.IconRndWarehouse, false).preserveAspect = true;

            // 글 크기 위계: 이름(36) > 비용 숫자(32) > 설명(24, 흐린 색). 이름·설명 묶음은 칸(20..170) 안에서 세로 가운데에 놓는다(UI-025).
            var textBlock = NewRect("TextBlock", root);
            textBlock.anchorMin = Vector2.zero;
            textBlock.anchorMax = Vector2.one;
            textBlock.offsetMin = new Vector2(186f, 20f);
            textBlock.offsetMax = new Vector2(-280f, -20f);
            var blockLayout = textBlock.gameObject.AddComponent<VerticalLayoutGroup>();
            blockLayout.spacing = 4f;
            blockLayout.childAlignment = TextAnchor.MiddleLeft;
            blockLayout.childControlWidth = true;
            blockLayout.childControlHeight = true;
            blockLayout.childForceExpandWidth = true;
            blockLayout.childForceExpandHeight = false;

            var titleRect = NewRect("Title", textBlock);
            titleRect.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
            var title = AddText(titleRect, "", UiType.SectionTitle, UiType.SectionTitleColor.light, TextAlignmentOptions.MidlineLeft, true);
            AutoSize(title, UiType.SectionTitle);
            title.overflowMode = TextOverflowModes.Ellipsis;

            var descRect = NewRect("Description", textBlock);
            var description = AddText(descRect, "", UiType.Minor, UiType.MinorColor.light, TextAlignmentOptions.TopLeft, false);
            description.textWrappingMode = TextWrappingModes.Normal;
            description.overflowMode = TextOverflowModes.Ellipsis;
            descRect.gameObject.AddComponent<LayoutElement>().minHeight = 30f;

            // 오른쪽: 비용 줄(위) + [연구] 버튼(아래), 둘 다 칸 높이(20..170) 안
            var costGroup = NewRect("Cost", root);
            TR(costGroup, 18f, 20f, 250f, 56f);
            var costIconRect = NewRect("Icon", costGroup);
            TL(costIconRect, 0f, 4f, 48f, 48f);
            AddImage(costIconRect, SkinKeys.Icon(ItemId.ManaStone), false).preserveAspect = true;
            var costText = Label(costGroup, "Text", 56f, 4f, 194f, 48f, "", UiType.Number, UiType.NumberColor.light, TextAlignmentOptions.MidlineLeft, true);
            AutoSize(costText, UiType.Number);

            var buttonRect = NewRect("Button", root);
            TR(buttonRect, 18f, 86f, 250f, 84f);
            var buttonImage = AddImage(buttonRect, SkinKeys.CtaGreen, true);
            buttonImage.raycastTarget = true;
            var button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            var colors = button.colors;
            colors.disabledColor = new Color(0.88f, 0.88f, 0.88f, 1f); // 비활성은 회색 버튼 스프라이트(ResearchCard가 바꾼다)라 색 틴트는 약하게
            button.colors = colors;
            var buttonLabelRect = NewRect("Label", buttonRect);
            Stretch(buttonLabelRect, 16f, 8f, 16f, 8f);
            var buttonLabel = AddText(buttonLabelRect, "연구", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);

            Refs(card,
                ("icon", iconRect.GetComponent<SkinImage>()), ("title", title), ("description", description),
                ("costGroup", costGroup.gameObject), ("costIcon", costIconRect.GetComponent<SkinImage>()), ("costText", costText),
                ("button", button), ("buttonSkin", buttonImage.GetComponent<SkinImage>()), ("buttonLabel", buttonLabel));

            return SaveWidgetPrefab(root.gameObject, "ResearchCard");
        }
    }
}
