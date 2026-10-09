using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 부모(이 RectTransform) 영역을 스프라이트 비율을 유지한 채 꽉 채운다(넘치는 부분은 잘림 — 부모에 RectMask2D를 둔다).
    /// <see cref="anchorY"/>가 세로로 어느 부분을 남길지 정한다: 0 = 아트의 아래쪽 유지(위쪽은 상단 바가 가린다), 1 = 위쪽 유지.
    /// 스프라이트가 바뀌면(탭 전환) 다음 LateUpdate에 다시 맞춘다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class CoverImage : MonoBehaviour
    {
        [SerializeField] Image art;
        [Range(0f, 1f)] [SerializeField] float anchorY = 0f;
        [Tooltip("가로로 어느 부분을 남길지: 0.5 = 가운데, 1 = 오른쪽 유지. 영업 화면처럼 오른쪽에 핵심(카운터)이 있는 아트용.")]
        [Range(0f, 1f)] [SerializeField] float anchorX = 0.5f;

        [Tooltip("0보다 크면 세로 기준 크기를 min(부모 높이, 이 값)으로 제한한다. 가로로 긴 그림이 세로로 긴 화면에서 너무 확대되지 않게 한다(남는 세로는 비어 있다).")]
        [SerializeField] float maxHeight = 0f;

        Sprite lastSprite;
        Vector2 lastSize = new Vector2(-1f, -1f);

        void OnEnable() => Apply();

        void LateUpdate()
        {
            if (art == null) return;
            var size = ((RectTransform)transform).rect.size;
            if (art.sprite != lastSprite || size != lastSize) Apply();
        }

        public void Apply()
        {
            if (art == null) return;
            var rt = (RectTransform)transform;
            var child = art.rectTransform;
            var sprite = art.sprite;
            Vector2 parentSize = rt.rect.size;

            lastSprite = sprite;
            lastSize = parentSize;
            if (sprite == null || sprite.rect.width <= 0f || sprite.rect.height <= 0f) return;

            Vector2 spriteSize = sprite.rect.size;
            float targetHeight = maxHeight > 0f ? Mathf.Min(parentSize.y, maxHeight) : parentSize.y;
            float scale = Mathf.Max(parentSize.x / spriteSize.x, targetHeight / spriteSize.y);

            child.anchorMin = new Vector2(anchorX, anchorY);
            child.anchorMax = new Vector2(anchorX, anchorY);
            child.pivot = new Vector2(anchorX, anchorY);
            child.sizeDelta = spriteSize * scale;
            child.anchoredPosition = Vector2.zero;
        }
    }
}
