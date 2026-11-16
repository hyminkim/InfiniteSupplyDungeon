using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 스프라이트가 rect 너비에 맞춰 가로로 늘어나므로, 9-slice 위/아래 보더도 같은 가로 배율로 그려
    /// 핀·모서리 비율이 유지되게 한다: <c>pixelsPerUnitMultiplier</c>를 조절한다.
    /// <c>widthSource</c>를 지정하면 다른 이미지(예: 내비 바)의 너비 기준으로 계산해
    /// 금색 하이라이트가 내비 바와 같은 픽셀 배율을 쓰게 한다.
    /// Sliced 이미지에만 적용하며, 스프라이트·기준 너비가 바뀌면 다시 계산한다.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    public sealed class SliceFitWidth : MonoBehaviour
    {
        [SerializeField] Image widthSource;

        Image image;
        Sprite lastSprite;
        float lastWidth = -1f;

        void OnEnable() => Apply();

        void OnRectTransformDimensionsChange() => Apply();

        // 런타임 스킨 키 교체로 스프라이트가 바뀌거나, 기준 이미지의 크기만 바뀐 경우를 잡는다.
        void LateUpdate()
        {
            if (image == null || image.sprite != lastSprite) { Apply(); return; }
            var src = widthSource != null ? widthSource : image;
            if (!Mathf.Approximately(src.rectTransform.rect.width, lastWidth)) Apply();
        }

        void Apply()
        {
            if (image == null) image = GetComponent<Image>();
            if (image == null) return;
            lastSprite = image.sprite;
            if (image.type != Image.Type.Sliced) return;
            var src = widthSource != null ? widthSource : image;
            if (src.sprite == null) return;
            float rectWidth = src.rectTransform.rect.width;
            if (rectWidth <= 0.01f) return;
            lastWidth = rectWidth;
            float spriteWidth = src.sprite.rect.width;
            float basePpu = Mathf.Max(0.0001f, image.pixelsPerUnit); // 배율이 곱해지기 전 값
            // 기준 스프라이트 너비(px)가 기준 rect 너비(단위)에 대응되도록: multiplied ppu = spriteWidth / rectWidth.
            float multiplier = spriteWidth / (rectWidth * basePpu);
            if (!Mathf.Approximately(multiplier, image.pixelsPerUnitMultiplier)) image.pixelsPerUnitMultiplier = multiplier;
        }
    }
}
