using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// 탑뷰 상점 3분할(창고 · 매대 · 공방) · 카메라 이동 · 방문 연출을 맡는 Presentation 클래스.
    ///
    /// ⚠️ **지금은 뼈대다.** 탑뷰 상점 아트가 나오기 전까지 본문은 비어 있고, 씬에도 아직
    /// 배선하지 않는다. 계약(어떤 값이 밀려 들어오는지)만 먼저 고정해 아트가 준비되면
    /// 본문만 채우면 되게 한다.
    ///
    /// Presentation 계층 — App을 참조하지 않는다. 다른 패널과 같은 push API다(페이즈가 Domain
    /// 값 타입을 밀어 넣는다). 구독은 없다.
    ///
    /// ⚠️ **결정성 경고(로드맵 §4-3)**: 방문 연출에 난수가 필요하면 `UnityEngine.Random`을
    /// 절대 쓰지 마라. 밸런싱 재현이 조용히 깨지고 asmdef로도 못 막는다. 필요한 난수는 App이
    /// 시드 고정된 `System.Random`으로 뽑아 인자로 넘긴다.
    ///
    /// UIManager의 배타적 활성화 대상이 아니다 — 탑뷰 상점은 페이즈가 바뀌어도 계속 떠 있는
    /// 배경이므로, `HeaderDayText`처럼 배타 루트 바깥에 둔다.
    /// </summary>
    public class SceneView : MonoBehaviour
    {
        // Awake 인스펙터 null 검사를 넣지 않는다 — 이 클래스는 아직 씬에 배선하지 않았으므로
        // 검사를 넣으면 플레이 모드에서 매번 경고가 뜬다("0 play-mode warnings" 검증 기준이 깨진다).
        // 씬 배선이 실제로 이뤄지는 시점(아트 반영)에 UIManager처럼 Awake 검사를 추가한다.

        [Header("탑뷰 상점")]
        [SerializeField] Transform storageZone; // 창고 구역 루트
        [SerializeField] Transform stallZone; // 매대 구역 루트
        [SerializeField] Transform workshopZone; // 공방 구역 루트
        [SerializeField] Transform visitorRoot; // 방문 연출용 모험가 오브젝트가 붙을 자리
        [SerializeField] Camera sceneCamera; // 3분할 사이를 오가는 카메라

        /// <summary>구역별 점유 상태(창고/매대/공방의 재고·용량)를 화면에 반영한다. ③영업 진입과 주문 변경 때 불릴 자리다.</summary>
        public void Refresh(ShopState shop)
        {
            // TODO(아트) 3분할 구역에 재고량만큼 오브젝트를 배치한다. 용량 대비 점유율로 "꽉 찬" 표현을 준다.
        }

        /// <summary>⑤밤의 방문/전투 결과를 연출로 재생한다. 판정은 이미 Domain에서 끝났으므로 여기서는 재생만 한다.</summary>
        public void PlayVisit(DayResult result)
        {
            // TODO(아트) 모험가 방문 → 구매 → 던전 출발 순서로 연출한다.
            // ⚠️ 연출에 난수가 필요하면 UnityEngine.Random이 아니라 App이 넘겨준 시드 고정 난수를 쓴다(로드맵 §4-3).
        }
    }
}
