using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>정보 메뉴 "계약" 탭의 계약 한 건: 품목·유형 / 남은 일수 / 계약가 대 오늘 시세 / 평가 손익 / 만기 요구 조건. 만기 조건을 못 채우면 강조색으로 그린다.</summary>
    public sealed class ContractCard : MonoBehaviour
    {
        static readonly Color PlainTint = Color.white;
        static readonly Color WarnTint = new Color(1f, 0.78f, 0.72f, 1f);

        [SerializeField] SkinImage tile;
        [SerializeField] Image background;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text status;
        [SerializeField] TMP_Text priceLine;
        [SerializeField] TMP_Text pnlLine;
        [SerializeField] TMP_Text requirementLine;

        public bool Highlighted { get; private set; }
        public string TitleText => title != null ? title.text : "";
        public string StatusText => status != null ? status.text : "";
        public string RequirementText => requirementLine != null ? requirementLine.text : "";

        public void Set(FuturesContractView c, string itemName)
        {
            if (tile != null) tile.SetKey(SkinKeys.Tile(c.Item));
            if (title != null) title.text = FuturesText.ContractTitle(c, itemName);
            if (status != null)
            {
                status.text = FuturesText.StatusLabel(c);
                status.color = c.Status == Domain.FuturesStatus.Open ? UiColors.Ink : UiColors.Warning;
            }
            if (priceLine != null) priceLine.text = FuturesText.PriceLine(c);
            if (pnlLine != null)
            {
                pnlLine.text = FuturesText.PnlLine(c.UnrealizedPnl);
                pnlLine.color = c.UnrealizedPnl > 0 ? UiColors.ProfitOnLight : (c.UnrealizedPnl < 0 ? UiColors.LossOnLight : UiColors.Ink);
            }
            Highlighted = !c.MeetsCondition;
            if (requirementLine != null)
            {
                requirementLine.text = FuturesText.RequirementLine(c);
                requirementLine.color = Highlighted ? UiColors.Warning : UiColors.Ink;
            }
            if (background != null) background.color = Highlighted ? WarnTint : PlainTint;
        }
    }
}
