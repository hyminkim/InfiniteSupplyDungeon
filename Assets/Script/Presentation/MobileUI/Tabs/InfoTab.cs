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
    }

    /// <summary>정보 탭의 하위 패널(시장 가격 공시·길드 게시판)이 따르는 공통 바탕.</summary>
    public abstract class InfoPanel : MonoBehaviour
    {
        public abstract void Refresh(GameSession session, ItemTable items);
    }

    /// <summary>
    /// 정보 탭: 위쪽 하위 탭 바(시장 가격 공시 | 길드 게시판)와 하위 패널 2개.
    /// 일러스트 키는 하위 탭을 따라간다(시세 = illust_quote, 게시판 = illust_rumour).
    /// 하루가 시작되면 ShopOpsScreen이 <see cref="SelectSubTab"/>으로 시장 가격 공시를 골라 준다.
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
        public Button[] SubTabButtons => subTabButtons;

        public override string IllustrationKey
        {
            get
            {
                switch (current)
                {
                    case InfoSubTab.Quote: return SkinKeys.IllustQuote;
                    case InfoSubTab.Board: return SkinKeys.IllustRumour;
                    default: return SkinKeys.IllustInfo;
                }
            }
        }

        // 시세 = 거래 레이어 아트, 게시판 = 길드 레이어 아트(벽 / 게시판 / 길드장).
        public override string[] IllustrationLayerKeys =>
            current == InfoSubTab.Board
                ? new[] { SkinKeys.IllustRumourBack, SkinKeys.IllustRumourMid, SkinKeys.IllustRumourFore }
                : new[] { SkinKeys.IllustTradeBack, SkinKeys.IllustTradeMid, SkinKeys.IllustTradeFore };

        // 시세: 전경만 가로로 늘리고 살짝 내린다(비율 값이라 화면 비율이 달라도 같은 모양).
        // 게시판: 전경(길드장)은 화면 오른쪽에 붙이고, 게시판 높이보다 조금 크게 키운다.
        static readonly LayerAdjust[] QuoteAdjust =
            { new LayerAdjust(), new LayerAdjust(), new LayerAdjust { scale = 2.5f, scaleX = 0.8f, offset = new Vector2(0, -0.03f) } };

        static readonly LayerAdjust[] BoardAdjust =
            { new LayerAdjust(), new LayerAdjust(), new LayerAdjust { pinRight = true, scale = 1.2f } };

        public override LayerAdjust[] IllustrationLayerAdjust => current == InfoSubTab.Board ? BoardAdjust : QuoteAdjust;

        public override float IllustrationFocusY => current == InfoSubTab.Board ? 0.5f : 0.85f;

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
            if (panels[(int)current] != null) panels[(int)current].Refresh(session, items);
        }
    }
}
