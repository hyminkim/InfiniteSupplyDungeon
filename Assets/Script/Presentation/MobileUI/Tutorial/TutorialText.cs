namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>튜토리얼 화자의 이름표 문자열과 초상 스킨 키. 순수 C#이다.</summary>
    public static class TutorialText
    {
        public const string AdventurerName = "모험가 길드장";
        public const string MerchantName = "상인 길드장";
        public const string LabChiefName = "연구소장";

        public const string NextLabel = "다음";
        public const string SkipLabel = ">> 건너뛰기";
        public const string SkipConfirmTitle = "튜토리얼 건너뛰기";
        public const string SkipConfirmBody = "튜토리얼 내용을 전체 스킵하시겠습니까?";

        public static string SpeakerName(TutorialSpeaker speaker)
        {
            switch (speaker)
            {
                case TutorialSpeaker.AdventurerGuildMaster: return AdventurerName;
                case TutorialSpeaker.MerchantGuildMaster: return MerchantName;
                default: return LabChiefName;
            }
        }

        /// <summary>화자의 초상 스킨 키. 스프라이트가 아직 없으면 초상은 숨겨진다.</summary>
        public static string PortraitKey(TutorialSpeaker speaker)
        {
            switch (speaker)
            {
                case TutorialSpeaker.AdventurerGuildMaster: return SkinKeys.TutorAdventurerGuild;
                case TutorialSpeaker.MerchantGuildMaster: return SkinKeys.TutorMerchantGuild;
                default: return SkinKeys.TutorLabChief;
            }
        }
    }
}
