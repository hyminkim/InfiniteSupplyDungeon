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
        /// <summary>모험가 보급률과 지금 던전의 원정 기록(UX-006).</summary>
        Dungeon,
        /// <summary>진행 중인 선물 계약 목록. 선물 거래 해금 전에는 버튼을 숨긴다.</summary>
        Contract,
    }

    /// <summary>정보 탭의 하위 패널(오늘의 시세·길드 게시판·계약)이 따르는 공통 바탕.</summary>
    public abstract class InfoPanel : MonoBehaviour
    {
        public abstract void Refresh(GameSession session, ItemTable items);
    }

    /// <summary>
    /// 정보 탭: 위쪽 하위 탭 바(시세 | 소문 | 던전 | 계약)와 하위 패널 4개. 계약 탭은 선물 거래 해금 후에만 보인다.
    /// 일러스트: 오늘의 시세 = 상점 배경 + 점원 레이어, 길드 게시판·던전·계약 = 게시판 장면 한 장(던전 하위 탭도 같은 헤더 일러스트를 쓴다).
    /// 하루가 시작되면 ShopOpsScreen이 <see cref="SelectSubTab"/>으로 오늘의 시세를 골라 준다.
    /// </summary>
    public sealed class InfoTab : ShopTabView
    {
        static readonly Color SelectedLabel = UiColors.Ink; // 선택된 하위 탭 판이 밝은 주황이라 진한 글자
        static readonly Color NormalLabel = UiType.LabelColor.dark; // 선택 안 된 판은 어두운 회색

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
        /// <summary>던전 하위 패널(튜토리얼 하이라이트용). 없으면 null.</summary>
        public RectTransform DungeonRect => panels != null && panels.Length > (int)InfoSubTab.Dungeon && panels[(int)InfoSubTab.Dungeon] != null
            ? panels[(int)InfoSubTab.Dungeon].transform as RectTransform : null;
        public Button[] SubTabButtons => subTabButtons;
        public InfoPanel[] Panels => panels;

        // 계약 탭은 전용 그림이 없어 게시판 그림을 쓴다. 시세 그림은 거래 탭으로 옮겼다.
        public override string IllustrationKey => SkinKeys.IllustRumour;

        // 오늘의 시세: 상점 배경(0번 기본값 = 일러스트 영역 전체 cover·중앙 피벗) 위에 같은 크기의 점원 레이어를 그대로 포갠다(matchBack).
        static readonly string[] MarketKeys = { SkinKeys.IllustMarketBack, SkinKeys.IllustMarketClerk };
        // 플레이 모드에서 인스펙터(InfoTab > Market Adjust)로 바로 만져 볼 수 있다. 0 = 배경, 1 = 점원. 비어 있으면 아래 코드 기본값으로 채운다.
        [Tooltip("오늘의 시세 레이어 조정(0 = 배경, 1 = 점원). 점원의 offset(영역 대비 비율, +x 오른쪽 +y 위)과 scale을 만져 위치를 맞춘다. 마음에 드는 값은 MarketDefault에 옮긴다.")]
        [SerializeField] LayerAdjust[] marketAdjust;

        // 배경 피벗 0.7: 그림을 조금 내려 위쪽(상단 바에 가리던 부분)이 더 보이게 한다. 점원은 배경을 그대로 따라간다.
        static LayerAdjust[] MarketDefault() => new[] { new LayerAdjust { coverPivotY = 0.7f }, new LayerAdjust { matchBack = true, scale = 0.8f, offset = new Vector2(0f, -0.1f) } };

        LayerAdjust[] MarketAdjust
        {
            get
            {
                if (marketAdjust == null || marketAdjust.Length < 2) marketAdjust = MarketDefault();
                return marketAdjust;
            }
        }

        // 길드 게시판·계약: 게시판 장면 한 장. 640x480(4:3)을 coverStage로 폭을 꽉 채워 게시판 전체 폭이 보이게 하고(stageFocusY 0.7 = 게시판 중심이 보이는 창 가운데),
        // 길드장 전경 레이어는 뺐다.
        static readonly string[] BoardKeys = { SkinKeys.IllustBoardScene };
        static readonly LayerAdjust[] BoardAdjust = { new LayerAdjust { coverStage = true, stageFocusY = 0.7f } };

        // 던전: 게시판 앞 모험가 장면 한 장(1340x748). 폭을 꽉 채우고 세로 가운데를 보인다.
        static readonly string[] DungeonKeys = { SkinKeys.IllustDungeonNotice };
        static readonly LayerAdjust[] DungeonAdjust = { new LayerAdjust { coverStage = true, stageFocusY = 0.5f } };

        public override string[] IllustrationLayerKeys => current switch
        {
            InfoSubTab.Quote => MarketKeys,
            InfoSubTab.Dungeon => DungeonKeys,
            _ => BoardKeys,
        };

        public override LayerAdjust[] IllustrationLayerAdjust => current switch
        {
            InfoSubTab.Quote => MarketAdjust,
            InfoSubTab.Dungeon => DungeonAdjust,
            _ => BoardAdjust,
        };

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
