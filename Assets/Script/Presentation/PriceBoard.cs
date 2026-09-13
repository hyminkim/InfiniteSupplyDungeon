using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// ②공시 시세표(기획서 §8 06번 요소 ②). 재료(매물 있음)와 완제품(매물 없음)을
    /// 서로 다른 부모에 늘어놓는다 — TradePanel이 매입/진열을 나누는 것과 같은 구분이다.
    ///
    /// Presentation 계층 — Domain(DailyQuote·ItemIds)·Data(ItemTable)만 받는다. TradePanel과
    /// 달리 이벤트 구독이 없다(읽기 전용 보드라 되돌려 보낼 입력이 없다).
    /// </summary>
    public class PriceBoard : MonoBehaviour
    {
        [Header("데이터")]
        [SerializeField] ItemTable itemTable;

        [Header("행 생성")]
        [SerializeField] PriceRowView rowPrefab;
        [SerializeField] Transform materialParent;
        [SerializeField] Transform productParent;

        [Header("헤더")]
        [SerializeField] TMP_Text dayText;

        readonly List<PriceRowView> rows = new();

        /// <summary>드라이버(UIManager)가 오전 공시마다 호출한다.</summary>
        public void Show(int day, DailyQuote quote)
        {
            if (dayText != null) dayText.text = $"Day {day}";

            // 품목 6개짜리 보드라 풀링하지 않는다 — Docs/프로토타입_구현_로드맵.md §7 "하지 말 것"과
            // 같은 판단(작은 고정 개수는 매번 다시 만드는 편이 캐시/재사용 로직보다 단순하고 싸다).
            foreach (var row in rows)
            {
                if (row != null) Destroy(row.gameObject);
            }
            rows.Clear();

            if (rowPrefab == null) return;

            foreach (var id in ItemIds.Materials) BuildRow(id, quote, showStock: true, materialParent);
            foreach (var id in ItemIds.Products) BuildRow(id, quote, showStock: false, productParent);
        }

        void BuildRow(ItemId id, DailyQuote quote, bool showStock, Transform parent)
        {
            if (parent == null) return;

            var row = Instantiate(rowPrefab, parent);
            row.name = $"PriceRow_{id}";
            row.Bind(ItemLabels.Of(itemTable, id), quote[id], showStock);
            rows.Add(row);
        }
    }
}
