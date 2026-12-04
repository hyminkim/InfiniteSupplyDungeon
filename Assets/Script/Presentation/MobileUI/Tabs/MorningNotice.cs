using System;
using System.Collections.Generic;
using System.Text;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 영업 준비(아침)를 시작할 때 차례로 띄우는 팝업들의 문구. 순수 C#에 가깝다(색 문자열용 ColorUtility만 UnityEngine).
    /// 던전(공략했거나 기한이 임박했을 때만) → 습격(습격이 있던 날만: 방어 실패 + 창고·매대 손실, 손상되면 수리비) →
    /// 게임 오버(끝난 판만, 이때 소문·시세는 건너뛴다) → 오늘의 소문(새 소문이 있을 때만) → 오늘의 시세.
    /// 가운데 정렬·큰 글씨는 TMP 리치 텍스트 태그로 한다(팝업 본문 기본 정렬은 왼쪽 위).
    /// </summary>
    public static class MorningNotice
    {
        public const string DungeonTitle = "던전";
        public const string GameOverTitle = "게임 오버";
        public const string RaidTitle = "습격";
        public const string RumourTitle = "오늘의 소문";
        public const string QuoteTitle = "오늘의 시세";

        // 시세 등락 색(상승 빨강 · 하락 초록, 한국 증시 관례 — UiColors). 줄마다 변환하지 않게 한 번만 만든다.
        static readonly string RiseHex = ColorUtility.ToHtmlStringRGB(UiColors.Rise);
        static readonly string FallHex = ColorUtility.ToHtmlStringRGB(UiColors.Fall);

        /// <summary>기한 표기: 남은 날이 0이면 "D-Day", 아니면 "D-n".</summary>
        public static string DaysLeftText(int daysLeft) => daysLeft <= 0 ? "D-Day" : "D-" + daysLeft;

        /// <summary>던전 이름표: "던전 n".</summary>
        public static string DungeonLabel(int dungeonNumber) => "던전 " + dungeonNumber;

        /// <summary>
        /// 아침 던전 팝업 문구. 어젯밤 공략했으면 "공략 완료" 문구, 아니면 기한(D-n). 공략했거나 기한이 이틀 이하로 남았을 때만 띄우고
        /// 그 밖의 날과 게임 오버(<see cref="MorningReport.Defeat"/>)에서는 null(팝업을 건너뛴다) — 평소 기한은 상단 바가 보여 준다.
        /// </summary>
        public static string DungeonBody(MorningReport morning)
        {
            if (morning == null || morning.Defeat != DefeatReason.None) return null;
            if (morning.DungeonCleared) return "<align=center>던전 공략 완료! 새 던전이 열렸습니다.</align>";
            if (morning.DaysLeft > 2) return null;
            return "<align=center>던전 공략 기한: " + DaysLeftText(morning.DaysLeft) + "</align>";
        }

        /// <summary>게임 오버 사유별 본문. None이면 null.</summary>
        public static string GameOverBody(DefeatReason reason)
        {
            switch (reason)
            {
                case DefeatReason.TownDestroyed:
                    return "<align=center>기한 안에 던전을 공략하지 못했습니다.\n던전이 폭주해 마을이 멸망했습니다.</align>";
                case DefeatReason.RepairUnpaid:
                    return "<align=center>창고 수리비를 낼 돈이 없습니다.\n가게가 문을 닫았습니다.</align>";
                default:
                    return null;
            }
        }

        /// <summary>
        /// 습격 문구. 습격이 없었으면 한 줄. 있었으면 "방어 실패" + 잃은 개수와 품목별 수량,
        /// 창고가 손상된 상태(<paramref name="damaged"/>)면 용량 감소와 수리비(<paramref name="repairCost"/>)를 덧붙인다.
        /// </summary>
        public static string RaidBody(RaidReport raid, long repairCost, bool damaged, Func<ItemId, string> nameOf)
        {
            if (raid == null || !raid.Occurred) return "<align=center>습격이 발생하지 않았습니다.</align>";

            var sb = new StringBuilder();
            sb.Append("<align=center><b>방어 실패</b></align>\n");
            if (raid.TotalLost > 0) sb.Append("\n지난 밤 습격으로 창고·매대 물건 ").Append(raid.TotalLost).Append("개를 잃었습니다.");
            else sb.Append("\n도난당한 물품은 없습니다.");
            var parts = new List<string>();
            foreach (var loss in raid.Losses)
                parts.Add((nameOf != null ? nameOf(loss.Item) : loss.Item.ToString()) + " " + loss.Quantity);
            if (parts.Count > 0) sb.Append('\n').Append(string.Join(" · ", parts));
            if (damaged)
                sb.Append("\n\n창고가 손상되어 용량이 60%로 줄었습니다.\n수리비 ").Append(UiText.Gold(repairCost));
            return sb.ToString();
        }

        /// <summary>오늘의 소문: 한 줄에 하나, 앞에 "· ". 새 소문이 없으면 null(팝업을 건너뛴다).</summary>
        public static string RumourBody(IReadOnlyList<RumourView> rumours)
        {
            if (rumours == null || rumours.Count == 0) return null;
            var sb = new StringBuilder();
            for (int i = 0; i < rumours.Count; i++)
            {
                if (i > 0) sb.Append("\n\n"); // 소문 사이를 한 줄 비워 구분한다
                sb.Append("· ").Append(rumours[i].Text);
            }
            return sb.ToString();
        }

        /// <summary>
        /// 오늘의 시세 팝업 본문: 품목당 한 줄 "이름  120 G ▲5" / "▼3" / 등락이 없으면 "-". 재료와 완제품 사이는 한 줄 비운다.
        /// 등락 부분만 TMP 리치 텍스트 색으로 칠한다(▲ 빨강, ▼ 초록, "-"은 기본색).
        /// 행이 없으면 null(팝업을 건너뛴다).
        /// </summary>
        public static string QuoteBody(QuoteBoard quote, Func<ItemId, string> nameOf)
        {
            if (quote == null || quote.Rows == null || quote.Rows.Count == 0) return null;
            var sb = new StringBuilder();
            bool? lastMaterial = null;
            foreach (var row in quote.Rows)
            {
                if (sb.Length > 0) sb.Append(lastMaterial != row.IsMaterial ? "\n\n" : "\n");
                lastMaterial = row.IsMaterial;
                string name = nameOf != null ? nameOf(row.Item) : row.Item.ToString();
                string change = row.Delta > 0 ? $"<color=#{RiseHex}>▲{row.Delta}</color>"
                    : row.Delta < 0 ? $"<color=#{FallHex}>▼{-row.Delta}</color>"
                    : "-";
                sb.Append(name).Append("  ").Append(UiText.Gold(row.Price).Replace("G", " G")).Append(' ').Append(change);
            }
            return sb.ToString();
        }
    }
}
