using System;
using System.Collections.Generic;
using System.Text;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 아침 소식(<see cref="MorningNewsPopup"/>) 한 장의 문구(UX-001~004). 순수 C#에 가깝다(색 문자열용 ColorUtility만 UnityEngine).
    /// 위에서부터: 경고 줄(기한 임박 · 던전 공략) → 어젯밤 결과 한 줄(+습격 줄) → 오늘의 소문 → 오늘의 시세 표.
    /// 게임 오버로 끝난 아침에는 소식을 띄우지 않고 습격 팝업(<see cref="RaidBody"/>) 뒤에 끝 화면으로 간다.
    /// </summary>
    public static class MorningNotice
    {
        public const string NewsTitle = "아침 소식";
        public const string RaidTitle = "습격";
        public const string NightHeader = "어젯밤 결과";
        public const string RumourHeader = "오늘의 소문";
        public const string RumourCaption = "앞으로 일어날 일의 단서";
        public const string QuoteHeader = "오늘의 시세";
        public const string EventLegend = "사건 영향";
        public const string ClearedLine = "던전 공략, 원재료 대량 공급";

        /// <summary>기한 경고를 띄우는 폭주까지 남은 날 상한(오늘 포함).</summary>
        public const int DeadlineWarnDays = 2;

        /// <summary>기한 표기: 남은 날이 0이면 "D-Day", 아니면 "D-n".</summary>
        public static string DaysLeftText(int daysLeft) => daysLeft <= 0 ? "D-Day" : "D-" + daysLeft;

        /// <summary>폭주까지 남은 날(오늘 포함): 기한 마지막 날(남은 날 0)이 1일.</summary>
        public static int RampageDays(int daysLeft) => System.Math.Max(1, daysLeft + 1);

        /// <summary>던전 이름표: "던전 n".</summary>
        public static string DungeonLabel(int dungeonNumber) => "던전 " + dungeonNumber;

        /// <summary>
        /// 기한 경고 줄(UX-004): 폭주까지 2일 이하일 때만 "던전 폭주까지 N일, 던전 체력 P%". 그 밖에는 null.
        /// <paramref name="hpRatio"/>는 지금(밤이 끝난 뒤) 던전 남은 체력 비율 0..1.
        /// </summary>
        public static string DeadlineWarning(int daysLeft, float hpRatio)
        {
            int days = RampageDays(daysLeft);
            if (days > DeadlineWarnDays) return null;
            return "던전 폭주까지 " + days + "일, 던전 체력 " + Mathf.RoundToInt(hpRatio * 100f) + "%";
        }

        /// <summary>
        /// 어젯밤 결과 한 줄: "어젯밤 원정 실패, 철검 3개·가죽 갑옷 2개 파손" / "어젯밤 원정 성공" / "어젯밤 원정 대성공".
        /// 파손은 개수가 0이 아닌 장비만 "이름 n개"를 ·로 이어 붙이고, 둘 다 0이면 생략한다.
        /// </summary>
        public static string NightResultLine(MorningReport morning, Func<ItemId, string> nameOf)
        {
            if (morning == null) return null;
            string grade = morning.Grade == OutcomeGrade.GreatSuccess ? "대성공" : morning.Grade == OutcomeGrade.Success ? "성공" : "실패";
            var broken = new List<string>();
            if (morning.WeaponsBroken > 0) broken.Add(Name(nameOf, ItemId.IronSword) + " " + morning.WeaponsBroken + "개");
            if (morning.ArmorsBroken > 0) broken.Add(Name(nameOf, ItemId.LeatherArmor) + " " + morning.ArmorsBroken + "개");
            string line = "어젯밤 원정 " + grade;
            if (broken.Count > 0) line += ", " + string.Join("·", broken) + " 파손";
            return line;
        }

        /// <summary>
        /// 습격 줄(습격이 있던 날만, 아니면 null): "습격으로 철광석 3개·가죽 2개 잃음, 수리비 400 G 지불".
        /// 잃은 물건이 없으면 "습격을 받았지만 잃은 물건은 없음", 수리비가 0이면 지불 부분을 뺀다.
        /// </summary>
        public static string RaidLine(RaidReport raid, Func<ItemId, string> nameOf)
        {
            if (raid == null || !raid.Occurred) return null;
            var parts = new List<string>();
            foreach (var loss in raid.Losses) parts.Add(Name(nameOf, loss.Item) + " " + loss.Quantity + "개");
            string line = parts.Count > 0 ? "습격으로 " + string.Join("·", parts) + " 잃음" : "습격을 받았지만 잃은 물건은 없음";
            if (raid.RepairPaid > 0) line += ", 수리비 " + UiText.GoldSpaced(raid.RepairPaid) + " 지불";
            return line;
        }

        /// <summary>창고가 손상된 채(수리비를 아직 안 낸) 남았을 때의 경고 줄.</summary>
        public static string DamagedLine(long repairCost) => "창고 손상, 수리비 " + UiText.GoldSpaced(repairCost) + " 필요";

        static string Name(Func<ItemId, string> nameOf, ItemId id) => nameOf != null ? nameOf(id) : id.ToString();

        /// <summary>
        /// 게임 오버로 끝난 아침의 습격 팝업 문구(습격이 있을 때만 띄운다). "방어 실패" + 잃은 개수와 품목별 수량.
        /// </summary>
        public static string RaidBody(RaidReport raid, Func<ItemId, string> nameOf)
        {
            var sb = new StringBuilder();
            sb.Append("<align=center><b>방어 실패</b></align>\n");
            if (raid.TotalLost > 0) sb.Append("\n지난 밤 습격으로 창고·매대 물건 ").Append(raid.TotalLost).Append("개를 잃었습니다.");
            else sb.Append("\n도난당한 물품은 없습니다.");
            var parts = new List<string>();
            foreach (var loss in raid.Losses) parts.Add(Name(nameOf, loss.Item) + " " + loss.Quantity);
            if (parts.Count > 0) sb.Append('\n').Append(string.Join(" · ", parts));
            return sb.ToString();
        }

        /// <summary>시세 변동 표기(UI점검 §2): 오름 "▲5" 밝은 빨강, 내림 "▼3" 밝은 파랑, 변동 없음 "-" 흐린 색. 글자와 색을 함께 돌려준다.</summary>
        public static (string text, Color color) ChangeText(int delta)
        {
            if (delta > 0) return ("▲" + delta, UiColors.PriceUp);
            if (delta < 0) return ("▼" + (-delta), UiColors.PriceDown);
            return ("-", UiType.LabelColor.dark);
        }
    }
}
