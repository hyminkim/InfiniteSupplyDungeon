using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 연구소 탭: 위쪽 하위 탭 바(확장 | 품질 | 계약), 보유 마석 줄, 선택한 하위 탭의 연구 카드 스크롤.
    /// 세션의 <c>ResearchBoard</c>만 읽고, [연구]는 확인 창을 거쳐 <c>session.Research</c>를 부른다.
    /// 선택한 하위 탭은 새로 그려도 유지한다. 완료한 단발 연구는 목록 맨 아래로 간다.
    /// </summary>
    public sealed class LabTab : ShopTabView
    {
        static readonly Color SelectedLabel = new Color32(0xFF, 0xE2, 0x9A, 0xFF);
        static readonly Color NormalLabel = new Color32(0xB8, 0xA6, 0x84, 0xFF);

        [Tooltip("ResearchTab 순서(확장, 품질, 계약)")]
        [SerializeField] Button[] subTabButtons;
        [SerializeField] SkinImage[] subTabImages;
        [SerializeField] TMP_Text[] subTabLabels;
        [SerializeField] SkinImage manaIcon;
        [SerializeField] TMP_Text manaText;
        [Tooltip("UX-012: 보유 마석 줄 오른쪽의 [매입하러 가기] — 거래 탭으로 간다")]
        [SerializeField] Button buyManaButton;
        [SerializeField] RectTransform content;
        [SerializeField] ResearchCard cardPrefab;

        readonly List<ResearchCard> cards = new List<ResearchCard>();
        ResearchTab current = ResearchTab.Expansion;
        GameSession session;
        ItemTable items;
        bool wired;

        public ResearchTab CurrentSubTab => current;
        /// <summary>연구 카드 스크롤의 보이는 영역(튜토리얼 하이라이트용).</summary>
        public RectTransform CardListRect => content != null ? content.parent as RectTransform : null;
        public Button[] SubTabButtons => subTabButtons;
        /// <summary>그려 둔 카드(검증용).</summary>
        public IReadOnlyList<ResearchCard> Cards => cards;

        public override string IllustrationKey => SkinKeys.IllustTrade;

        // 길드 배경 / 위쪽 조명 띠(스크린 혼합) / NPC. NPC는 무대 아래 가운데에 서고, 그날의 포즈 하나가 날짜로 정해진다(1프레임 포즈라 깜빡이지 않는다).
        public override string[] IllustrationLayerKeys { get; } =
            new[] { SkinKeys.IllustTradeBack, SkinKeys.IllustTradeLight, SkinKeys.IllustTradeNpc[0] };

        static readonly LayerActor[] NpcActors =
        {
            new LayerActor
            {
                layer = 2,
                mode = LayerActorMode.Blink,
                poses = System.Array.ConvertAll(SkinKeys.IllustTradeNpc, key => new[] { key }), // NPC 한 명 = 포즈 하나(키만 덧붙이면 늘어난다)
            },
        };

        public override LayerActor[] IllustrationActors => NpcActors;

        // 자리값은 디자이너 예시(MerchantGuild_예시.png)에서 잰 값이다. 배경은 화면 폭의 1.4배(예시와 같은 틀)이고 윗부분을 보인다.
        // stageFocusY 0.85: 배경 윗변이 상단 바 뒤로 ~70 올라가 바 프레임 아래쪽 투명 줄(8px)을 덮는다(정보 탭과 같은 정도). 0.99면 그 줄로 바탕색이 비쳤다.
        // 1 = 천장 불빛(배경 맨 위에 붙임, 스크린 혼합), 2 = NPC(발밑 가운데).
        // NPC y 0.374: 배경이 올라간 만큼(아트 높이의 ~6.4%) 내려 화면상 위치를 예전 그대로 둔다. 잘린 몸통 아래 끝이 창 바닥 아래에 있어야 HiddenBottomGuard가 어느 화면에서도 가린다.
        protected override LayerAdjust[] DefaultLayerAdjust() => new[]
        {
            new LayerAdjust { coverStage = true, stageFocusY = 0.85f, scale = 1.4f },
            new LayerAdjust { onStage = true, stagePos = new Vector2(0.5f, 1f), stagePivot = new Vector2(0.5f, 1f), screenBlend = true },
            new LayerAdjust { onStage = true, stagePos = new Vector2(0.508f, 0.374f), stagePivot = new Vector2(0.5f, 0f) },
        };

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            for (int i = 0; i < subTabButtons.Length; i++)
            {
                var tab = (ResearchTab)i;
                subTabButtons[i].onClick.AddListener(() => SelectSubTab(tab));
            }
            if (buyManaButton != null) buyManaButton.onClick.AddListener(() => RequestTab(ShopTab.Trade));
            ApplyVisual();
        }

        public Button BuyManaButton => buyManaButton;

        public void SelectSubTab(ResearchTab tab)
        {
            Wire();
            current = tab;
            ApplyVisual();
            Redraw();
        }

        void ApplyVisual()
        {
            for (int i = 0; i < subTabButtons.Length; i++)
            {
                bool on = i == (int)current;
                if (i < subTabImages.Length && subTabImages[i] != null)
                    subTabImages[i].SetKey(on ? SkinKeys.SubtabSelected : SkinKeys.Subtab);
                if (i < subTabLabels.Length && subTabLabels[i] != null)
                    subTabLabels[i].color = on ? SelectedLabel : NormalLabel;
            }
        }

        public override void Refresh(GameSession s, ItemTable itemTable)
        {
            Wire();
            session = s;
            items = itemTable;
            Redraw();
        }

        void Redraw()
        {
            if (session == null) return;
            var board = session.ResearchBoard;

            if (manaIcon != null) manaIcon.SetKey(SkinKeys.Icon(ItemId.ManaStone));
            if (manaText != null) manaText.text = "<size=60%>보유 마석</size>  " + board.ManaStone + "<size=60%>개</size>"; // 숫자를 크게

            var rows = LabText.SortedForTab(board, current);
            for (int i = 0; i < rows.Count; i++)
            {
                if (i >= cards.Count)
                {
                    var card = Instantiate(cardPrefab, content);
                    card.ResearchRequested += OnResearchRequested;
                    cards.Add(card);
                }
                cards[i].gameObject.SetActive(true);
                cards[i].Set(rows[i]);
            }
            for (int i = rows.Count; i < cards.Count; i++) cards[i].gameObject.SetActive(false);
        }

        void OnResearchRequested(ResearchId id)
        {
            if (session == null) return;
            var board = session.ResearchBoard;
            var row = board.RowOf(id);
            var popup = ConfirmPopup.Instance;
            if (popup == null) return;
            popup.Show(LabText.Name(id), LabText.ConfirmBody(row, board.ManaStone), () => Commit(id), "확인");
        }

        void Commit(ResearchId id)
        {
            if (session == null) return;
            var result = session.Research(id);
            if (result.Ok) Toast.Show("연구 완료: " + LabText.Name(id));
            else
            {
                Toast.Show(UiText.ErrorText(result.Error));
                Redraw();
            }
        }
    }
}
