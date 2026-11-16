using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 9-slice 버튼 스프라이트의 높이를 버튼 높이에 정확히 맞춘다: <c>pixelsPerUnitMultiplier</c>를 조절해
    /// 양 끝 캡(과 리벳)이 균일하게 축소/확대되고 가운데만 가로로 늘어난다(캡을 줄이지 않고 가운데를 늘이는 방식).
    /// Sliced 이미지에만 적용하며, 스프라이트가 바뀌거나(SkinImage.SetKey) 크기가 바뀌면 다시 계산한다.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    public sealed class SliceFitHeight : MonoBehaviour
    {
        Image image;
        Sprite lastSprite;

        void OnEnable() => Apply();

        void OnRectTransformDimensionsChange() => Apply();

        // 런타임 스킨 키 교체(SetKey)로 스프라이트가 바뀐 경우를 잡는다.
        void LateUpdate()
        {
            if (image == null || image.sprite != lastSprite) Apply();
        }

        void Apply()
        {
            if (image == null) image = GetComponent<Image>();
            if (image == null) return;
            var sprite = image.sprite;
            lastSprite = sprite;
            if (sprite == null || image.type != Image.Type.Sliced) return;
            float rectHeight = ((RectTransform)transform).rect.height;
            if (rectHeight <= 0.01f) return;
            float basePpu = Mathf.Max(0.0001f, image.pixelsPerUnit); // 배율이 곱해지기 전 값
            // 스프라이트 높이(px)가 rect 높이(단위)에 정확히 대응되도록: multiplied ppu = spriteHeight / rectHeight.
            float multiplier = sprite.rect.height / (rectHeight * basePpu);
            if (!Mathf.Approximately(multiplier, image.pixelsPerUnitMultiplier)) image.pixelsPerUnitMultiplier = multiplier;
        }
    }
}
