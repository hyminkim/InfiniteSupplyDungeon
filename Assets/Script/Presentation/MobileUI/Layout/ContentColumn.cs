using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 가운데 정렬된 콘텐츠 열. 폭 = min(부모 폭, <see cref="maxWidth"/>), 높이는 부모 전체.
    /// 넓은 화면(태블릿·4:5)에서 UI가 한없이 늘어나지 않게 한다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class ContentColumn : MonoBehaviour
    {
        [SerializeField] float maxWidth = 1080f;

        float lastParentWidth = -1f;

        void OnEnable() => Apply();

        void LateUpdate()
        {
            if (transform.parent is RectTransform parent && !Mathf.Approximately(parent.rect.width, lastParentWidth)) Apply();
        }

        public void Apply()
        {
            var rt = (RectTransform)transform;
            if (!(rt.parent is RectTransform parent)) return;

            float width = Mathf.Min(parent.rect.width, maxWidth);
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, 0f);
            rt.anchoredPosition = Vector2.zero;
            lastParentWidth = parent.rect.width;
        }
    }
}
