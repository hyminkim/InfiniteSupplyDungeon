using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 길드 게시판: 날짜 배너 + 지난 밤 습격 유무 한 줄 + 그날의 소문 카드를 최신 날부터 아래로 쌓는다(최신이 맨 위, 하루 안의 순서는 그대로).
    /// 열릴 때와 새 날이 더해졌을 때 맨 위로 스크롤한다. 스크롤바는 내용이 넘칠 때만 보인다. 게시판 내용이 바뀐 것을 알아챌 때만 다시 만든다.
    /// </summary>
    public sealed class RumourBoardPanel : InfoPanel
    {
        [SerializeField] ScrollRect scroll;
        [SerializeField] RectTransform content;
        [SerializeField] BoardDayBanner dayBannerPrefab;
        [SerializeField] BoardRumourCard rumourCardPrefab;
        [SerializeField] TMP_Text emptyText;

        readonly List<GameObject> spawned = new List<GameObject>();
        int signature = -1;
        bool scrollPending;

        public ScrollRect Scroll => scroll;

        void OnEnable() => scrollPending = true;

        public override void Refresh(GameSession session, ItemTable items)
        {
            if (session == null) return;
            var board = session.RumourBoard;

            // 소문은 하루 단위로만 늘어난다 — 날짜 수와 소문 총수, 마지막 날짜로 바뀜을 알아챈다.
            int sig = board.Days.Count * 100003;
            foreach (var day in board.Days) sig = sig * 31 + day.Day * 97 + day.Rumours.Count + (day.RaidOccurred ? 7919 : 0);
            if (sig == signature) return;
            bool grew = signature != -1;
            signature = sig;

            Rebuild(board);
            if (grew) scrollPending = true;
        }

        /// <summary>1일 차 앞에는 지난 밤이 없으므로 습격 줄을 그리지 않는다.</summary>
        public static bool ShowsRaidLine(int day) => day > 1;

        void Rebuild(RumourBoard board)
        {
            // Destroy는 프레임 끝에 일어나므로, 먼저 꺼서 같은 프레임의 레이아웃에서 옛 카드가 새 카드와 겹쳐 보이지 않게 한다.
            foreach (var go in spawned)
            {
                if (go == null) continue;
                go.SetActive(false);
                Destroy(go);
            }
            spawned.Clear();

            if (emptyText != null) emptyText.gameObject.SetActive(board.Days.Count == 0);

            for (int d = board.Days.Count - 1; d >= 0; d--)
            {
                var day = board.Days[d]; // 최신 날부터
                var banner = Instantiate(dayBannerPrefab, content);
                banner.Set(day.Day);
                spawned.Add(banner.gameObject);

                // 전투 결과는 습격이 있었는지 없었는지만 올린다(수치는 아침 팝업에서만).
                if (ShowsRaidLine(day.Day))
                {
                    var raid = Instantiate(rumourCardPrefab, content);
                    raid.SetQuiet(day.RaidOccurred ? "지난 밤 습격이 있었다." : "지난 밤 습격은 없었다.");
                    spawned.Add(raid.gameObject);
                }

                if (day.Rumours.Count == 0)
                {
                    var quiet = Instantiate(rumourCardPrefab, content);
                    quiet.SetQuiet("조용한 하루였다.");
                    spawned.Add(quiet.gameObject);
                    continue;
                }

                foreach (var rumour in day.Rumours)
                {
                    var card = Instantiate(rumourCardPrefab, content);
                    card.Set(rumour.Text);
                    spawned.Add(card.gameObject);
                }
            }
        }

        void LateUpdate()
        {
            if (!scrollPending || scroll == null || content == null) return;
            scrollPending = false;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 1f; // 맨 위(최신 날)
        }
    }
}
