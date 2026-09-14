using InfiniteSupplyDungeon.Presentation;
using UnityEngine;

namespace InfiniteSupplyDungeon.App.Phases
{
    /// <summary>
    /// ⑤밤. 어젯밤 전투 판정 결과와 가공 개수를 알린다.
    ///
    /// `EconomySimulation.AdvanceDay`가 이미 밤까지 전부 끝낸 뒤이므로, 이 페이즈는 `GameContext.LastResult`를
    /// **재생만 한다**(로드맵 §3 Stage 4-2) — 여기서 Domain을 새로 부르지 않는다.
    ///
    /// App 계층.
    /// </summary>
    public sealed class NightPhase : StagingPhase
    {
        readonly UIManager ui;

        public NightPhase(System.Func<float> durationProvider,
            UIManager ui = null, System.Func<bool> advanceRequested = null) : base(durationProvider, advanceRequested)
        {
            this.ui = ui;
        }

        public override string DisplayName => "밤";

        protected override void OnEnter()
        {
            var result = Ctx.LastResult;

            // 첫날에도 먼저 호출한다 — 전용 패널이 없어 지금은 nightRoot만 켜지만, 순서 규칙은 맞춘다.
            ui?.ShowNight(result);

            if (result == null) return; // 첫날은 아직 지나간 밤이 없다.

            // ⚠️ 판정 입력(전투력·위험도·성공률)은 기획서 §4.3에 따라 원인 수치이므로 로그에도 남기지 않는다.
            string outcome = result.Combat.Succeeded ? "성공" : "실패";
            Debug.Log($"Day {result.Day} 밤 — 전투 {outcome}, 사상자 {result.Combat.Casualties}명, "
                + $"가공 {result.CraftedQuantity}개.");
        }
    }
}
