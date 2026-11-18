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

    /// <summary>정보 탭의 하위 패널(시장 가격 공시·길드 게시판·계약)이 따르는 공통 바탕.</summary>
    public abstract class InfoPanel : MonoBehaviour
    {
        public abstract void Refresh(GameSession session, ItemTable items);
    }

    /// <summary>
    /// 정보 탭: 위쪽 하위 탭 바(시장 가격 공시 | 길드 게시판 | 계약)와 하위 패널 3개. 계약 탭은 선물 거래 해금 후에만 보인다.
    /// 일러스트 키는 하위 탭을 따라간다(시세 = 정보 v2 레이어, 게시판·계약 = 길드 레이어).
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

        const int CustomerSalt = 104729; // 손님 고르기용 salt(배우 포즈 salt와 겹치지 않게)

        InfoSubTab current = InfoSubTab.Quote;
        int customerIndex; // 오늘 나올 손님(DailyPick)
        GameSession session;
        ItemTable items;
        bool wired;

        public InfoSubTab CurrentSubTab => current;
        /// <summary>시세 표(튜토리얼 하이라이트용). 없으면 null.</summary>
        public RectTransform QuoteTableRect => panels != null && panels.Length > 0 && panels[0] is QuotePanel quote ? quote.TableRect : null;
        public Button[] SubTabButtons => subTabButtons;
        public InfoPanel[] Panels => panels;

        public override string IllustrationKey
        {
            get
            {
                switch (current)
                {
                    case InfoSubTab.Quote: return SkinKeys.IllustQuote;
                    case InfoSubTab.Board:
                    case InfoSubTab.Contract: return SkinKeys.IllustRumour; // 계약 탭은 전용 그림이 없어 게시판 그림을 쓴다

                    default: return SkinKeys.IllustInfo;
                }
            }
        }

        // 시세 = 정보 v2 레이어 아트(배경 / 점원 / 카운터 전경 / 손님), 게시판 = 길드 레이어 아트(벽 / 게시판 / 길드장).
        // 점원 키는 기본(시작) 포즈의 0번 프레임이고, 이후는 LayerAnimator가 바꾼다. 손님은 날짜로 하루 한 명 정해진다(DailyPick, 같은 날엔 그대로).
        public override string[] IllustrationLayerKeys =>
            current != InfoSubTab.Quote
                ? new[] { SkinKeys.IllustBoardScene, SkinKeys.IllustRumourFore }
                : new[] { SkinKeys.IllustInfoBack, QuoteClerkPoses[0][0], SkinKeys.IllustInfoFore, SkinKeys.IllustInfoCustomer[customerIndex] };

        // 점원 포즈: B = 턱 괴기(3프레임), A(2프레임). 하루 한 포즈가 날짜로 정해진다(LayerAnimator.SetDay).
        static readonly string[][] QuoteClerkPoses = { SkinKeys.IllustInfoClerkB, SkinKeys.IllustInfoClerkA };

        static readonly LayerActor[] QuoteActors =
        {
            new LayerActor { layer = 1, poses = QuoteClerkPoses, mode = LayerActorMode.Blink },
        };

        public override LayerActor[] IllustrationActors => current == InfoSubTab.Quote ? QuoteActors : null;

        // 시세: 자리값은 디자이너 예시(information_예시.png)에서 스프라이트를 찾아 잰 값이다(배경 1500x1042 기준, 아래-왼쪽 원점).
        // 0 = 배경(화면 폭의 1.4배로 확대, 예시와 같은 틀), 1 = 점원(발밑 가운데), 2 = 카운터 전경(오른쪽 아래 모서리), 3 = 손님(발밑 가운데, 아래는 잘린다).
        // 게시판: 전경(길드장)은 화면 오른쪽에 붙이고, 게시판 높이보다 조금 크게 키운다.
        static readonly LayerAdjust[] QuoteAdjust =
        {
            new LayerAdjust { coverStage = true, stageFocusY = 0.70f, scale = 1.4f },
            new LayerAdjust { onStage = true, stagePos = new Vector2(0.649f, 0.238f), stagePivot = new Vector2(0.5f, 0f) },
            new LayerAdjust { onStage = true, stagePos = new Vector2(1f, 0.26f), stagePivot = new Vector2(1f, 0f) },
            new LayerAdjust { onStage = true, stagePos = new Vector2(0.279f, 0.034f), stagePivot = new Vector2(0.5f, 0f) },
        };

        // 게시판 장면(640x480, 4:3)은 coverStage로 폭을 꽉 채워 게시판 전체 폭이 보이게 하고(stageFocusY 0.7 = 게시판 중심이 보이는 창 가운데),
        // 길드장(1024x1536)은 오른쪽 아래에 작게 세워 게시판 대부분을 가리지 않게 한다.
        static readonly LayerAdjust[] BoardAdjust =
            { new LayerAdjust { coverStage = true, stageFocusY = 0.7f }, new LayerAdjust { pinRight = true, scale = 0.42f, offset = new Vector2(0.05f, 0f) } };

        public override LayerAdjust[] IllustrationLayerAdjust => current != InfoSubTab.Quote ? BoardAdjust : QuoteAdjust;

        public override float IllustrationFocusY => current != InfoSubTab.Quote ? 0.5f : 0.85f;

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

                int index = DailyPick.Index(s.Day, CustomerSalt, SkinKeys.IllustInfoCustomer.Length);
                if (index != customerIndex)
                {
                    customerIndex = index;
                    RaiseIllustrationChanged(); // 날이 바뀌면 손님 키가 달라지므로 화면이 키를 다시 적용한다
                }
            }
            if (panels[(int)current] != null) panels[(int)current].Refresh(session, items);
        }
    }
}
