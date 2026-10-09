using System.Text;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 아침 결과(지난 밤): 전투 등급 한 단어와 습격 결과(정확한 수치). 위험도·전투력 같은 숫자는 어디에도 없다.
    /// 임시 화면이라 Unity 기본 UI 모양으로 만들어져 있다(빌더 참고) — 정식 아트가 정해지면 다시 만든다.
    /// 1일차에는 아직 지난 밤이 없다.
    /// </summary>
    public sealed class MorningResultPanel : InfoPanel
    {
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text gradeText;
        [SerializeField] TMP_Text bodyText;

        public override void Refresh(GameSession session, ItemTable items, EventTable events)
        {
            if (session == null) return;
            var morning = session.Morning;

            if (morning == null)
            {
                Set(titleText, "지난 밤 결과");
                Set(gradeText, "");
                Set(bodyText, "첫날입니다. 아직 지난 밤 결과가 없습니다.");
                return;
            }

            Set(titleText, "지난 밤 결과 (DAY " + morning.Day + ")");
            Set(gradeText, "전투 결과: " + GradeLabel(morning.Grade));

            var sb = new StringBuilder();
            var raid = morning.Raid;
            if (raid == null || !raid.Occurred)
            {
                sb.Append("습격 없음");
            }
            else
            {
                sb.Append("습격을 당했습니다! 잃은 물건:\n");
                foreach (var loss in raid.Losses)
                    sb.Append("  ").Append(items != null ? items.DisplayNameOf(loss.Item) : loss.Item.ToString())
                      .Append(' ').Append(loss.Quantity).Append("개\n");
                sb.Append("합계 ").Append(raid.TotalLost).Append("개");
                if (raid.WarehouseNewlyDamaged) sb.Append("\n\n창고가 손상되어 용량이 60%로 줄었습니다.");
            }
            Set(bodyText, sb.ToString());
        }

        static string GradeLabel(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess: return "대성공";
                case OutcomeGrade.Success: return "성공";
                default: return "실패";
            }
        }

        static void Set(TMP_Text label, string text)
        {
            if (label != null) label.text = text;
        }
    }
}
