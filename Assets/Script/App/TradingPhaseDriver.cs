using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// 구입/판매 페이즈를 **혼자서** 돌려보기 위한 임시 드라이버.
    ///
    /// App 계층 — Data와 Domain과 Presentation을 전부 참조할 수 있는 조립 지점(composition root).
    ///
    /// ⚠️ **이 클래스는 임시다.** 기획 답변(시세 결정 공식 · 모험가 모델 · 전투 판정)이 오면
    /// 아래 <see cref="SimulateNight"/> / <see cref="MakeQuote"/>를 Domain의 `EconomySimulation.AdvanceDay`로
    /// 승격시키고 이 클래스는 `GameManager` + `IDayPhase`로 대체한다. 지금 `GameManager`를 만들면
    /// 미확정 도메인 클래스 4개를 추측으로 스텁하게 되므로 일부러 미룬다.
    /// (판단 근거: `Docs/스크립트_구조_평가.md` §5-2)
    ///
    /// 씬 배치: 빈 GameObject 하나에 붙이고 인스펙터에서 전부 연결한다.
    /// </summary>
    public class TradingPhaseDriver : MonoBehaviour
    {
        [Header("데이터 테이블")]
        [SerializeField] ItemTable itemTable;
        [SerializeField] RecipeTable recipeTable;

        [Header("패널")]
        [SerializeField] TradePanel buyPanel;
        [SerializeField] TradePanel sellPanel;

        [Header("헤더")]
        [SerializeField] TMP_Text dayText;
        [SerializeField] Button decideButton;

        [Header("임시 초기값 — 기획서 §5.3 샘플 수치")]
        [SerializeField] int startingDay = 42;
        [SerializeField] int startingGold = 145200;
        [SerializeField] int storageCapacity = 100;
        [SerializeField] int stallCapacity = 20;
        [SerializeField] int workshopCapacity = 20;

        [Header("재현성")]
        [Tooltip("밸런싱 재현을 위해 난수는 반드시 시드 고정 (프로젝트_개요 §11-4). UnityEngine.Random을 쓰면 안 된다.")]
        [SerializeField] int randomSeed = 20260911;

        ShopState shop;
        PlayerOrder order;
        DailyQuote quote;
        System.Random rng;
        int day;

        // 기획서 §5.3 Day 42 화면의 값. MarketModel이 생기면 전부 거기서 나온다.
        static readonly int[] BasePrice = { 45, 32, 15, 1200, 800, 50 };
        static readonly int[] BaseStock = { 80, 40, 12, 0, 0, 0 };

        void Start()
        {
            if (!ValidateReferences()) return;

            rng = new System.Random(randomSeed);
            day = startingDay;

            shop = new ShopState(startingGold, storageCapacity, stallCapacity, workshopCapacity,
                                 recipeTable.ToCraftingRecipes());
            order = new PlayerOrder();

            // 첫날부터 진열할 물건이 있어야 판매 패널을 만져볼 수 있다. 임시 초기 재고.
            shop.Buy(ItemId.IronSword, 5, 0);
            shop.Buy(ItemId.Potion, 10, 0);

            // 패널 생성 전에 주문이 매대와 동기화되어 있어야 한다 — 아니면 첫 프레임에
            // "모든 완제품 목표 0"이 매대를 비우라는 주문으로 읽힌다.
            shop.ResetOrder(order);

            quote = MakeQuote(day);

            SetupPanel(buyPanel);
            SetupPanel(sellPanel);

            if (decideButton != null) decideButton.onClick.AddListener(OnDecide);

            RefreshAll();
        }

        void OnDestroy()
        {
            if (buyPanel != null) buyPanel.OrderChanged -= RefreshAll;
            if (sellPanel != null) sellPanel.OrderChanged -= RefreshAll;
            if (decideButton != null) decideButton.onClick.RemoveListener(OnDecide);
        }

        bool ValidateReferences()
        {
            if (recipeTable == null)
            {
                Debug.LogError($"[{name}] RecipeTable이 연결되지 않았다. ShopState를 만들 수 없다.", this);
                enabled = false;
                return false;
            }

            if (itemTable == null)
                Debug.LogWarning($"[{name}] ItemTable이 없다. 품목 이름이 enum 이름으로 표시된다.", this);

            return true;
        }

        void SetupPanel(TradePanel panel)
        {
            if (panel == null) return;

            panel.Initialize(shop, order);
            panel.SetQuote(quote);
            panel.OrderChanged += RefreshAll;
        }

        // ── ③영업 확정 ──────────────────────────────────────────

        void OnDecide()
        {
            var preview = shop.Preview(order, quote);
            if (!preview.IsValid)
            {
                Debug.LogWarning($"[{name}] 적용할 수 없는 주문 — {preview}", this);
                return;
            }

            shop.Apply(order, quote);   // 매입 + 진열 확정

            SimulateNight();            // ④저녁 + ⑤밤 (임시 스텁)

            // ⚠️ ResetOrder는 반드시 밤이 **끝난 뒤**다. Apply 직후에 부르면 저녁 판매 전 매대 수량이
            //    목표로 박히고, 밤에 팔려 매대가 줄면 목표만 어제 값으로 남아 다음 날 주문이
            //    StockShort로 막힌다(재고는 이미 매대로 옮겨져 0이므로 올릴 수가 없다).
            //    목표 수량 계약에서 "지금 매대 그대로"의 '지금'은 하루가 끝난 시점이다.
            shop.ResetOrder(order);

            day++;
            quote = MakeQuote(day);
            if (buyPanel != null) buyPanel.SetQuote(quote);
            if (sellPanel != null) sellPanel.SetQuote(quote);

            RefreshAll();
        }

        /// <summary>
        /// ④저녁 결산 + ⑤밤의 **임시 스텁.** 진짜 판정은 `CombatResolver` · `AdventurerParty`의 몫이다.
        ///
        /// 안 팔린 진열품을 창고로 되돌리는 절차는 없다 — 확정 1번(2026-09-13)으로
        /// "안 팔린 진열품은 매대에 그대로 남는다"가 정해졌고, 다음 날 `ResetOrder`가 진열 목표를
        /// 지금 매대 그대로로 맞추므로 되돌릴 이유 자체가 사라졌다.
        ///
        /// ※ 확인 필요: 공방 투입이 플레이어 결정인지 자동인지. 기획서 §4.2는 ③영업의 조작을
        ///   "매입 슬라이더 + 진열 슬라이더" 둘로만 못 박았으므로, 여기서는 **자동 투입**으로 가정했다.
        /// </summary>
        void SimulateNight()
        {
            // 저녁 — 진열분의 일부가 팔린다. (진짜로는 모험가 인구 · 지갑 · 수요가 정한다)
            foreach (var product in ItemIds.Products)
            {
                int displayed = shop.DisplayedOf(product);
                if (displayed == 0) continue;

                int sold = rng.Next(0, displayed + 1);
                if (sold > 0) shop.SellFromDisplay(product, sold, quote[product].Price);
            }

            // 확정 1번 — 안 팔린 진열품은 매대에 그대로 남는다. (ShopState.ReturnDisplayToStorage는 호출하지 않는다)

            // 밤 — 창고의 재료를 공방 한도까지 넣고 하룻밤 가공한다. 재료 1 : 상품 1 (기획서 §2.1)
            foreach (var material in ItemIds.Materials)
            {
                int amount = Math.Min(shop.StockOf(material), shop.WorkshopFree);
                if (amount > 0) shop.PutInWorkshop(material, amount);
            }
            shop.CraftOvernight();
        }

        // ── ②오전 공시 (임시) ──────────────────────────────────

        /// <summary>
        /// 하루치 시세를 만든다. **임시 — 기준가에 난수 흔들기만 한다.**
        /// 진짜로는 전날 전투 결과 → 자원 유입량 → 가격으로 이어져야 한다(기획서 §5.2, 기획 확인 대기).
        /// </summary>
        DailyQuote MakeQuote(int forDay)
        {
            var quotes = new ItemQuote[ItemIds.Count];

            foreach (var id in ItemIds.Materials) quotes[(int)id] = MakeItemQuote(id);
            foreach (var id in ItemIds.Products) quotes[(int)id] = MakeItemQuote(id);

            return new DailyQuote(forDay, quotes);
        }

        ItemQuote MakeItemQuote(ItemId id)
        {
            int basePrice = BasePrice[(int)id];
            int swing = Math.Max(1, basePrice / 5);              // ±20% 정도
            int delta = rng.Next(-swing, swing + 1);
            int price = Math.Max(1, basePrice + delta);

            int stock = ItemIds.IsMaterial(id)
                ? Math.Max(0, BaseStock[(int)id] + rng.Next(-20, 21))
                : 0;

            return new ItemQuote(price, price - basePrice, stock);
        }

        // ── 그리기 ──────────────────────────────────────────────

        void RefreshAll()
        {
            if (buyPanel != null) buyPanel.Refresh();
            if (sellPanel != null) sellPanel.Refresh();

            var preview = shop.Preview(order, quote);

            if (dayText != null) dayText.text = $"Day {quote.Day}";

            // 기획서 §8 04번 화면 — 창고를 넘기거나 돈이 모자라면 턴을 넘길 수 없다.
            if (decideButton != null) decideButton.interactable = preview.IsValid;
        }
    }
}
