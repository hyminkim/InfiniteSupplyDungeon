using System.Collections.Generic;
using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 영업 준비(아침)를 시작할 때 띄우는 지난 밤 결과 팝업의 문구. 순수 C#이다.
    /// 첫 줄은 "전투 성공, 습격 없음" / "전투 실패, 습격 없음" / "전투 실패, 습격 발생" 꼴이고,
    /// 습격이 있었으면 잃은 창고 물건을 정확한 수치로 덧붙인다(습격은 창고만 털어 매대 손실은 없다).
    /// </summary>
    public static class MorningNotice
    {
        public const string Title = "지난 밤 결과";

        public static string GradeLabel(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return "대성공";
                case OutcomeGrade.Success: return "성공";
                default: return "실패";
            }
        }

        public static string Build(MorningReport morning, ItemTable items)
        {
            var raid = morning.Raid;
            bool occurred = raid != null && raid.Occurred;

            var sb = new StringBuilder();
            sb.Append("<b>전투 ").Append(GradeLabel(morning.Grade)).Append(", ").Append(occurred ? "습격 발생" : "습격 없음").Append("</b>");
            if (!occurred) return sb.ToString();

            sb.Append("\n\n창고 손실 ").Append(raid.TotalLost).Append("개");
            var parts = new List<string>();
            foreach (var loss in raid.Losses)
                parts.Add((items != null ? items.DisplayNameOf(loss.Item) : loss.Item.ToString()) + " " + loss.Quantity);
            if (parts.Count > 0) sb.Append('\n').Append(string.Join(" · ", parts));
            if (raid.WarehouseNewlyDamaged) sb.Append("\n\n창고가 손상되어 용량이 60%로 줄었습니다.");
            return sb.ToString();
        }
    }
}
