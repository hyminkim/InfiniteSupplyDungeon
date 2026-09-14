using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Presentation;
using UnityEngine;

namespace InfiniteSupplyDungeon.App.Phases
{
    /// <summary>
    /// ①아침. 어제 하루의 결과를 요약해 보여준다.
    ///
    /// 지금은 `Debug.Log` 한 줄로만 요약한다 — 소문 게시판·손실 보고 UI는 Stage 5의 몫이다.
    ///
    /// App 계층.
    /// </summary>
    public sealed class MorningPhase : StagingPhase
    {
        readonly UIManager ui;

        public MorningPhase(System.Func<float> durationProvider,
            UIManager ui = null, System.Func<bool> advanceRequested = null) : base(durationProvider, advanceRequested)
        {
            this.ui = ui;
        }

        public override string DisplayName => "아침";

        protected override void OnEnter()
        {
            var result = Ctx.LastResult;

            // 첫날에도 호출한다 — 패널이 "지나간 밤 없음"을 그려야 한다.
            ui?.ShowMorning(Ctx.Day, result);

            // ★ 이 페이즈의 유일한 함정: 첫날 아침에는 지나간 밤이 없다. null 참조로 터지면 안 된다.
            if (result == null)
            {
                Debug.Log($"Day {Ctx.Day} — 지나간 밤이 없다.");
                return;
            }

            string phrase = result.NewsPhraseId == NewsModel.NoPhrase ? "문구 없음" : $"문구 id {result.NewsPhraseId}";

            // ⚠️ Combat의 PartyPower/DungeonRisk/SuccessChancePercent는 원인 수치이므로
            // 로그에도 남기지 않는다(기획서 §4.3) — 성공/실패 여부와 사상자 수까지만 남긴다.
            string combatSummary = result.Combat.Succeeded
                ? $"전투 성공 (사상자 {result.Combat.Casualties}명)"
                : $"전투 실패 (사상자 {result.Combat.Casualties}명)";

            var raid = result.Raid;
            if (raid.IsQuiet)
            {
                Debug.Log($"Day {Ctx.Day} — {combatSummary}, {phrase}, 조용한 밤(습격 없음).");
            }
            else
            {
                // 확정 3번 — 손실 보고는 모호하게 만들지 않는다. 정확한 수치를 그대로 남긴다.
                Debug.Log($"Day {Ctx.Day} — {combatSummary}, {phrase}, "
                    + $"약탈 총 {raid.TotalLooted}개 · 폐기 총 {raid.TotalDiscarded}개 · "
                    + $"창고 용량 손실 {raid.StorageCapacityLost} · 매대 용량 손실 {raid.StallCapacityLost}.");
            }
        }
    }
}
