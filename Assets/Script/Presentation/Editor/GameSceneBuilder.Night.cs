using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI.Editor
{
    /// <summary>
    /// GameSceneBuilder의 6e 부분: 밤 전투 화면. 좌표는 여기가 단일 진실이다.
    /// 구조: 어두운 전체 화면 배경 → 무대 띠(흔들림 래퍼 안에 앞·뒤 그림 두 장) → 콘텐츠 열(머리글·배너·안내·게이지 판·건너뛰기) → 번쩍임 → 터치 받이.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        static GameObject BuildNightScreen(RectTransform parent)
        {
            var root = NewRect("NightScreen", parent);
            Stretch(root);
            var screen = root.gameObject.AddComponent<NightScreen>();

            // 배경 아래층: 같은 그림을 화면 전체에 어둡게 깔아 무대 바깥을 메운다(스프라이트는 NightScreen이 따라 바꾼다).
            var backdrop = NewRect("Backdrop", root);
            Stretch(backdrop);
            backdrop.gameObject.AddComponent<RectMask2D>();
            var backCover = backdrop.gameObject.AddComponent<CoverImage>();
            var backArt = NewRect("Art", backdrop);
            var backImage = AddImage(backArt, SkinKeys.CombatMain, false);
            backImage.preserveAspect = false;
            backImage.color = new Color(0.32f, 0.3f, 0.3f, 1f);
            backImage.raycastTarget = true; // 뒤쪽(비활성 화면)이 눌리지 않게 한다.
            SetRef(backCover, "art", backImage);
            SetFloat(backCover, "anchorY", 0.5f);

            // 무대: 화면 맨 위(머리글 뒤)부터 게이지 판 바로 위까지. 모험가·몬스터가 그림 아래쪽에 있어 아래를 남기고(anchorY 0) 위쪽이 잘리게 한다.
            var band = NewRect("Band", root);
            Stretch(band, 0f, 330f, 0f, 0f);
            band.gameObject.AddComponent<RectMask2D>();
            var shaker = NewRect("Shaker", band);
            Stretch(shaker, -16f, -16f, -16f, -16f); // 흔들려도 가장자리가 비지 않게 사방으로 키워 둔다.

            var layerA = NewRect("LayerA", shaker);
            Stretch(layerA);
            var coverA = layerA.gameObject.AddComponent<CoverImage>();
            var artA = NewRect("Art", layerA);
            var imageA = AddImage(artA, SkinKeys.CombatMain, false);
            imageA.preserveAspect = false;
            SetRef(coverA, "art", imageA);
            SetFloat(coverA, "anchorY", 0f);

            var layerB = NewRect("LayerB", shaker); // 크로스페이드에서 위로 올라오는 그림
            Stretch(layerB);
            var coverB = layerB.gameObject.AddComponent<CoverImage>();
            var artB = NewRect("Art", layerB);
            var imageB = AddImage(artB, SkinKeys.CombatMain, false);
            imageB.preserveAspect = false;
            imageB.color = new Color(1f, 1f, 1f, 0f);
            SetRef(coverB, "art", imageB);
            SetFloat(coverB, "anchorY", 0f);

            // 아이템 드롭 층(연출 전용): 두 그림 위, 격전 중심 기준으로 퍼진다. 템플릿은 꺼 두고 NightScreen이 복제한다.
            var drops = NewRect("Drops", shaker);
            Stretch(drops);
            var dropT = NewRect("DropTemplate", drops);
            dropT.anchorMin = dropT.anchorMax = new Vector2(0.5f, 0.5f);
            dropT.pivot = new Vector2(0.5f, 0.5f);
            dropT.sizeDelta = new Vector2(96f, 96f);
            var dropImage = AddImage(dropT, SkinKeys.Icon(ItemId.IronOre), false);
            dropImage.preserveAspect = true;
            dropImage.raycastTarget = false;

            // 결과 연출용 어둠: 결과 문장(배너) 뒤의 전투 그림을 로딩 화면의 Dim처럼(알파 0.8, 선형 색 공간) 눌러 준다.
            // 머리글·게이지는 Column 안에 있어 어두워지지 않고 밝게 남는다.
            var resultDim = NewRect("ResultDim", root);
            Stretch(resultDim);
            var dimImage = resultDim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, UiColors.PopupDimAlpha);
            dimImage.raycastTarget = false;

            // 던전 공략 연출용 분출 층: 결과 어둠 위·콘텐츠 열 아래(어둠에 눌리지 않고 배너·카드 뒤로 지나간다). 터치를 막지 않는다.
            var celebration = NewRect("Celebration", root);
            Stretch(celebration);

            // 콘텐츠 열
            var column = NewRect("Column", root);
            Stretch(column);
            SetFloat(column.gameObject.AddComponent<ContentColumn>(), "maxWidth", 0f); // 폭 상한 없음(화면 전체 폭)

            // 머리글: DAY n
            var header = NewRect("Header", column);
            header.anchorMin = header.anchorMax = new Vector2(0.5f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -24f);
            header.sizeDelta = new Vector2(720f, 130f);
            AddImage(header, SkinKeys.NightHeader, true);
            // 달·NIGHT 글자는 뺐다: 헤더 안에는 DAY n만 가운데에 둔다.
            var dayRect = NewRect("Day", header);
            Anchor(dayRect, 0.12f, 0.15f, 0.88f, 0.85f);
            var dayText = AddText(dayRect, "DAY 1", UiType.ScreenTitle, UiType.ScreenTitleColor.dark, TextAlignmentOptions.Midline, true);

            // 건너뛰기(머리글 아래 오른쪽)
            var skip = NewRect("SkipButton", column);
            TR(skip, 16f, 220f, 210f, 70f);
            var skipImage = AddImage(skip, SkinKeys.BtnBlank, true);
            skipImage.raycastTarget = true;
            var skipButton = skip.gameObject.AddComponent<Button>();
            skipButton.targetGraphic = skipImage;
            var skipLabel = NewRect("Label", skip);
            Stretch(skipLabel, 6f, 4f, 6f, 4f);
            AddText(skipLabel, "건너뛰기 ▶▶", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, true);

            // 결과 배너(엔딩에서만)
            var banner = NewRect("Banner", column);
            banner.anchorMin = banner.anchorMax = new Vector2(0.5f, 0.5f);
            banner.pivot = new Vector2(0.5f, 0.5f);
            banner.anchoredPosition = new Vector2(0f, 330f);
            banner.sizeDelta = new Vector2(760f, 385f);
            var bannerArt = AddImage(banner, SkinKeys.CombatResultWin, false); // 승/패 스프라이트는 NightScreen이 갈아 끼운다.
            bannerArt.preserveAspect = true;
            var bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;
            var bannerLabel = NewRect("Label", banner);
            // 나무 이름판 자리: 승/패 스프라이트가 166x84 캔버스를 공유하고 이름판 위치가 같게 맞춰져 있다(Tools/ArtCrop/slice_ui_v2.py).
            Anchor(bannerLabel, 0.27f, 0.17f, 0.73f, 0.42f);
            var bannerText = AddText(bannerLabel, "", UiType.ScreenTitle, UiType.ScreenTitleColor.dark, TextAlignmentOptions.Midline, true);
            AutoSize(bannerText, UiType.ScreenTitle);

            // 모험가 보급률 카드(UX-018): 배너 바로 아래. 제목 36 · 캡션 24 · 칸마다 아이콘 + 게이지 + %(32).
            BuildSupplyCard(column, "SupplyCard", new Vector2(0f, 117f), out var supplyCard, out var supplyCardGroup, out var supplyCardView);

            // 게이지 판: 모험가(파랑) · 몬스터(빨강). 숫자는 두지 않는다.
            var board = NewRect("GaugePanel", column);
            board.anchorMin = board.anchorMax = new Vector2(0.5f, 0f);
            board.pivot = new Vector2(0.5f, 0f);
            board.anchoredPosition = new Vector2(0f, 24f);
            board.sizeDelta = new Vector2(1000f, 300f);
            // 새 장식 프레임은 이 배율에서 모서리 장식이 폭 ~88 / 높이 ~72 단위라, 아이콘과 막대가 장식을 피하도록 안쪽으로 들였다.
            AddImage(board, SkinKeys.GaugePanel, true).pixelsPerUnitMultiplier = 0.75f;
            var blueFill = BuildCombatGaugeRow(board, "Adventurers", SkinKeys.IconAdventurers, SkinKeys.CombatBarBlue, 55f);
            var redFill = BuildCombatGaugeRow(board, "Monsters", SkinKeys.IconMonsters, SkinKeys.CombatBarRed, 145f);

            // 안내(배너 아래, 깜빡임)
            var promptRect = NewRect("Prompt", column);
            promptRect.anchorMin = promptRect.anchorMax = new Vector2(0.5f, 0f);
            promptRect.pivot = new Vector2(0.5f, 0f);
            promptRect.anchoredPosition = new Vector2(0f, 350f); // 게이지 판 바로 위(와이어프레임: 카드 아래, 하단 게이지 위)
            promptRect.sizeDelta = new Vector2(620f, 84f);
            // 그림 위에서도 읽히도록 어두운 받침(정산 팝업의 어둡게 깔기와 같은 예외 — 스킨 스프라이트 없음).
            var promptPlate = promptRect.gameObject.AddComponent<Image>();
            promptPlate.color = new Color(0f, 0f, 0f, 0.6f);
            promptPlate.raycastTarget = false;
            var promptLabel = NewRect("Label", promptRect);
            Stretch(promptLabel);
            var promptText = AddText(promptLabel, "화면을 터치하여 계속", UiType.Button, UiType.ButtonColor.dark, TextAlignmentOptions.Midline, true);
            promptText.outlineWidth = 0.25f;
            promptText.outlineColor = new Color32(0x1B, 0x14, 0x10, 0xFF);

            // 번쩍임(실패): 전체 화면, 터치를 막지 않는다.
            var flash = NewRect("Flash", root);
            Stretch(flash);
            var flashImage = flash.gameObject.AddComponent<Image>();
            flashImage.color = new Color(0.85f, 0.1f, 0.08f, 0f);
            flashImage.raycastTarget = false;

            // 터치 받이(안내가 뜬 뒤에만 켠다).
            var tap = NewRect("TapCatcher", root);
            Stretch(tap);
            var tapImage = tap.gameObject.AddComponent<Image>();
            tapImage.color = new Color(0f, 0f, 0f, 0f);
            tapImage.raycastTarget = true;
            var tapButton = tap.gameObject.AddComponent<Button>();
            tapButton.targetGraphic = tapImage;
            tapButton.transition = Selectable.Transition.None;

            // 도움말 [?]: 오른쪽 위(머리글은 가운데 720폭, 건너뛰기는 그 아래). 터치 받이보다 위라야 눌린다. 보임 조건은 NightScreen이 건다.
            var nightHelp = AddHelpButton(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), HelpTopic.Night);

            // 다음 던전 소개 카드(UX-020): 던전을 공략한 밤에 결과 화면을 터치하면 전체 화면을 덮는다. 터치하면 아침으로. 평소엔 꺼 둔다.
            var intro = NewRect("DungeonIntro", root);
            Stretch(intro);
            var introDim = intro.gameObject.AddComponent<Image>();
            introDim.color = new Color32(0x14, 0x0E, 0x0A, 0xFF); // 완전 불투명: 결과 화면이 비치지 않는 전체 화면 카드
            introDim.raycastTarget = true;
            var introButton = intro.gameObject.AddComponent<Button>();
            introButton.targetGraphic = introDim;
            introButton.transition = Selectable.Transition.None;
            var introFrame = NewRect("Frame", intro);
            introFrame.anchorMin = introFrame.anchorMax = new Vector2(0.5f, 0.5f);
            introFrame.pivot = new Vector2(0.5f, 0.5f);
            introFrame.sizeDelta = new Vector2(820f, 440f);
            AddImage(introFrame, SkinKeys.PopupFrame, true).raycastTarget = false;
            var introTitle = Label(introFrame, "Title", 40f, 90f, 740f, 110f, "던전 2", UiType.PopupTitle, UiColors.Gold, TextAlignmentOptions.Midline, true);
            var introLine = Label(introFrame, "Line", 40f, 220f, 740f, 70f, "폭주까지 7일", UiType.Body, UiType.BodyColor.dark, TextAlignmentOptions.Midline, false);
            Label(introFrame, "Hint", 40f, 340f, 740f, 50f, "화면을 터치하여 계속", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.Midline, false);
            introTitle.raycastTarget = false;
            introLine.raycastTarget = false;
            intro.gameObject.SetActive(false);

            Refs(screen,
                ("introRoot", intro.gameObject), ("introTitle", introTitle), ("introLine", introLine), ("introButton", introButton),
                ("dayText", dayText), ("shaker", shaker), ("artFront", imageA), ("artBack", imageB),
                ("backdrop", backArt.GetComponent<SkinImage>()),
                ("blueFill", blueFill), ("redFill", redFill),
                ("bannerArt", bannerArt.GetComponent<SkinImage>()), ("resultDim", dimImage),
                ("banner", banner), ("bannerGroup", bannerGroup), ("bannerText", bannerText),
                ("promptRoot", promptRect.gameObject), ("promptText", promptText), ("flash", flashImage),
                ("skipButton", skipButton), ("tapButton", tapButton),
                ("dropLayer", drops), ("dropTemplate", dropImage), ("helpButton", nightHelp),
                ("supplyCard", supplyCard), ("supplyCardGroup", supplyCardGroup), ("supplyCardView", supplyCardView),
                ("celebrationLayer", celebration));

            // 평소엔 꺼 두는 것들(NightScreen이 켠다)
            layerB.gameObject.SetActive(false);
            dropT.gameObject.SetActive(false);
            banner.gameObject.SetActive(false);
            resultDim.gameObject.SetActive(false);
            promptRect.gameObject.SetActive(false);
            supplyCard.gameObject.SetActive(false);
            tap.gameObject.SetActive(false);

            return SavePrefab(root.gameObject, "NightScreen");
        }

        /// <summary>
        /// 모험가 보급률 카드(2x2). parent 가운데 위쪽 기준으로 놓는다(top = 부모 가운데에서 위로 몇 px). 폭 940 · 높이 270.
        /// 칸마다 아이콘 56 + 게이지(높이 22) + %(32). 제목 '모험가 보급률'(36) 왼쪽, 캡션 '오늘 밤 출정'(24) 오른쪽.
        /// </summary>
        static void BuildSupplyCard(RectTransform parent, string name, Vector2 anchoredTop, out RectTransform card, out CanvasGroup group,
            out AdventurerSupplyCard view)
        {
            card = NewRect(name, parent);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = anchoredTop;
            card.sizeDelta = new Vector2(940f, 270f);
            AddImage(card, SkinKeys.PopupFrame, true);
            group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            view = card.gameObject.AddComponent<AdventurerSupplyCard>();

            Label(card, "Title", 44f, 26f, 500f, 50f, "모험가 보급률", UiType.SectionTitle, UiType.SectionTitleColor.dark, TextAlignmentOptions.MidlineLeft, true);
            var caption = NewRect("Caption", card);
            TR(caption, 44f, 32f, 300f, 40f);
            AddText(caption, "오늘 밤 출정", UiType.Label, UiType.LabelColor.dark, TextAlignmentOptions.MidlineRight, false);

            var icons = new Object[4];
            var fills = new Object[4];
            var fillSkins = new Object[4];
            var percents = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                float cellX = 44f + (i % 2) * 436f;
                float cellY = 100f + (i / 2) * 76f;
                var cell = NewRect("Cell_" + i, card);
                TL(cell, cellX, cellY, 412f, 64f);

                var icon = NewRect("Icon", cell);
                TL(icon, 0f, 4f, 56f, 56f);
                var iconImage = AddImage(icon, SkinKeys.Icon(ItemId.IronSword), false);
                iconImage.preserveAspect = true;
                icons[i] = icon.GetComponent<SkinImage>();

                var track = NewRect("Track", cell);
                TL(track, 68f, 21f, 222f, 22f);
                AddImage(track, SkinKeys.GaugeTrack, true);
                var fillRect = NewRect("Fill", track);
                Stretch(fillRect, 3f, 3f, 3f, 3f);
                var fill = AddImage(fillRect, SkinKeys.GaugeFillYellow, false);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                fill.fillAmount = 0.5f;
                fills[i] = fill;
                fillSkins[i] = fillRect.GetComponent<SkinImage>();

                var pct = NewRect("Percent", cell);
                TL(pct, 296f, 0f, 116f, 64f);
                percents[i] = AddText(pct, "0%", UiType.Number, UiType.NumberColor.dark, TextAlignmentOptions.MidlineRight, true);
            }
            SetObjectArray(view, "icons", icons);
            SetObjectArray(view, "fills", fills);
            SetObjectArray(view, "fillSkins", fillSkins);
            SetObjectArray(view, "percents", percents);
        }

        /// <summary>게이지 한 줄: 아이콘 + 트랙 + 채움(가로 Filled). 채움이 반환된다.</summary>
        static Image BuildCombatGaugeRow(RectTransform board, string name, string iconKey, string fillKey, float y)
        {
            var row = NewRect(name, board);
            TL(row, 0f, y, 1000f, 100f);
            var icon = NewRect("Icon", row);
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = new Vector2(130f, 0f);
            icon.sizeDelta = new Vector2(76f, 86f);
            AddImage(icon, iconKey, false).preserveAspect = true;

            var track = NewRect("Track", row);
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.pivot = new Vector2(0.5f, 0.5f);
            track.offsetMin = new Vector2(200f, -32f);
            track.offsetMax = new Vector2(-100f, 32f);
            AddImage(track, SkinKeys.CombatBarTrack, true);
            var fillRect = NewRect("Fill", track);
            Stretch(fillRect, 7f, 9f, 7f, 9f);
            var fill = AddImage(fillRect, fillKey, false);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 1f;
            return fill;
        }
    }
}
