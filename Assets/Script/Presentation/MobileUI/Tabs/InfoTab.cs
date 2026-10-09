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
        Disclosure,
        Quote,
        Board,
        Morning,
    }

    /// <summary>정보 탭의 하위 패널(정보공개·시장 가격 공시·길드 게시판·아침 결과)이 따르는 공통 바탕.</summary>
    public abstract class InfoPanel : MonoBehaviour
    {
        public abstract void Refresh(GameSession session, ItemTable items, EventTable events);
    }

    /// <summary>
    /// 정보 탭: 위쪽 하위 탭 바(정보공개 | 시장 가격 공시 | 길드 게시판 | 아침 결과)와 하위 패널 4개.
    /// 일러스트 키는 하위 탭을 따라간다(정보공개·아침 결과 = illust_info, 시세 = illust_quote, 게시판 = illust_rumour).
    /// 하루가 시작되면 ShopOpsScreen이 <see cref="SelectSubTab"/>으로 아침 결과/정보공개를 골라 준다.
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

        InfoSubTab current = InfoSubTab.Disclosure;
        GameSession session;
        ItemTable items;
        EventTable events;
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
            if (session != null && panels[(int)current] != null) panels[(int)current].Refresh(session, items, events);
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

        public override void Refresh(GameSession s, ItemTable itemTable, EventTable eventTable)
        {
            Wire();
            session = s;
            items = itemTable;
            events = eventTable;
            if (panels[(int)current] != null) panels[(int)current].Refresh(session, items, events);
        }
    }
}
