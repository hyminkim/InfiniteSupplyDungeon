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

        /// <summary>
        /// 지금 판을 바로 저장하는 함수. 게임 씬의 부트스트랩이 시작할 때 넣고 끝날 때 비운다(옵션의 "저장하고 종료"가 부른다).
        /// 성공하면 true. 게임 씬 밖이면 null이다.
        /// </summary>
        public static System.Func<bool> SaveNow { get; set; }

        public static bool ConsumeContinueRequest()
        {
            bool value = ContinueRequested;
            ContinueRequested = false;
            return value;
        }
    }
}
