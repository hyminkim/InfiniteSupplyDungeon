using System.Collections.Generic;
using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation.Audio;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 거래 탭: 재료 5종(마석 포함) 매입 카드 + 총 매입 비용/창고 사용량 요약. <c>BuyDraft</c>의 줄을 그대로 그리고,
    /// 슬라이더 범위는 0 ~ (더 살 수 있는 남은 물량), 값은 세션이 골드·창고로 붙잡은 추가 매입 초안이다.
    /// 확정한 매입은 범위에서 빠지므로 확정 뒤 슬라이더는 다시 맨 왼쪽(0)에서 시작한다. 확정분은 캡션에 "(확정 n)"으로 보인다.
    /// </summary>
    public sealed class TradeTab : ShopTabView
    {
        [Tooltip("ShopCatalog.TradeMaterials 순서")]
        [SerializeField] QuantityCard[] cards;
        [SerializeField] SummaryBar summary;

        [Header("현물 | 선물 (선물 거래 해금 전에는 탭 바 자체를 숨긴다)")]
        [SerializeField] GameObject tabBar;
        [Tooltip("0 = 현물, 1 = 선물")]
        [SerializeField] Button[] modeButtons;
        [SerializeField] SkinImage[] modeImages;
        [SerializeField] TMP_Text[] modeLabels;
        [SerializeField] RectTransform spotRoot;
        [SerializeField] RectTransform futuresRoot;
        [Tooltip("선택한 품목 한 장만 보여 주는 선물 카드")]
        [SerializeField] FuturesCard futuresCard;
        [Header("선물 품목 칩 (FuturesBoard.Rows 순서: 선매입 4 → 선매도 4)")]
        [SerializeField] Button[] chipButtons;
        [SerializeField] SkinImage[] chipImages;
        [SerializeField] SkinImage[] chipIcons;
        [SerializeField] TMP_Text[] chipLabels;
        [Tooltip("진행 중인 계약이 있는 품목에 켜지는 점")]
        [SerializeField] GameObject[] chipMarkers;

        /// <summary>현물|선물 바 높이(캔버스 단위). 씬 빌더와 ShopOpsScreen(패널 높이 보정)이 같이 쓴다.</summary>
        public const float ModeBarHeight = 84f;
        static readonly Color SelectedLabel = UiColors.Ink; // 선택된 하위 탭 판이 밝은 주황이라 진한 글자
        static readonly Color NormalLabel = UiType.LabelColor.dark; // 선택 안 된 판은 어두운 회색

        bool futuresMode;
        bool barVisible;
        ItemId selectedItem = ItemId.IronOre; // 보기 상태일 뿐, 세션에 저장하지 않는다

        public bool IsFuturesMode => futuresMode;
        public bool IsTabBarVisible => barVisible;
        public Button[] ModeButtons => modeButtons;
        /// <summary>현물|선물 바가 보이면 그만큼 패널을 키워야 한다(ShopOpsScreen이 읽는다).</summary>
        public float ExtraPanelHeight => barVisible ? ModeBarHeight : 0f;
        public FuturesCard FuturesCard => futuresCard;
        public Button[] ChipButtons => chipButtons;
        public ItemId SelectedItem => selectedItem;

        GameSession session;
        ItemTable items;
        bool wired;

        /// <summary>카드 목록의 보이는 영역(스크롤 뷰포트)과 첫 카드·요약 줄(튜토리얼 하이라이트용).</summary>
        public RectTransform CardListRect => cards != null && cards.Length > 0 && cards[0] != null ? cards[0].transform.parent.parent as RectTransform : null;
        public QuantityCard FirstCard => cards != null && cards.Length > 0 ? cards[0] : null;
        public SummaryBar Summary => summary;

        public override string IllustrationKey => SkinKeys.IllustTrade;

        const int CustomerSalt = 104729; // 손님 고르기용 salt(배우 포즈 salt와 겹치지 않게)
        int customerIndex; // 오늘 나올 손님(DailyPick)

        // 시세 장면(배경 / 점원 / 카운터 전경 / 손님). 점원 키는 기본(시작) 포즈의 0번 프레임이고, 이후는 LayerAnimator가 바꾼다.
        // 손님은 날짜로 하루 한 명 정해진다(DailyPick, 같은 날엔 그대로).
        public override string[] IllustrationLayerKeys =>
            new[] { SkinKeys.IllustInfoBack, ClerkPoses[0][0], SkinKeys.IllustInfoFore, SkinKeys.IllustInfoCustomer[customerIndex] };

        // 점원 포즈: B = 턱 괴기(3프레임), A(2프레임). 하루 한 포즈가 날짜로 정해진다(LayerAnimator.SetDay).
        static readonly string[][] ClerkPoses = { SkinKeys.IllustInfoClerkB, SkinKeys.IllustInfoClerkA };

        static readonly LayerActor[] ClerkActors =
        {
            new LayerActor { layer = 1, poses = ClerkPoses, mode = LayerActorMode.Blink },
        };

        public override LayerActor[] IllustrationActors => ClerkActors;

        // 자리값은 디자이너 예시(information_예시.png)에서 스프라이트를 찾아 잰 값이다(배경 1500x1042 기준, 아래-왼쪽 원점).
        // 0 = 배경(화면 폭의 1.4배로 확대, 예시와 같은 틀), 1 = 점원(발밑 가운데), 2 = 카운터 전경(오른쪽 아래 모서리), 3 = 손님(발밑 가운데, 아래는 잘린다).
        protected override LayerAdjust[] DefaultLayerAdjust() => new[]
        {
            new LayerAdjust { coverStage = true, stageFocusY = 0.70f, scale = 1.4f },
            new LayerAdjust { onStage = true, stagePos = new Vector2(0.649f, 0.238f), stagePivot = new Vector2(0.5f, 0f) },
            new LayerAdjust { onStage = true, stagePos = new Vector2(1f, 0.26f), stagePivot = new Vector2(1f, 0f) },
            new LayerAdjust { onStage = true, stagePos = new Vector2(0.279f, 0.034f), stagePivot = new Vector2(0.5f, 0f) },
        };

        public override float IllustrationFocusY => 0.85f;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            for (int i = 0; i < cards.Length && i < ShopCatalog.TradeMaterials.Count; i++)
            {
                var material = ShopCatalog.TradeMaterials[i];
                cards[i].ValueRequested += v => OnValue(material, v);
                cards[i].MaxRequested += () => OnMax(material);
            }
            if (summary != null) summary.CtaButton.onClick.AddListener(OnCta);

            if (modeButtons != null)
                for (int i = 0; i < modeButtons.Length; i++)
                {
                    bool futures = i == 1;
                    modeButtons[i].onClick.AddListener(() => SetFuturesMode(futures));
                }
            if (futuresCard != null)
            {
                futuresCard.LeverageRequested += OnFuturesLeverage;
                futuresCard.TermRequested += OnFuturesTerm;
                futuresCard.QuantityRequested += OnFuturesQuantity;
                futuresCard.ContractRequested += OnFuturesContract;
            }
            if (chipButtons != null)
                for (int i = 0; i < chipButtons.Length; i++)
                {
                    int index = i;
                    chipButtons[i].onClick.AddListener(() => SelectChip(index));
                }
        }

        void SelectChip(int index)
        {
            var board = session != null ? session.FuturesBoard : null;
            if (board == null || index < 0 || index >= board.Rows.Count) return;
            selectedItem = board.Rows[index].Item;
            Redraw();
        }

        /// <summary>현물(false) / 선물(true) 보기를 고른다. 선물 거래가 해금되지 않았으면 현물로 둔다.</summary>
        public void SetFuturesMode(bool on)
        {
            Wire();
            futuresMode = on && barVisible;
            ApplyMode();
            Redraw();
        }

        void ApplyMode()
        {
            if (tabBar != null) tabBar.SetActive(barVisible);
            float inset = barVisible ? ModeBarHeight : 0f;
            if (spotRoot != null)
            {
                spotRoot.gameObject.SetActive(!futuresMode);
                spotRoot.offsetMax = new Vector2(0f, -inset);
            }
            if (futuresRoot != null)
            {
                futuresRoot.gameObject.SetActive(futuresMode);
                futuresRoot.offsetMax = new Vector2(0f, -inset);
            }
            if (modeImages != null)
                for (int i = 0; i < modeImages.Length; i++)
                    if (modeImages[i] != null) modeImages[i].SetKey((i == 1) == futuresMode ? SkinKeys.SubtabSelected : SkinKeys.Subtab);
            if (modeLabels != null)
                for (int i = 0; i < modeLabels.Length; i++)
                    if (modeLabels[i] != null) modeLabels[i].color = (i == 1) == futuresMode ? SelectedLabel : NormalLabel;
        }

        // ── 선물 카드 요청 ──────────────────────────────────────

        FuturesRow SelectedRow() => session.FuturesBoard.RowOf(selectedItem);

        void OnFuturesLeverage(int value)
        {
            if (session == null) return;
            var result = session.SetFuturesLeverage(selectedItem, value);
            if (!result.Ok) Toast.Show(UiText.ErrorText(result.Error));
            Redraw();
        }

        void OnFuturesTerm(int value)
        {
            if (session == null) return;
            var result = session.SetFuturesTerm(selectedItem, value);
            if (!result.Ok) Toast.Show(UiText.ErrorText(result.Error));
            Redraw();
        }

        void OnFuturesQuantity(int value)
        {
            if (session == null) return;
            var result = session.SetFuturesQuantity(selectedItem, value);
            if (!result.Ok) Toast.Show(UiText.ErrorText(result.Error));
            Redraw();
        }

        void OnFuturesContract()
        {
            if (session == null) return;
            var row = SelectedRow();
            if (!row.CanConfirm) return;
            var popup = ConfirmPopup.Instance;
            if (popup == null) return;

            string name = NameOf(items, row.Item);
            string body = FuturesText.ConfirmBody(name, row.Type, row.Quantity, row.ContractPrice, row.Term, row.Margin, row.Fee,
                row.ContractAmount, row.Leverage10, session.Day);
            var item = row.Item;
            var type = row.Type;
            popup.Show(FuturesText.ConfirmTitle, body, () => ConfirmFutures(item, type, name), FuturesText.SignText, true,
                SoundKeys.SfxClick, FuturesText.DeclineText);
        }

        void ConfirmFutures(Domain.ItemId item, Domain.FuturesType type, string name)
        {
            if (session == null) return;
            var result = session.ConfirmFutures(item);
            if (result.Ok) Toast.Show(FuturesText.Name(name, type) + " 계약을 맺었습니다");
            else Toast.Show(UiText.ErrorText(result.Error));
            Redraw();
        }

        void OnValue(ItemId material, int value)
        {
            if (session == null) return;
            // 카드 값 = 더 사는 초안(확정분은 범위에서 이미 빠졌다).
            var result = session.SetBuy(material, System.Math.Max(0, value));
            if (!result.Ok) Fail(result);
        }

        void OnMax(ItemId material)
        {
            if (session == null) return;
            var result = session.SetBuyMax(material);
            if (!result.Ok) Fail(result);
        }

        void Fail(CommandResult result)
        {
            Toast.Show(UiText.ErrorText(result.Error));
            Redraw();
        }

        public override void Refresh(GameSession s, ItemTable itemTable)
        {
            Wire();
            session = s;
            items = itemTable;
            if (s != null)
            {
                int index = DailyPick.Index(s.Day, CustomerSalt, SkinKeys.IllustInfoCustomer.Length);
                if (index != customerIndex)
                {
                    customerIndex = index;
                    RaiseIllustrationChanged(); // 날이 바뀌면 손님 키가 달라지므로 화면이 키를 다시 적용한다
                }
            }
            Redraw();
        }

        void Redraw()
        {
            if (session == null) return;
            RedrawFutures();
            var draft = session.BuyDraft;
            var quote = session.Quote;
            var craft = session.CraftDraft;
            if (draft == null || quote == null) return;

            for (int i = 0; i < cards.Length && i < ShopCatalog.TradeMaterials.Count; i++)
            {
                var material = ShopCatalog.TradeMaterials[i];
                var line = draft.LineOf(material);
                var row = quote.RowOf(material);
                var card = cards[i];

                card.Configure(SkinKeys.Tile(material), NameOf(items, material));
                card.SetInfoLines("시세", UiText.GoldSpaced(line.Price), "남은 물량", line.AvailableToBuy.ToString());
                card.SetDelta(row.Delta);
                card.SetNote(RecipeNote(material, quote, craft));
                card.HideMiddle();
                card.SetCaption(line.Confirmed > 0 ? "매입 수량 (확정 " + line.Confirmed + ")" : "매입 수량");
                card.SetRange(line.AvailableToBuy, 1);
                card.SetValue(line.Quantity);
                card.HideFooter();
            }

            if (summary != null)
            {
                float fill = draft.WarehouseCapacity > 0 ? draft.WarehouseUsedAfter / (float)draft.WarehouseCapacity : 0f;
                summary.SetLeft("총 매입 비용", UiText.GoldSpaced(draft.TotalCost), true);
                summary.SetMiddle(SkinKeys.IconTopbarWarehouse, "구매 후 창고",
                    draft.WarehouseUsedAfter + " / " + draft.WarehouseCapacity, fill, fill >= 0.9f);
                summary.SetCta("매입 확정 →");
                summary.SetCtaInteractable(draft.CanConfirm.Ok);
            }
        }

        /// <summary>UX-008: "→ 철검 4,936 G"(이 재료로 만드는 완제품과 오늘 판매가). 레시피가 없는 재료(마석)는 빈 글자.</summary>
        string RecipeNote(ItemId material, QuoteBoard quote, CraftPreview craft)
        {
            if (craft == null) return "";
            foreach (var recipe in craft.Lines)
            {
                if (recipe.Material != material) continue;
                var product = quote.RowOf(recipe.Product);
                return RecipeNoteText(NameOf(items, recipe.Product), product.Price);
            }
            return "";
        }

        public static string RecipeNoteText(string productName, int price) => "→ " + productName + " " + UiText.GoldSpaced(price);

        void RedrawFutures()
        {
            var board = session.FuturesBoard;
            bool unlocked = board != null && board.IsUnlocked;
            if (unlocked != barVisible || (!unlocked && futuresMode))
            {
                barVisible = unlocked;
                if (!unlocked) futuresMode = false;
                ApplyMode();
            }
            if (!unlocked || !futuresMode) return;

            for (int i = 0; i < board.Rows.Count; i++)
            {
                var row = board.Rows[i];
                bool selected = row.Item == selectedItem;
                if (chipImages != null && i < chipImages.Length && chipImages[i] != null)
                    chipImages[i].SetKey(selected ? SkinKeys.SubtabSelected : SkinKeys.Subtab);
                if (chipIcons != null && i < chipIcons.Length && chipIcons[i] != null) chipIcons[i].SetKey(SkinKeys.Tile(row.Item));
                if (chipLabels != null && i < chipLabels.Length && chipLabels[i] != null)
                {
                    chipLabels[i].text = NameOf(items, row.Item);
                    chipLabels[i].color = selected ? SelectedLabel : NormalLabel;
                }
                if (chipMarkers != null && i < chipMarkers.Length && chipMarkers[i] != null) chipMarkers[i].SetActive(row.HasActiveContract);
            }
            if (futuresCard != null)
            {
                var current = board.RowOf(selectedItem);
                futuresCard.Configure(NameOf(items, current.Item), board, current, SkinKeys.Tile(current.Item));
            }
        }

        void OnCta()
        {
            if (session == null) return;
            var draft = session.BuyDraft;
            if (draft == null || !draft.CanConfirm.Ok) return;

            // UX-014: 확인 창 없이 곧바로 확정한다. 다만 매입 뒤 소지금이 수리비보다 모자라게 되면(UX-013) 경고 줄이 달린 확인 창을 거친다.
            string warning = UiText.RepairWarningLine(session.Shop.Gold - draft.TotalCost, session.Shop.Warehouse.RepairCost);
            var popup = ConfirmPopup.Instance;
            if (warning.Length == 0 || popup == null)
            {
                ConfirmBuy();
                return;
            }

            // UI-029: 품목마다 아이콘 + "이름 N개 — 값"
            var lines = new List<ConfirmLine>();
            foreach (var line in draft.Lines)
                if (line.Quantity > 0)
                    lines.Add(new ConfirmLine(SkinKeys.Icon(line.Material), NameOf(items, line.Material) + " " + line.Quantity + "개 — " + UiText.GoldSpaced(line.Cost)));
            string tail = "<b>총 " + UiText.GoldSpaced(draft.TotalCost) + "</b>\n\n매입 후에는 되돌릴 수 없습니다." + warning;
            popup.Show("매입 확인", "", ConfirmBuy, lines: lines, tail: tail);
        }

        void ConfirmBuy()
        {
            if (session == null) return;
            var result = session.ConfirmBuy();
            if (result.Ok) RequestTab(ShopTab.Workshop);
            else Toast.Show(UiText.ErrorText(result.Error));
        }
    }
}
