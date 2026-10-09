using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// Image의 스프라이트를 키로 지정한다. Awake와 OnValidate(편집 모드 미리보기)에서 <see cref="SkinProvider"/>로 적용한다.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class SkinImage : MonoBehaviour
    {
        [SerializeField] string key;

        public string Key => key;

        void Awake() => Apply();

        void OnValidate() => Apply();

        /// <summary>런타임에 키를 바꾼다.</summary>
        public void SetKey(string newKey)
        {
            if (key == newKey) return;
            key = newKey;
            Apply();
        }

        void Apply()
        {
            var image = GetComponent<Image>();
            var provider = SkinProvider.Current;
            if (image == null || provider == null || string.IsNullOrEmpty(key)) return;
            var sprite = provider.Get(key);
            if (sprite != null) image.sprite = sprite;
        }
    }
}
