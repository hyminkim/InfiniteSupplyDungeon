using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// UI점검 §2.3 텍스트 계층. 1080x1920 캔버스 기준 글자 크기와, 계층마다 하나인 글자색(밝은 바탕용/어두운 바탕용 한 쌍).
    /// 빌더·런타임 코드는 숫자 리터럴 대신 이 상수만 쓴다.
    /// </summary>
    public static class UiType
    {
        public const int ScreenTitle = 56;  // 1. 화면 제목
        public const int PopupTitle = 48;   // 2. 팝업 제목
        public const int BigNumber = 48;    // 3. 큰 수치
        public const int Button = 40;       // 4. 버튼
        public const int SectionTitle = 36; // 5. 섹션 제목
        public const int Body = 32;         // 6. 본문
        public const int Number = 32;       // 7. 수치
        public const int Label = 28;        // 8. 라벨
        public const int Minor = 24;        // 9. 보조

        /// <summary>자동 크기 최소값 = 한 계층 아래(§2.4).</summary>
        public static int OneTierBelow(int size)
        {
            if (size >= ScreenTitle) return PopupTitle;
            if (size >= PopupTitle) return Button;
            if (size >= Button) return SectionTitle;
            if (size >= SectionTitle) return Body;
            if (size >= Body) return Label;
            if (size >= Label) return Minor;
            return Minor;
        }

        /// <summary>계층별 글자색 한 쌍. light = 밝은 바탕(카드) 위, dark = 어두운 바탕 위.</summary>
        public readonly struct Pair
        {
            public readonly Color light;
            public readonly Color dark;
            public Pair(Color light, Color dark) { this.light = light; this.dark = dark; }
        }

        public static readonly Pair ScreenTitleColor = new Pair(UiColors.Ink, UiColors.Bright);
        public static readonly Pair PopupTitleColor = new Pair(UiColors.Ink, UiColors.Bright);
        public static readonly Pair BigNumberColor = new Pair(UiColors.Ink, UiColors.Bright);
        public static readonly Pair ButtonColor = new Pair(UiColors.Ink, UiColors.Bright);
        public static readonly Pair SectionTitleColor = new Pair(UiColors.Ink, UiColors.Bright);
        public static readonly Pair BodyColor = new Pair(UiColors.Ink, UiColors.Cream);
        public static readonly Pair NumberColor = new Pair(UiColors.Ink, UiColors.Bright);
        public static readonly Pair LabelColor = new Pair(UiColors.Ink, UiColors.Cream);
        public static readonly Pair MinorColor = new Pair(UiColors.InkSoft, UiColors.Cream);
    }
}
