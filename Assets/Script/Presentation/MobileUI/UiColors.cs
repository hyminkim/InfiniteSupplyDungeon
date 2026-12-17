using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>카드·표에서 공유하는 글자색. 카드는 밝은 바탕(Ink), 표·상자는 어두운 바탕(Cream/Gold)이다.</summary>
    public static class UiColors
    {
        /// <summary>팝업 뒤 어둡게 처리의 공통 알파(UI점검 UI-006). 뒤 카드의 MAX·수량이 팝업 가장자리로 비치지 않게 한다.</summary>
        public const float PopupDimAlpha = 0.9f;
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
        /// <summary>이익·플러스(어두운 바탕용). 어두운 바탕 위 손익은 등락(PriceUp/PriceDown 밝은 원색)보다 진한 톤으로 구분한다(UI점검 §2.2). 어두운 판 위 대비 약 4:1 이상. 밝은 바탕에서는 <see cref="FallOnLight"/>를 쓴다. 화살표 없이 +/− 부호와 함께 쓴다.</summary>
        public static readonly Color ProfitOnDark = new Color32(0x4A, 0x8F, 0xE0, 0xFF);
        /// <summary>밝은 바탕 위 라벨·보조 글자(Ink보다 한 단계 옅은 갈색).</summary>
        public static readonly Color InkSoft = new Color32(0x6B, 0x55, 0x3A, 0xFF);
        /// <summary>밝은 바탕 위 손익: 흑자 진한 파랑 / 적자 진한 빨강(등락의 밝은 원색과 톤을 달리한다).</summary>
        public static readonly Color ProfitOnLight = Color.Lerp(FallOnLight, Ink, 0.35f);
        public static readonly Color LossOnLight = Color.Lerp(Rise, Ink, 0.35f);
        /// <summary>어두운 바탕 위 적자(부호 − 와 함께 쓴다). 등락(PriceUp/PriceDown 밝은 원색)보다 진한 톤으로 구분한다(UI점검 §2.2). 어두운 판 위 대비 약 4:1 이상.</summary>
        public static readonly Color LossOnDark = new Color32(0xDC, 0x4A, 0x3C, 0xFF);
        /// <summary>비활성·값 없음 표기 전용(글자 계층 색으로는 쓰지 않는다: 어두운 바탕에서 대비가 낮다).</summary>
        public static readonly Color Muted = new Color32(0x8A, 0x78, 0x60, 0xFF);
    }
}
