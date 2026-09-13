using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// 패널 소유·활성화의 유일한 주체(Stage 4 ③ 결정) — 페이즈는 SetActive를 직접 건드리지 않고
    /// 이 클래스의 Show* 메서드만 호출한다. 각 메서드는 해당 루트만 켜고 나머지는 끈다(배타적 활성화).
    ///
    /// 로드맵 Stage 5는 "이벤트 구독/해제를 UIManager 한 곳에서 관리"를 요구했지만, 여기서는
    /// 반대로 구독이 아예 없다 — 데이터를 밀어 넣는(push) API로 만들면 패널 쪽 구독이 0이 되어
    /// 중복 구독 사고 자체가 사라지기 때문이다. 구독 관리 코드가 없는 것은 누락이 아니라 의도다.
    ///
    /// Presentation 계층 — App(GameContext 등)을 참조하지 않는다. 페이즈(App)가 Domain 값
    /// 타입을 밀어 넣어 준다.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("①아침")]
        [SerializeField] GameObject morningRoot;
        [SerializeField] NewsBoard newsBoard;

        [Header("②오전 공시")]
        [SerializeField] GameObject priceRoot;
        [SerializeField] PriceBoard priceBoard;

        [Header("③영업")]
        [Tooltip("매입/진열 패널과 확정 버튼을 담는 루트")]
        [SerializeField] GameObject tradingRoot;

        [Header("④결산")]
        [SerializeField] GameObject settlementRoot;
        [SerializeField] ReceiptPanel receiptPanel;

        [Header("⑤밤")]
        [Tooltip("전용 패널은 아직 없다 — SceneView는 Stage 5 마지막 항목이고 이번 범위 밖이다.")]
        [SerializeField] GameObject nightRoot;

        void Awake()
        {
            // 씬 배선이 아직 없을 수 있다 — 매 프레임/매일 반복되는 경로가 아니라 여기 한 번만 낸다.
            string missing = "";
            if (morningRoot == null) missing += "morningRoot ";
            if (newsBoard == null) missing += "newsBoard ";
            if (priceRoot == null) missing += "priceRoot ";
            if (priceBoard == null) missing += "priceBoard ";
            if (tradingRoot == null) missing += "tradingRoot ";
            if (settlementRoot == null) missing += "settlementRoot ";
            if (receiptPanel == null) missing += "receiptPanel ";
            if (nightRoot == null) missing += "nightRoot ";

            if (missing.Length > 0)
                Debug.LogWarning($"[{name}] 인스펙터 참조가 비어 있다: {missing.Trim()}", this);
        }

        public void ShowMorning(int day, DayResult lastResult)
        {
            ActivateOnly(morningRoot);
            if (newsBoard != null) newsBoard.Show(day, lastResult);
        }

        public void ShowQuote(int day, DailyQuote quote)
        {
            ActivateOnly(priceRoot);
            if (priceBoard != null) priceBoard.Show(day, quote);
        }

        public void ShowTrading()
        {
            ActivateOnly(tradingRoot);
        }

        public void ShowSettlement(DayResult result)
        {
            ActivateOnly(settlementRoot);
            if (receiptPanel != null) receiptPanel.Show(result);
        }

        public void ShowNight(DayResult result)
        {
            // 전용 패널이 없으므로 루트만 켠다 — SceneView(Stage 5 마지막 항목)는 이번 범위 밖이다.
            ActivateOnly(nightRoot);
        }

        /// <summary>루트 목록을 한 번 돌며 target만 켜고 나머지는 끈다. null인 루트는 건너뛴다.</summary>
        void ActivateOnly(GameObject target)
        {
            SetActiveIfNotNull(morningRoot, morningRoot == target);
            SetActiveIfNotNull(priceRoot, priceRoot == target);
            SetActiveIfNotNull(tradingRoot, tradingRoot == target);
            SetActiveIfNotNull(settlementRoot, settlementRoot == target);
            SetActiveIfNotNull(nightRoot, nightRoot == target);
        }

        static void SetActiveIfNotNull(GameObject go, bool active)
        {
            if (go != null) go.SetActive(active);
        }
    }
}
