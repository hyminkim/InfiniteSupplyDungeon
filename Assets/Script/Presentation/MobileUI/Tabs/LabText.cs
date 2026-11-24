using System.Globalization;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>연구소 카드의 이름·설명·아이콘 키를 만드는 순수 도우미(UnityEngine 없음). 문구는 전부 여기 모은다.</summary>
    public static class LabText
    {
        public const string LockedHint = "선행 연구: 선물 거래 해금 필요";
        public const string QualityNote = "기준가 상승은 다음 날 시세부터 반영";

        public static string Name(ResearchId id)
        {
            switch (id)
            {
                case ResearchId.Warehouse: return "창고 확장";
                case ResearchId.Counter: return "매장 확장";
                case ResearchId.Workshop: return "공방 확장";
                case ResearchId.Weapon: return "무기 품질 개선";
                case ResearchId.Armor: return "방어구 품질 개선";
                case ResearchId.Potion: return "포션 품질 개선";
                case ResearchId.FuturesUnlock: return "선물 거래 해금";
                case ResearchId.FuturesLeverage: return "선물 거래 배율 확장";
                default: return id.ToString();
            }
        }

        /// <summary>반복 연구는 "창고 확장 Lv.3"(완료한 레벨), 단발은 이름만.</summary>
        public static string Title(ResearchRow row) => row.IsRepeatable ? Name(row.Id) + " Lv." + row.Level : Name(row.Id);

        /// <summary>정수면 소수점 없이(2.0 → "2"), 아니면 그대로(2.5 → "2.5").</summary>
        public static string Number(double value)
        {
            if (System.Math.Abs(value - System.Math.Round(value)) < 1e-9)
                return System.Math.Round(value).ToString("0", CultureInfo.InvariantCulture);
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>설명 한 줄. 변화량 d = Next − Current.</summary>
        public static string Description(ResearchId id, double current, double next)
        {
            string d = Number(next - current);
            string change = "(" + Number(current) + " → " + Number(next) + ")";
            switch (id)
            {
                case ResearchId.Warehouse: return "창고 최대 용량 +" + d + "칸 " + change;
                case ResearchId.Counter: return "매대 진열 용량 +" + d + "칸 " + change;
                case ResearchId.Workshop: return "일일 가공 횟수 +" + d + "회 " + change;
                case ResearchId.Weapon: return "철검 공격력 +" + d + " " + change;
                case ResearchId.Armor: return "가죽 갑옷 방어력 +" + d + " " + change;
                case ResearchId.Potion: return "체력 포션 회복량 +" + d + " " + change;
                case ResearchId.FuturesUnlock: return "선물 거래 기능 해금 (기본 " + Number(next) + "배율)";
                case ResearchId.FuturesLeverage:
                    return "선물 거래 최대 배율 +" + d + "배율 (" + Number(current) + " → " + Number(next) + "배율)";
                default: return "";
            }
        }

        public static string Description(ResearchRow row) => Description(row.Id, row.Current, row.Next);

        /// <summary>품질 연구에만 붙는 두 번째 줄. 없으면 null.</summary>
        public static string Note(ResearchId id) => id == ResearchId.Weapon || id == ResearchId.Armor || id == ResearchId.Potion ? QualityNote : null;

        public static string IconKey(ResearchId id)
        {
            switch (id)
            {
                case ResearchId.Warehouse: return SkinKeys.IconRndWarehouse;
                case ResearchId.Counter: return SkinKeys.IconRndCounter;
                case ResearchId.Workshop: return SkinKeys.IconRndWorkshop;
                case ResearchId.Weapon: return SkinKeys.IconRndWeapon;
                case ResearchId.Armor: return SkinKeys.IconRndArmor;
                case ResearchId.Potion: return SkinKeys.IconRndPotion;
                case ResearchId.FuturesUnlock: return SkinKeys.IconRndFutures;
                case ResearchId.FuturesLeverage: return SkinKeys.IconNavInfo; // 레버리지 계약은 정보 탭(계약)에서 열리므로 정보 탭 아이콘을 쓴다.
                default: return SkinKeys.IconRndLeverage;
            }
        }

        public static string TabName(ResearchTab tab)
        {
            switch (tab)
            {
                case ResearchTab.Expansion: return "확장";
                case ResearchTab.Quality: return "품질";
                default: return "계약";
            }
        }

        public static string CostText(int cost) => "마석 " + cost + "개";

        /// <summary>확인 창 본문: 설명 + 마석 소모/잔액.</summary>
        public static string ConfirmBody(ResearchRow row, int owned) =>
            Description(row) + "\n마석 " + row.Cost + "개 소모 (보유 " + owned + " → " + (owned - row.Cost) + ")";

        /// <summary>완료한 단발 연구를 아래로 보낸 표시 순서(나머지는 RND 순서 유지).</summary>
        public static System.Collections.Generic.List<ResearchRow> SortedForTab(ResearchBoard board, ResearchTab tab)
        {
            var open = new System.Collections.Generic.List<ResearchRow>();
            var done = new System.Collections.Generic.List<ResearchRow>();
            foreach (var row in board.Rows)
            {
                if (row.Tab != tab) continue;
                if (!row.IsRepeatable && row.IsCompleted) done.Add(row);
                else open.Add(row);
            }
            open.AddRange(done);
            return open;
        }
    }
}
