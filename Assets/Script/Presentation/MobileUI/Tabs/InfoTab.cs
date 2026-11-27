using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>정보 탭 안의 하위 탭. 순서가 하위 탭 바의 순서와 같다.</summary>
    public enum InfoSubTab
    {
        Quote,
        Board,
        /// <summary>진행 중인 선물 계약 목록. 선물 거래 해금 전에는 버튼을 숨긴다.</summary>
        Contract,
    }

    /// <summary>정보 탭의 하위 패널(오늘의 시세·길드 게시판·계약)이 따르는 공통 바탕.</summary>
    public abstract class InfoPanel : MonoBehaviour
    {
        public abstract void Refresh(GameSession session, ItemTable items);
    }

    /// <summary>
    /// 정보 탭: 위쪽 하위 탭 바(오늘의 시세 | 길드 게시판 | 계약)와 하위 패널 3개. 계약 탭은 선물 거래 해금 후에만 보인다.
    /// 일러스트는 하위 탭과 무관하게 게시판 장면 한 장이다.
    /// 하루가 시작되면 ShopOpsScreen이 <see cref="SelectSubTab"/>으로 오늘의 시세를 골라 준다.
    /// </summary>
    public sealed class InfoTab : ShopTabView
    {
        static readonly Color SelectedLabel = new Color32(0xFF, 0xE2, 0x9A, 0xFF);
        static readonly Color NormalLabel = new Color32(0xB8, 0xA6, 0x84, 0xFF);

        [Tooltip("InfoSubTab 순서")]
        [SerializeField] Button[] subTabButtons;
        [SerializeField] SkinImage[] subTabImages;
        [SerializeField] TMP_Text[] subTabLabels;
        [SerializeField] InfoPanel[] panels;

        InfoSubTab current = InfoSubTab.Quote;
        GameSession session;
        ItemTable items;
        bool wired;

        public InfoSubTab CurrentSubTab => current;
        /// <summary>시세 표(튜토리얼 하이라이트용). 없으면 null.</summary>
        public RectTransform QuoteTableRect => panels != null && panels.Length > 0 && panels[0] is QuotePanel quote ? quote.TableRect : null;
        /// <summary>길드 게시판 패널(튜토리얼 하이라이트용). 없으면 null.</summary>
        public RectTransform BoardRect => panels != null && panels.Length > (int)InfoSubTab.Board && panels[(int)InfoSubTab.Board] != null
            ? panels[(int)InfoSubTab.Board].transform as RectTransform : null;
        public Button[] SubTabButtons => subTabButtons;
        public InfoPanel[] Panels => panels;

        // 계약 탭은 전용 그림이 없어 게시판 그림을 쓴다. 시세 그림은 거래 탭으로 옮겼다.
        public override string IllustrationKey => SkinKeys.IllustRumour;

        // 두 하위 탭 모두 게시판 장면 한 장만 쓴다. 640x480(4:3)을 coverStage로 폭을 꽉 채워 게시판 전체 폭이 보이게 하고(stageFocusY 0.7 = 게시판 중심이 보이는 창 가운데),
        // 길드장 전경 레이어는 뺐다.
        public override string[] IllustrationLayerKeys { get; } = new[] { SkinKeys.IllustBoardScene };

        static readonly LayerAdjust[] BoardAdjust = { new LayerAdjust { coverStage = true, stageFocusY = 0.7f } };

        public override LayerAdjust[] IllustrationLayerAdjust => BoardAdjust;

        public override float IllustrationFocusY => 0.5f;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            for (int i = 0; i < subTabButtons.Length; i++)
            {
                var tab = (InfoSubTab)i;
                subTabButtons[i].onClick.AddListener(() => SelectSubTab(tab));
            }
            ApplyVisual();
        }

        public void SelectSubTab(InfoSubTab tab)
        {
            Wire();
            bool changed = tab != current;
            current = tab;
            ApplyVisual();
            if (session != null && panels[(int)current] != null) panels[(int)current].Refresh(session, items);
            if (changed) RaiseIllustrationChanged();
        }

        void ApplyVisual()
        {
            for (int i = 0; i < panels.Length; i++)
            {
                bool on = i == (int)current;
                if (panels[i] != null) panels[i].gameObject.SetActive(on);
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
            if (s != null)
            {
                bool unlocked = s.FuturesBoard.IsUnlocked;
                int contract = (int)InfoSubTab.Contract;
                if (contract < subTabButtons.Length && subTabButtons[contract] != null)
                    subTabButtons[contract].gameObject.SetActive(unlocked);
                if (!unlocked && current == InfoSubTab.Contract) SelectSubTab(InfoSubTab.Quote);
            }
            if (panels[(int)current] != null) panels[(int)current].Refresh(session, items);
        }
    }
}
