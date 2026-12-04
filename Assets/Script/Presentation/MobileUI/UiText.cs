using System.Globalization;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>화면들이 공유하는 문구·숫자 서식 도우미.</summary>
    public static class UiText
    {
        /// <summary>"12,480G".</summary>
        public static string Gold(long value) => value.ToString("N0", CultureInfo.InvariantCulture) + "G";

        /// <summary>"+5" / "−5"(유니코드 마이너스) / "0".</summary>
        public static string Signed(int value)
        {
            if (value > 0) return "+" + value.ToString(CultureInfo.InvariantCulture);
            if (value < 0) return "−" + (-(long)value).ToString(CultureInfo.InvariantCulture);
            return "0";
        }

        /// <summary>명령이 거절된 사유의 짧은 한국어 문구.</summary>
        public static string ErrorText(DomainError error)
        {
            switch (error)
            {
                case DomainError.None: return "";
                case DomainError.WrongStage: return "지금은 할 수 없습니다";
                case DomainError.NotEnoughGold: return "골드가 부족합니다";
                case DomainError.MarketSupplyExceeded: return "오늘 시장 물량을 넘었습니다";
                case DomainError.NotAMaterial: return "재료가 아닙니다";
                case DomainError.NotAProduct: return "완제품이 아닙니다";
                case DomainError.CounterFull: return "매대가 가득 찼습니다";
                case DomainError.NotEnoughStock: return "재고가 부족합니다";
                case DomainError.WouldOverflow: return "창고 공간이 부족합니다";
                case DomainError.OverflowNotCleared: return "창고 초과분을 먼저 정리하세요";
                case DomainError.NothingToRepair: return "수리할 것이 없습니다";
                case DomainError.AlreadyScheduled: return "이미 수리가 예약되어 있습니다";
                case DomainError.InvalidQuantity: return "수량이 올바르지 않습니다";
                case DomainError.WorkshopFull: return "공방 자리가 부족합니다";
                case DomainError.NotEnoughManaStone: return "마석이 부족합니다";
                case DomainError.ResearchLocked: return "선행 연구가 필요합니다";
                case DomainError.ResearchCompleted: return "이미 완료된 연구입니다";
                case DomainError.ResearchMaxLevel: return "최대 레벨입니다";
                case DomainError.GameOver: return "게임이 끝났습니다";
                default: return error.ToString();
            }
        }
    }
}
