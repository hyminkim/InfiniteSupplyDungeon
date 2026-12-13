using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>카드·표에서 공유하는 글자색. 카드는 밝은 바탕(Ink), 표·상자는 어두운 바탕(Cream/Gold)이다.</summary>
    public static class UiColors
    {
        public static readonly Color Ink = new Color32(0x3A, 0x28, 0x18, 0xFF);
        public static readonly Color Cream = new Color32(0xEA, 0xD9, 0xB0, 0xFF);
        public static readonly Color Bright = new Color32(0xFF, 0xF3, 0xD6, 0xFF);
        public static readonly Color Gold = new Color32(0xE8, 0xB0, 0x4A, 0xFF);
        /// <summary>오름 = 빨강.</summary>
        public static readonly Color Rise = new Color32(0xD0, 0x3A, 0x2E, 0xFF);
        /// <summary>내림 = 초록(어두운 바탕용).</summary>
        public static readonly Color Fall = new Color32(0x3E, 0xB8, 0x5C, 0xFF);
        /// <summary>내림 = 파랑(밝은 카드 바탕용).</summary>
        public static readonly Color FallOnLight = new Color32(0x2A, 0x6C, 0xC8, 0xFF);
        /// <summary>어두운 바탕 위 시세 오름(밝은 빨강 ▲) / 내림(밝은 파랑 ▼) — UI점검 §2.</summary>
        public static readonly Color PriceUp = new Color32(0xFF, 0x5A, 0x4A, 0xFF);
        public static readonly Color PriceDown = new Color32(0x6C, 0xB0, 0xFF, 0xFF);
        public static readonly Color Warning = new Color32(0xE0, 0x5A, 0x4A, 0xFF);
        /// <summary>이익·플러스(어두운 바탕용 밝은 파랑). 밝은 바탕에서는 <see cref="FallOnLight"/>를 쓴다. 화살표 없이 +/− 부호와 함께 쓴다.</summary>
        public static readonly Color ProfitOnDark = new Color32(0x6C, 0xB0, 0xFF, 0xFF);
        public static readonly Color Muted = new Color32(0x8A, 0x78, 0x60, 0xFF);
    }
}
