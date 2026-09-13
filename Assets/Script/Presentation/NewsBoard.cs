using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// ①아침 소문 게시판 + ①′ 손실 보고(기획서 §8 06번 요소 ①). 둘을 별도 클래스로 쪼개지
    /// 않은 이유: 같은 아침 화면에 같이 뜨고, 손실 보고 쪽은 클래스 하나를 더 늘릴 만큼
    /// 로직이 없다(RaidLoss 필드를 줄 단위로 나열하는 것뿐).
    ///
    /// ★ 여기는 정확한 수치를 그대로 그리는 유일한 화면이다(기획서 §11 확정 3번) —
    /// 약탈/폐기/용량 손실 수치는 소문처럼 모호하게 만들지 않는다.
    /// 반대로 result.Combat의 PartyPower/DungeonRisk/SuccessChancePercent는 원인 수치이므로
    /// 절대 그리면 안 된다(기획서 §4.3) — 성공/실패와 사상자만 다른 화면(있다면)의 몫이다.
    ///
    /// 주의: Assets/Art/Fonts/MalgunGothic SDF.asset의 아틀라스에 문구 글리프가 없으면
    /// □로 보인다(로드맵 §4-9).
    ///
    /// Presentation 계층 — Domain(DayResult)·Data(EventTable·ItemTable)만 받는다.
    /// </summary>
    public class NewsBoard : MonoBehaviour
    {
        [Header("데이터")]
        [SerializeField] EventTable eventTable;
        [SerializeField] ItemTable itemTable;

        [Header("소문")]
        [SerializeField] TMP_Text dayText;
        [SerializeField] TMP_Text sourceText;
        [SerializeField] TMP_Text phraseText;
        [SerializeField] GameObject newBadge;

        [Header("손실 보고")]
        [SerializeField] GameObject lossReportRoot;
        [Tooltip("씬에서 비활성 상태로 둔다. 갱신마다 이 템플릿 자체가 아니라 Instantiate한 클론을 켠다.")]
        [SerializeField] TMP_Text lossLineTemplate;
        [SerializeField] Transform lossLineParent;

        /// <summary>드라이버(UIManager)가 ①아침마다 호출한다.</summary>
        public void Show(int day, DayResult result)
        {
            if (dayText != null) dayText.text = $"Day {day}";

            if (result == null)
            {
                // 첫날 아침에는 지나간 밤이 없다.
                SetText(phraseText, "아직 지나간 밤이 없다.");
                SetText(sourceText, "");
                if (newBadge != null) newBadge.SetActive(false);
                if (lossReportRoot != null) lossReportRoot.SetActive(false);
                return;
            }

            ShowPhrase(result.NewsPhraseId);
            if (newBadge != null) newBadge.SetActive(true);

            ShowLossReport(result.Raid);
        }

        void ShowPhrase(int phraseId)
        {
            // 문구 풀에 placeholder 1개뿐인 상태가 정상이므로, 범위를 벗어나도 경고를 내지 않는다.
            NewsPhrase phrase = null;
            if (phraseId != NewsModel.NoPhrase && eventTable != null
                && phraseId >= 0 && phraseId < eventTable.Phrases.Count)
            {
                phrase = eventTable.Phrases[phraseId];
            }

            if (phrase == null)
            {
                SetText(phraseText, "조용한 아침이다.");
                SetText(sourceText, "");
                return;
            }

            SetText(phraseText, phrase.text);
            SetText(sourceText, phrase.source);
        }

        void ShowLossReport(RaidLoss raid)
        {
            if (lossReportRoot == null) return;

            if (raid.IsQuiet)
            {
                lossReportRoot.SetActive(false);
                return;
            }

            lossReportRoot.SetActive(true);
            ClearLossLines();

            foreach (var id in ItemIds.Materials) AddLootedAndDiscarded(id, raid);
            foreach (var id in ItemIds.Products) AddLootedAndDiscarded(id, raid);

            if (raid.StorageCapacityLost != 0) AddLossLine($"창고 용량 -{raid.StorageCapacityLost:N0}");
            if (raid.StallCapacityLost != 0) AddLossLine($"매대 용량 -{raid.StallCapacityLost:N0}");
        }

        void AddLootedAndDiscarded(ItemId id, RaidLoss raid)
        {
            string label = ItemLabels.Of(itemTable, id);

            int looted = raid.Looted[id];
            if (looted != 0) AddLossLine($"{label} {looted:N0}개 약탈");

            int discarded = raid.Discarded[id];
            if (discarded != 0) AddLossLine($"{label} {discarded:N0}개 폐기");
        }

        void ClearLossLines()
        {
            if (lossLineParent == null) return;

            for (int i = lossLineParent.childCount - 1; i >= 0; i--)
            {
                Destroy(lossLineParent.GetChild(i).gameObject);
            }
        }

        void AddLossLine(string text)
        {
            if (lossLineTemplate == null || lossLineParent == null) return;

            var line = Instantiate(lossLineTemplate, lossLineParent);
            line.text = text;
            line.gameObject.SetActive(true);
        }

        static void SetText(TMP_Text target, string value)
        {
            if (target != null) target.text = value;
        }
    }
}
