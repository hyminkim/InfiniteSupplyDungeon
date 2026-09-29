using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 명령의 성패. 플레이어가 닿을 수 있는 실수(돈 부족, 엉뚱한 단계 등)는 예외가 아니라 이 값으로 돌려준다 —
    /// UI가 try/catch 없이 사유를 버튼 상태·토스트로 바꿀 수 있게 하려는 것이다. 사유는 Domain의 <see cref="DomainError"/>를 그대로 쓴다.
    /// default 값이 곧 성공이다.
    /// </summary>
    public readonly struct CommandResult
    {
        public DomainError Error { get; }
        public bool Ok => Error == DomainError.None;

        CommandResult(DomainError error)
        {
            Error = error;
        }

        public static CommandResult Success => default;

        public static CommandResult Fail(DomainError error)
        {
            if (error == DomainError.None) throw new System.ArgumentException("실패 사유는 None일 수 없다.", nameof(error));
            return new CommandResult(error);
        }

        public override string ToString() => Ok ? "Ok" : Error.ToString();
    }
}
