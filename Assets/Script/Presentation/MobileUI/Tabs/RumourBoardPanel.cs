using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 길드 게시판: 날짜 배너 + 지난 밤 습격 유무 한 줄 + 그날의 소문 카드를 오래된 날부터 아래로 쌓는다(최신이 맨 아래).
    /// 열릴 때와 새 날이 더해졌을 때 맨 아래로 스크롤한다. 게시판 내용이 바뀐 것을 알아챌 때만 다시 만든다.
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

        public static string IconKey(RumourSource source) =>
            source == RumourSource.Tavern ? SkinKeys.IconRumourTavern : SkinKeys.IconRumourGuild;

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

        void Rebuild(RumourBoard board)
        {
            foreach (var go in spawned) if (go != null) Destroy(go);
            spawned.Clear();

            if (emptyText != null) emptyText.gameObject.SetActive(board.Days.Count == 0);

            foreach (var day in board.Days)
            {
                var banner = Instantiate(dayBannerPrefab, content);
                banner.Set(day.Day);
                spawned.Add(banner.gameObject);

                // 전투 결과는 습격이 있었는지 없었는지만 올린다(수치는 아침 팝업에서만).
                var raid = Instantiate(rumourCardPrefab, content);
                raid.SetQuiet(day.RaidOccurred ? "지난 밤 습격이 있었다." : "지난 밤 습격은 없었다.");
                spawned.Add(raid.gameObject);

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
                    // TODO(step 4): 소문 문구는 ContentTable(RumourSpec)에서 PhraseId로 찾는다. 도메인 소문이 비어 있는 동안은 그려질 카드가 없다.
                    card.Set(rumour.Source, "#" + rumour.PhraseId);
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
            scroll.verticalNormalizedPosition = 0f;
        }
    }
}
