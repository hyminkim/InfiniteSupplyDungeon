namespace InfiniteSupplyDungeon.Domain
{
    /// <summary>소문의 출처(기획서 §3.1). 길드 정보원은 공급 쪽, 술집은 수요 쪽 이야기를 한다.</summary>
    public enum RumourSource
    {
        GuildInformant,
        Tavern,
    }

    /// <summary>
    /// 오늘 아침에 게시판에 오른 소문 하나. 텍스트는 Data 계층이 PhraseId로 찾는다.
    /// 옛 NewsModel에서 살려 둔 값 타입이다 — Session/Data가 쓰므로 v1.1 사건·소문 레이어(단계 3~4)가 올 때까지 형태를 유지한다.
    /// </summary>
    public readonly struct Rumour
    {
        public readonly RumourSource Source;
        public readonly int PhraseId;

        public Rumour(RumourSource source, int phraseId)
        {
            Source = source;
            PhraseId = phraseId;
        }
    }
}
