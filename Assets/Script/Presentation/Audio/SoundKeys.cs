namespace InfiniteSupplyDungeon.Presentation.Audio
{
    /// <summary>소리 키 모음. <see cref="SoundTable"/>의 항목 키와 같아야 한다(테스트가 모든 키가 표에 있는지 본다).</summary>
    public static class SoundKeys
    {
        // 배경음악
        public const string BgmTitle = "bgm_title";
        /// <summary>영업 준비 음악. 곡이 둘이라 날짜로 고른다(홀수 날 = 첫 곡, 짝수 날 = 둘째 곡). 표에서 clips 순서가 곧 곡 순서다.</summary>
        public const string BgmShop = "bgm_shop";
        public const string BgmNight = "bgm_night";

        // 효과음
        public const string SfxClick = "sfx_ui_click";
        public const string SfxSwitch = "sfx_ui_switch";
        public const string SfxTick = "sfx_ui_tick";
        public const string SfxOpenBusiness = "sfx_ui_open_business";
        public const string SfxReceipt = "sfx_eco_receipt";

        public static readonly string[] All =
        {
            BgmTitle, BgmShop, BgmNight,
            SfxClick, SfxSwitch, SfxTick, SfxOpenBusiness, SfxReceipt,
        };
    }
}
