using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// 캔버스 바로 밑에 깔리는 16:9 고정 액자. 모든 UI 루트는 이 밑으로 들어간다.
    ///
    /// UI는 16:9(캔버스 단위 800x450) 기준으로 배치돼 있는데, `CanvasScaler`가 가로 기준
    /// 매칭(match=0)이라 캔버스 폭은 항상 800으로 고정되고 **높이만** 화면 비율을 따라 변한다.
    /// 16:10 화면(1440x900)이면 캔버스가 800x500이 되면서 상/하단 앵커가 벌어지고 중앙 기준
    /// 요소가 밀린다 — 게임 뷰를 Free Aspect로 놓았을 때 깨지는 것과 같은 현상이다.
    ///
    /// 이 액자는 rect를 <see cref="designSize"/>로 못 박고, 부모(캔버스) rect 안에 들어가는
    /// 최대 배율을 localScale에 한 번에 걸어 준다. rect 크기가 변하지 않으므로 자식들의
    /// 앵커·offset 계산이 화면 비율과 무관하게 항상 배치 당시와 똑같다. 남는 공간은 여백
    /// (위아래 또는 좌우 레터박스)으로 비워 둔다.
    ///
    /// ⚠️ `AspectRatioFitter`(FitInParent)는 배율이 아니라 **rect 크기**를 줄이기 때문에
    /// 21:9처럼 세로가 부족한 화면에서 액자가 800보다 좁아지고, 고정 크기 자식들이 다시
    /// 어긋난다. 그래서 쓰지 않는다.
    ///
    /// Presentation 계층 — 레이아웃만 만진다. 도메인도 페이즈도 모른다.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class UiSafeFrame : MonoBehaviour
    {
        [Tooltip("UI를 배치한 기준 rect(캔버스 단위). CanvasScaler가 가로 기준이라 x는 참조 해상도 폭(800)과 같고, y는 그 폭을 16:9로 나눈 값이다.")]
        [SerializeField] Vector2 designSize = new Vector2(800f, 450f);

        RectTransform self;
        Vector2 lastParentSize = Vector2.zero;

        void OnEnable()
        {
            lastParentSize = Vector2.zero; // 캐시를 비워 다음 Apply가 반드시 한 번 돌게 한다
            Apply();
        }

        // 부모(캔버스) rect가 변하면 자식에게도 전파돼 여기로 들어온다. 다만 전파를 놓치는
        // 경우(에디터 도중 부모 교체 등)가 있어 Update 폴링을 함께 둔다 — 부모 크기가 그대로면
        // 아무것도 하지 않으므로 비용은 비교 두 번이다.
        void OnRectTransformDimensionsChange() => Apply();

        void Update() => Apply();

#if UNITY_EDITOR
        void OnValidate()
        {
            lastParentSize = Vector2.zero;
            Apply();
        }
#endif

        void Apply()
        {
            if (self == null) self = (RectTransform)transform;
            if (!(transform.parent is RectTransform parent)) return;
            if (designSize.x <= 0f || designSize.y <= 0f) return;

            Vector2 available = parent.rect.size;
            if (available.x <= 0f || available.y <= 0f) return;
            if (available == lastParentSize) return;
            lastParentSize = available;

            // 부모 rect 한가운데에 기준 rect를 그대로 띄운다 — 크기는 절대 변하지 않는다
            self.anchorMin = self.anchorMax = self.pivot = new Vector2(0.5f, 0.5f);
            self.anchoredPosition = Vector2.zero;
            self.sizeDelta = designSize;

            float scale = Mathf.Min(available.x / designSize.x, available.y / designSize.y);
            self.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
