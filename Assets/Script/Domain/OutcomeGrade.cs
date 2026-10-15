namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>
    /// 야간 원정의 3대 결과 등급(명세 v1.1 §5.8-3: 대성공 / 성공 / 실패). 실패만 패배이고 나머지 둘은 승리다.
    ///
    /// 멤버 이름과 순서는 옛 전투 판정 시절 그대로 유지한다 — 스냅샷·Session이 값 자체를 들고 다니기 때문이다.
    /// Domain 계층 — UnityEngine에 의존하지 않는다.
    /// </summary>
    public enum OutcomeGrade
    {
        Fail,
        Success,
        GreatSuccess,
    }
}
