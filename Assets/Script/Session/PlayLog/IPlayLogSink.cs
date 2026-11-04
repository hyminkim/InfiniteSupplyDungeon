namespace InfiniteSupplyDungeon.Session
{
    /// <summary>플레이 기록 줄의 출력처(파일 등). 줄 하나는 개행을 포함하지 않는 JSON 객체 문자열이다.</summary>
    public interface IPlayLogSink
    {
        void Append(string jsonLine);
        void Flush();
    }
}
