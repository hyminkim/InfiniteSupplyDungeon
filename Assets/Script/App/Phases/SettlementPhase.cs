using UnityEngine;

namespace InfiniteSupplyDungeon.App.Phases
{
    /// <summary>
    /// ④결산. 어제 하루의 매출/매입/유지비/세금/순익을 알린다.
    ///
    /// `EconomySimulation.AdvanceDay`가 이미 결산까지 끝낸 뒤이므로, 이 페이즈는 `GameContext.LastResult`를
    /// **재생만 한다**(로드맵 §3 Stage 4-2) — 여기서 Domain을 새로 부르지 않는다.
    ///
    /// App 계층.
    /// </summary>
    public sealed class SettlementPhase : StagingPhase
    {
        public SettlementPhase(System.Func<float> durationProvider) : base(durationProvider) { }

        public override string DisplayName => "결산";

        protected override void OnEnter()
        {
            var result = Ctx.LastResult;
            if (result == null) return; // 첫날은 아직 결산할 하루가 없다.

            Debug.Log($"Day {result.Day} 결산 — 매출 {result.Revenue}G, 매입 {result.BuyCost}G, "
                + $"유지비 {result.Upkeep}G, 세금 {result.Tax}G, 순익 {result.NetProfit}G.");
        }
    }
}
