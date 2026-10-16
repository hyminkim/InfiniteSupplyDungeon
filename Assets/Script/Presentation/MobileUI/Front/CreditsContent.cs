namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 크레딧 화면에 보이는 글. 순수 데이터라 여기 한 곳만 고치면 된다(TextMeshPro 리치 텍스트).
    /// 전투 음악(PlayOnLoop, CC BY 4.0)은 라이선스상 표기가 필수라 눈에 띄게 따로 둔다.
    /// </summary>
    public static class CreditsContent
    {
        public const string Title = "크레딧";

        public const string PlayOnLoopName = "PlayOnLoop.com";
        public const string CcByLink = "https://creativecommons.org/licenses/by/4.0/";

        public const string Text =
            "<size=44><b>음악 / Music</b></size>\n" +
            "\n" +
            "<color=#FFD36B><b>\"Battle March\" by PlayOnLoop.com</b>\n" +
            "Licensed under Creative Commons:\n" +
            "By Attribution 4.0 License\n" +
            "https://creativecommons.org/licenses/by/4.0/</color>\n" +
            "\n" +
            "\"Morning Sky\"\n" +
            "OpenGameArt (CC0)\n" +
            "\n" +
            "\"Medieval: King's Feast\"\n" +
            "\"Medieval: The Old Tower Inn\"\n" +
            "by RandomMind, OpenGameArt (CC0)\n" +
            "\n" +
            "\n" +
            "<size=44><b>효과음 / Sound Effects</b></size>\n" +
            "\n" +
            "Kenney (kenney.nl)\n" +
            "Interface Sounds, UI Audio, RPG Audio (CC0)\n" +
            "\n" +
            "\n" +
            "<size=44><b>폰트 / Font</b></size>\n" +
            "\n" +
            "Galmuri11 (SIL Open Font License 1.1)\n";
    }
}
