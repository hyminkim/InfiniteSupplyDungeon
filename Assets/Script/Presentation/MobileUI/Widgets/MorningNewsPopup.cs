using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 아침 소식(UX-001~004): 습격 · 소문 · 시세 팝업 세 장을 한 장으로 합친 모달. 씬에 하나, <see cref="Instance"/>로 부른다.
    /// 위에서부터 (스크롤) 경고 줄(기한 임박 / 던전 공략) → 어젯밤 결과 → 오늘의 소문(+ "앞으로 일어날 일의 단서") → 오늘의 시세 표(UI-031: 원재료/가공품 묶음,
    /// 아이콘·품목·오늘·변동·D-1, 사건 영향 표식 ◆). 아래 [확인] / [자세히](정보 탭 시세로 이동), 창고가 손상된 채면 [수리하기].
    /// ConfirmPopup처럼 루트는 늘 켜 두고(Awake에서 Instance 등록) 모달 오브젝트만 켜고 끈다. 뒤쪽은 어두운 막이 막는다.
    /// </summary>
    public sealed class MorningNewsPopup : MonoBehaviour
    {
        [Serializable]
        public class Row
        {
            public SkinImage icon;
            public TMP_Text itemName;
            public GameObject eventMark;
            public TMP_Text today;
            public TMP_Text change;
            public TMP_Text previous;
        }

        [SerializeField] GameObject modal;
        [Tooltip("모달 틀(튜토리얼 하이라이트용)")]
        [SerializeField] RectTransform frame;
        [Tooltip("뒤쪽을 막는 어두운 막(튜토리얼 상단 바 안내 때 잠시 숨긴다)")]
        [SerializeField] Image dim;
        [SerializeField] TMP_Text dayText;
        [SerializeField] ScrollRect scroll;

        [Header("경고")]
        [SerializeField] GameObject warningGroup;
        [SerializeField] TMP_Text deadlineLine;
        [SerializeField] TMP_Text clearedLine;

        [Header("어젯밤 결과")]
        [SerializeField] GameObject nightGroup;
        [SerializeField] TMP_Text nightLine;
        [SerializeField] TMP_Text raidLine;
        [SerializeField] TMP_Text damagedLine;

        [Header("오늘의 소문")]
        [SerializeField] GameObject rumourGroup;
        [SerializeField] TMP_Text rumourText;

        [Header("오늘의 시세")]
        [Tooltip("재료(마석 마지막) → 완제품 순서. ItemIds.Materials + ItemIds.Products")]
        [SerializeField] Row[] rows;
        [SerializeField] GameObject legend;

        [Header("버튼")]
        [SerializeField] Button confirmButton;
        [SerializeField] Button detailButton;
        [SerializeField] Button repairButton;

        public static MorningNewsPopup Instance { get; private set; }

        GameSession session;
        Action onClose;
        Action onDetail;
        bool wired;

        public bool IsOpen => modal != null && modal.activeSelf;
        public RectTransform Frame => frame;
        /// <summary>튜토리얼 하이라이트 대상: 아침 소식 틀 전체.</summary>
        public RectTransform HighlightRect => frame;
        public bool BackdropVisible => dim == null || dim.enabled;
        public int RowCount => rows != null ? rows.Length : 0;
        public bool RepairVisible => repairButton != null && repairButton.gameObject.activeSelf;
        public bool LegendVisible => legend != null && legend.activeSelf;
        public Button ConfirmButton => confirmButton;
        public Button DetailButton => detailButton;
        public Button RepairButton => repairButton;
        public string NightText => nightLine != null && nightLine.gameObject.activeSelf ? nightLine.text : "";
        public string RaidText => raidLine != null && raidLine.gameObject.activeSelf ? raidLine.text : "";
        public string DeadlineText => deadlineLine != null && deadlineLine.gameObject.activeSelf ? deadlineLine.text : "";
        public string ClearedText => clearedLine != null && clearedLine.gameObject.activeSelf ? clearedLine.text : "";
        public string RumourBody => rumourGroup != null && rumourGroup.activeSelf && rumourText != null ? rumourText.text : "";
        public Row RowAt(int index) => rows[index];

        void Awake()
        {
            Instance = this;
            if (dim == null && modal != null) { var t = modal.transform.Find("Dim"); if (t != null) dim = t.GetComponent<Image>(); }
            Wire();
            if (modal != null) modal.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirm);
            if (detailButton != null) detailButton.onClick.AddListener(OnDetail);
            if (repairButton != null) repairButton.onClick.AddListener(OnRepair);
        }

        /// <summary>
        /// 연다. <paramref name="morning"/>이 null이면(1일차·불러온 직후) 어젯밤 줄과 경고는 없다.
        /// [확인]은 닫고 <paramref name="onCloseAction"/>, [자세히]는 닫고 <paramref name="onDetailAction"/>(그다음 onCloseAction) — 둘 다 아침 흐름을 이어 간다.
        /// </summary>
        public void Show(GameSession s, ItemTable items, MorningReport morning, Action onCloseAction, Action onDetailAction)
        {
            Wire();
            session = s;
            onClose = onCloseAction;
            onDetail = onDetailAction;
            Func<ItemId, string> nameOf = id => items != null ? items.DisplayNameOf(id) : id.ToString();

            if (dayText != null) dayText.text = "DAY " + s.Day;

            // 1. 경고 줄: 기한 임박(폭주까지 2일 이하) / 어젯밤 던전 공략
            string deadline = morning != null && !morning.DungeonCleared
                ? MorningNotice.DeadlineWarning(morning.DaysLeft, s.Dungeon != null ? s.Dungeon.HpRatio : 1f)
                : null;
            bool cleared = morning != null && morning.DungeonCleared;
            Set(deadlineLine, deadline, UiColors.Warning);
            Set(clearedLine, cleared ? MorningNotice.ClearedLine : null, UiColors.Gold);
            if (warningGroup != null) warningGroup.SetActive(deadline != null || cleared);

            // 2. 어젯밤 결과(1일차에는 없다)
            string night = MorningNotice.NightResultLine(morning, nameOf);
            string raid = morning != null ? MorningNotice.RaidLine(morning.Raid, nameOf) : null;
            bool damaged = morning != null && morning.Raid != null && morning.Raid.Occurred && s.Shop.Warehouse.Damaged;
            Set(nightLine, night, UiColors.Bright);
            Set(raidLine, raid, UiColors.Cream);
            Set(damagedLine, damaged ? MorningNotice.DamagedLine(s.Shop.Warehouse.RepairCost) : null, UiColors.Warning);
            if (nightGroup != null) nightGroup.SetActive(night != null);

            // 3. 오늘의 소문(새 소문이 없으면 구역째 숨긴다)
            var rumours = morning != null ? morning.Rumours : RumoursOfDay(s, s.Day);
            bool anyRumour = rumours != null && rumours.Count > 0;
            if (rumourGroup != null) rumourGroup.SetActive(anyRumour);
            if (anyRumour && rumourText != null)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < rumours.Count; i++)
                {
                    if (i > 0) sb.Append('\n');
                    sb.Append("· ").Append(rumours[i].Text);
                }
                rumourText.text = sb.ToString();
            }

            // 4. 오늘의 시세
            FillQuote(s, nameOf);

            // 버튼: 창고가 손상된 채면 [수리하기](RepairDefeatEndsGame이 꺼진 설정에서만 생긴다)
            if (repairButton != null) repairButton.gameObject.SetActive(damaged);

            if (modal != null) modal.SetActive(true);
            if (scroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)scroll.content);
                scroll.verticalNormalizedPosition = 1f;
            }
        }

        void FillQuote(GameSession s, Func<ItemId, string> nameOf)
        {
            var days = s.QuoteHistory.Days;
            var today = s.Quote;
            bool anyMark = false;
            int index = 0;
            foreach (var id in ItemIds.Materials) anyMark |= FillRow(index++, today, days, id, nameOf);
            foreach (var id in ItemIds.Products) anyMark |= FillRow(index++, today, days, id, nameOf);
            if (legend != null) legend.SetActive(anyMark);
        }

        bool FillRow(int index, QuoteBoard today, System.Collections.Generic.IReadOnlyList<QuoteBoard> days, ItemId id, Func<ItemId, string> nameOf)
        {
            if (rows == null || index >= rows.Length || rows[index] == null) return false;
            var row = rows[index];
            var quote = today.RowOf(id);
            if (row.icon != null) row.icon.SetKey(SkinKeys.Icon(id));
            if (row.itemName != null) row.itemName.text = nameOf(id);
            if (row.eventMark != null) row.eventMark.SetActive(quote.EventAffected);
            if (row.today != null) row.today.text = UiText.GoldSpaced(quote.Price);
            if (row.change != null)
            {
                var (text, color) = MorningNotice.ChangeText(quote.Delta);
                row.change.text = text;
                row.change.color = color;
            }
            // D-1 가격: 기록의 인덱스 1(어제). 없으면 "-".
            if (row.previous != null) row.previous.text = days.Count > 1 ? UiText.GoldSpaced(days[1].RowOf(id).Price) : "-";
            return quote.EventAffected;
        }

        static void Set(TMP_Text text, string value, Color color)
        {
            if (text == null) return;
            text.gameObject.SetActive(value != null);
            if (value == null) return;
            text.text = value;
            text.color = color;
        }

        static System.Collections.Generic.IReadOnlyList<RumourView> RumoursOfDay(GameSession s, int day)
        {
            foreach (var entry in s.RumourBoard.Days)
                if (entry.Day == day) return entry.Rumours;
            return null;
        }

        /// <summary>뒤쪽 어두운 막을 보이거나 숨긴다(튜토리얼이 상단 바를 비출 때 막이 바를 가리지 않게). 입력 차단은 유지한다.</summary>
        public void SetBackdropVisible(bool visible) { if (dim != null) dim.enabled = visible; }

        public void Close()
        {
            if (modal != null) modal.SetActive(false);
        }

        void OnConfirm()
        {
            var action = onClose;
            Close();
            action?.Invoke();
        }

        void OnDetail()
        {
            var detail = onDetail;
            var action = onClose;
            Close();
            detail?.Invoke();
            action?.Invoke();
        }

        // 수리: 성공하면 닫고 흐름을 잇는다(옛 습격 팝업과 같다). 골드가 모자라 거절되면 토스트만 띄우고 열어 둔다.
        void OnRepair()
        {
            if (session == null) return;
            var result = session.RepairWarehouse();
            if (!result.Ok)
            {
                Toast.Show(UiText.ErrorText(result.Error));
                return;
            }
            Toast.Show("창고를 수리했습니다");
            var action = onClose;
            Close();
            action?.Invoke();
        }
    }
}
