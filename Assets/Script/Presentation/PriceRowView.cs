using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// ②공시 시세표(기획서 §8 06번) 한 줄. <see cref="ItemRowView"/>와 달리 조작이 없는
    /// 읽기 전용 표시라 슬라이더도 이벤트도 없다.
    ///
    /// Presentation 계층 — 어떤 도메인 상태도 들고 있지 않다. <see cref="PriceBoard"/>가 매번 밀어 넣는다.
    /// </summary>
    public class PriceRowView : MonoBehaviour
    {
        [Header("표시")]
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text priceText;
        [SerializeField] TMP_Text deltaText;
        [SerializeField] TMP_Text stockText;

        [Header("등락 색")]
        [SerializeField] Color riseColor = new Color(0.85f, 0.25f, 0.25f);
        [SerializeField] Color fallColor = new Color(0.25f, 0.45f, 0.85f);
        [SerializeField] Color flatColor = new Color(0.55f, 0.55f, 0.55f);

        /// <summary>
        /// showStock이 false면(완제품) stockText를 꺼 둔다 — 완제품은 시장 매물이라는
        /// 개념이 없다(ItemQuote.MarketStock은 재료만 의미가 있다).
        /// </summary>
        public void Bind(string label, ItemQuote quote, bool showStock)
        {
            if (nameText != null) nameText.text = label;
            if (priceText != null) priceText.text = $"{quote.Price:N0} G";

            if (deltaText != null)
            {
                deltaText.text = FormatDelta(quote.Delta);
                deltaText.color = quote.Delta > 0 ? riseColor : quote.Delta < 0 ? fallColor : flatColor;
            }

            if (stockText == null) return;

            stockText.gameObject.SetActive(showStock);
            if (showStock) stockText.text = $"{quote.MarketStock:N0}";
        }

        // ItemRowView와 같은 표기 규칙(▲n / ▼n / —0, 등락 색 3종)이다. 한쪽만 바꾸면 화면
        // 두 곳(매입/진열 패널과 공시 시세표)의 등락 표기가 갈린다 — 바꿀 때 같이 바꿀 것.
        static string FormatDelta(int delta)
            => delta > 0 ? $"▲{delta:N0}" : delta < 0 ? $"▼{-delta:N0}" : "—0";
    }
}
