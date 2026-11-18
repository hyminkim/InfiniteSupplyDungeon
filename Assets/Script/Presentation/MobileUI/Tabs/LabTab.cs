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

        public override string IllustrationKey => SkinKeys.IllustLab;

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
            ApplyVisual();
        }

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
