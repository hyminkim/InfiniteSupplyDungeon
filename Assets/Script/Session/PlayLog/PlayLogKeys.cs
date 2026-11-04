namespace InfiniteSupplyDungeon.Session
{
    /// <summary>플레이 기록의 PlayerPrefs 키·값 상수(Presentation과 App이 함께 쓴다).</summary>
    public static class PlayLogKeys
    {
        public const string Consent = "playlog.consent";
        public const string InstallId = "playlog.installId";

        public const int ConsentUnknown = 0;
        public const int ConsentGranted = 1;
        public const int ConsentDenied = 2;

        /// <summary>header 줄의 "v".</summary>
        public const int FormatVersion = 1;
    }
}
