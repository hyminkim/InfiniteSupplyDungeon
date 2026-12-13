using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 끝 화면(UX-019): 패배(수리비 미지불) / 멸망(기한 초과). 전체 화면 덮개에 원인 한 줄 · 버틴 일수 · 최고 소지금과 [다시 하기] [타이틀로].
    /// 저장은 App(GameBootstrap)이 게임 오버 전이에서 이미 지웠다. [다시 하기]는 타이틀의 "새 게임"과 같이 이어하기를 끄고 로딩 씬으로 간다.
    /// ConfirmPopup처럼 루트는 늘 켜 두고 <c>panel</c>만 켜고 끈다(Awake에서 <see cref="Instance"/> 등록).
    /// </summary>
    public sealed class GameOverScreen : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text causeText;
        [SerializeField] TMP_Text daysValue;
        [SerializeField] TMP_Text goldValue;
        [SerializeField] Button retryButton;
        [SerializeField] Button titleButton;

        public static GameOverScreen Instance { get; private set; }

        public bool IsOpen => panel != null && panel.activeSelf;
        public string Title => titleText != null ? titleText.text : "";
        public string Cause => causeText != null ? causeText.text : "";

        void Awake()
        {
            Instance = this;
            if (retryButton != null) retryButton.onClick.AddListener(OnRetry);
            if (titleButton != null) titleButton.onClick.AddListener(OnTitle);
            if (panel != null) panel.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static string TitleOf(DefeatReason reason) => reason == DefeatReason.TownDestroyed ? "멸망" : "패배";

        /// <summary>원인 한 줄. 수리비 미지불은 낸 적 없는 수리비 금액을 밝힌다.</summary>
        public static string CauseOf(DefeatReason reason, long repairCost)
        {
            switch (reason)
            {
                case DefeatReason.RepairUnpaid: return "수리비 " + UiText.GoldSpaced(repairCost) + "를 내지 못했습니다";
                case DefeatReason.TownDestroyed: return "기한 안에 던전을 공략하지 못해 던전이 폭주했습니다";
                default: return "";
            }
        }

        public void Show(GameSession session, DefeatReason reason)
        {
            if (titleText != null) titleText.text = TitleOf(reason);
            if (causeText != null) causeText.text = CauseOf(reason, session != null ? session.Shop.Warehouse.RepairCost : 0L);
            if (daysValue != null) daysValue.text = (session != null ? session.DaysSurvived : 0) + "일";
            if (goldValue != null) goldValue.text = UiText.GoldSpaced(session != null ? session.MaxGold : 0L);
            if (panel != null) panel.SetActive(true);
        }

        // 타이틀의 새 게임과 같다: 이어하기를 끄고 로딩 씬(→ 게임 씬)으로. 저장은 이미 지워져 있다.
        void OnRetry()
        {
            SaveSlot.ContinueRequested = false;
            SceneManager.LoadScene(SceneNames.Loading);
        }

        void OnTitle() => SceneManager.LoadScene(SceneNames.Title);
    }
}
