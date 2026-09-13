using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// ④일일 결산(기획서 §8 06번 요소 ④). 매출/매입/유지비+세금/순익과 품목별 판매 줄을 그린다.
    ///
    /// Presentation 계층 — Domain(DayResult)·Data(ItemTable)만 받는다. result가 null이어도
    /// (첫날에는 아직 결산할 하루가 없다) 예외를 던지지 않고 "—"로 그린다.
    /// </summary>
    public class ReceiptPanel : MonoBehaviour
    {
        [Header("데이터")]
        [SerializeField] ItemTable itemTable;

        [Header("합계")]
        [SerializeField] TMP_Text dayText;
        [SerializeField] TMP_Text revenueText;
        [SerializeField] TMP_Text buyCostText;
        [SerializeField] TMP_Text upkeepTaxText;
        [SerializeField] TMP_Text netProfitText;
        [SerializeField] TMP_Text craftedText;

        [Header("품목별 판매 줄")]
        [Tooltip("씬에서 비활성 상태로 둔다. 갱신마다 이 템플릿 자체가 아니라 Instantiate한 클론을 켠다.")]
        [SerializeField] TMP_Text lineTemplate;
        [SerializeField] Transform lineParent;

        [Header("순익 색")]
        [SerializeField] Color profitColor = new Color(0.25f, 0.65f, 0.25f);
        [SerializeField] Color lossColor = new Color(0.85f, 0.2f, 0.2f);

        /// <summary>드라이버(UIManager)가 ④결산마다 호출한다.</summary>
        public void Show(DayResult result)
        {
            ClearLines();

            if (result == null)
            {
                // 첫날은 아직 결산할 하루가 없다 — 예외를 던지지 않고 빈 상태로 그린다.
                SetText(dayText, "Day —");
                SetText(revenueText, "—");
                SetText(buyCostText, "—");
                SetText(upkeepTaxText, "—");
                SetText(netProfitText, "—");
                SetText(craftedText, "—");
                AddLine("—");
                return;
            }

            SetText(dayText, $"Day {result.Day}");
            SetText(revenueText, $"{result.Revenue:N0} G");
            SetText(buyCostText, $"{result.BuyCost:N0} G");
            SetText(upkeepTaxText, $"{result.Upkeep + result.Tax:N0} G");
            SetText(craftedText, $"{result.CraftedQuantity:N0}개");

            if (netProfitText != null)
            {
                netProfitText.text = FormatSigned(result.NetProfit);
                netProfitText.color = result.NetProfit > 0 ? profitColor
                    : result.NetProfit < 0 ? lossColor
                    : netProfitText.color;
            }

            BuildSoldLines(result);
        }

        void BuildSoldLines(DayResult result)
        {
            bool any = false;

            foreach (var id in ItemIds.Products)
            {
                int quantity = result.SoldQuantity[id];
                if (quantity == 0) continue;

                any = true;
                string label = ItemLabels.Of(itemTable, id);
                int revenue = result.SoldRevenue[id];
                AddLine($"{label} {quantity:N0}개 · {revenue:N0} G");
            }

            // 기획서 §11 확정 2번 — 결산은 창고 초과를 만들지 않으므로 여기서 초과 경고 줄은 만들지 않는다.
            if (!any) AddLine("판매 없음");
        }

        void ClearLines()
        {
            if (lineParent == null) return;

            // 템플릿 자신(lineParent 밖에 비활성으로 있는 원본)은 절대 지우지 않는다 — 자식만 정리한다.
            for (int i = lineParent.childCount - 1; i >= 0; i--)
            {
                Destroy(lineParent.GetChild(i).gameObject);
            }
        }

        void AddLine(string text)
        {
            if (lineTemplate == null || lineParent == null) return;

            // lineTemplate은 씬에서 비활성 상태로 두는 템플릿이다. 템플릿 자신은 절대 활성화하지
            // 않고, 매번 Instantiate한 클론만 SetActive(true)한다.
            var line = Instantiate(lineTemplate, lineParent);
            line.text = text;
            line.gameObject.SetActive(true);
        }

        static void SetText(TMP_Text target, string value)
        {
            if (target != null) target.text = value;
        }

        static string FormatSigned(int amount)
            => amount > 0 ? $"+{amount:N0} G" : $"{amount:N0} G";
    }
}
