namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 저장 슬롯(하나뿐)의 이름과, 타이틀 → 게임 씬으로 넘기는 "이어하기" 요청. 기본값은 새 게임이라
    /// 타이틀을 거치지 않고 게임 씬만 열어도 새 게임이다.
    /// </summary>
    public static class SaveSlot
    {
        public const string FileName = "save.json";

        /// <summary>타이틀이 켠다. 게임 부트스트랩이 <see cref="ConsumeContinueRequest"/>로 읽고 끈다.</summary>
        public static bool ContinueRequested { get; set; }

        public static bool ConsumeContinueRequest()
        {
            bool value = ContinueRequested;
            ContinueRequested = false;
            return value;
        }
    }
}
