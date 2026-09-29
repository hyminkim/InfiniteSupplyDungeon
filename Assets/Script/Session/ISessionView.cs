namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// UI 구현이 <see cref="GameSession"/>에 붙는 계약. Unity 쪽 부트스트랩이 세션을 만든 뒤 뷰마다 <see cref="Bind"/>를 부른다.
    /// 뷰는 Bind에서 <c>session.Changed</c>를 구독하고 첫 그리기를 하며, <see cref="Unbind"/>에서 구독을 푼다.
    /// 뷰는 Session만 의존한다 — Domain 객체는 스냅샷에 들어 있지 않다. 레이아웃이 바뀌어도 이 인터페이스만 지키면 교체할 수 있다.
    /// </summary>
    public interface ISessionView
    {
        void Bind(GameSession session);
        void Unbind();
    }
}
