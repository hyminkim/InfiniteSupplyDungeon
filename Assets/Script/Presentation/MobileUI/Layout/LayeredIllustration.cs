using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 일러스트 레이어 2~3장(뒤→앞)을 정렬해 겹쳐 쌓고, 기본은 부모(이 RectTransform)를 <see cref="CoverImage"/>처럼 꽉 채운다
    /// (넘치는 부분은 잘림 — 부모에 RectMask2D를 둔다). <see cref="fitInside"/>가 켜지면 반대로 아트 전체가 영역 안에 들어오도록
    /// 줄여 맞추고(contain, 위쪽 <see cref="topInset"/>은 비움), 남는 좌우·위쪽은 <see cref="backdrop"/>(뒤 레이어를 cover로 키워
    /// <see cref="backdropDim"/>만큼 어둡게 한 복제)으로 채운다. 기준 레이어(layers[0])로 배율을 정하고,
    /// 나머지 레이어는 가로 폭을 기준 레이어에 맞춘다(픽셀 크기가 달라도 같은 폭이 된다). 모든 레이어는 (anchorX, anchorY)에 피벗을 두므로
    /// 더 짧은 레이어는 anchorY=0일 때 바닥에 맞춰진다. 세로로 넘치는 부분 중 어디를 보일지는 <see cref="SetFocusY"/>가 정한다.
    /// 움직임(패럴랙스)은 기본적으로 꺼져 있다(parallaxPixels = 0). parallaxPixels를 0보다 크게 하면 앞 레이어일수록 크게 흔들리고,
    /// 이때 가장자리가 드러나지 않도록 배율에 흔들림 폭만큼 여유를 둔다.
    /// 레이어마다 별도 GameObject(Back/Mid/Fore)라 나중에 Animator나 스프라이트 교체 애니메이션을 붙일 수 있다(<see cref="SetLayerKey"/>).
    /// 레이어 스프라이트가 없으면 <see cref="TrySetKeys"/>가 false를 돌려주고, 호출한 쪽이 단일 일러스트로 폴백한다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class LayeredIllustration : MonoBehaviour
    {
        [Tooltip("뒤→앞 순서. 각 SkinImage와 같은 오브젝트의 Image를 쓴다. 첫 레이어가 크기 기준이다.")]
        [SerializeField] SkinImage[] layers;
        [Range(0f, 1f)] [SerializeField] float anchorX = 0.5f;
        [Range(0f, 1f)] [SerializeField] float anchorY = 0f;

        [Tooltip("true면 아트 전체가 보이도록 영역 안에 맞춘다(contain). false면 영역을 꽉 채운다(cover, 넘치는 부분은 잘림).")]
        [SerializeField] bool fitInside = false;
        [Tooltip("fitInside일 때 영역 위쪽에서 비워 둘 높이(상단 바가 겹치는 만큼, 캔버스 단위).")]
        [SerializeField] float topInset = 0f;
        [Tooltip("fitInside일 때 남는 영역을 채우는 배경 이미지(뒤 레이어를 cover로 키워 어둡게 복제). 없으면 비워 둔다.")]
        [SerializeField] Image backdrop;
        [Range(0f, 1f)] [SerializeField] float backdropDim = 0.45f;

        [Tooltip("0보다 크면 세로 기준 크기를 min(부모 높이, 이 값)으로 제한한다(CoverImage.maxHeight와 같다).")]
        [SerializeField] float maxHeight = 0f;

        [Tooltip("가장 앞 레이어의 좌우 흔들림 폭(캔버스 단위). 기본 0 = 움직이지 않는다. 0보다 크게 하면 패럴랙스가 켜진다.")]
        [SerializeField] float parallaxPixels = 0f;
        [Tooltip("흔들림 한 주기(초).")]
        [SerializeField] float parallaxPeriod = 9f;

        Sprite lastSprite;
        Vector2 lastSize = new Vector2(-1f, -1f);
        float baseY; // fitInside 모드에서 모든 레이어의 바닥선 y

        /// <summary>
        /// 레이어 키를 적용한다. 키 수가 레이어 수 이하여야 하고(남는 레이어는 꺼진다), 스킨에 없는 키가 있으면 아무것도 바꾸지 않고 false.
        /// </summary>
        public bool TrySetKeys(string[] keys)
        {
            if (layers == null || keys == null || keys.Length == 0 || keys.Length > layers.Length) return false;
            var provider = SkinProvider.Current;
            if (provider == null) return false;
            for (int i = 0; i < keys.Length; i++)
                if (layers[i] == null || !provider.Has(keys[i])) return false;

            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] == null) continue;
                bool used = i < keys.Length;
                layers[i].gameObject.SetActive(used);
                if (used) layers[i].SetKey(keys[i]);
            }
            Apply();
            return true;
        }

        /// <summary>
        /// 보이는 부분의 세로 위치. 0 = 아트의 바닥을 맞춘다, 1 = 윗부분을 맞춘다. 바뀌면 다시 배치한다.
        /// </summary>
        public void SetFocusY(float y)
        {
            y = Mathf.Clamp01(y);
            if (Mathf.Approximately(y, anchorY)) return;
            anchorY = y;
            Apply();
        }

        /// <summary>한 레이어의 스프라이트 키만 바꾼다. 나중에 레이어별 스프라이트 교체 애니메이션을 붙이는 자리다.</summary>
        public void SetLayerKey(int index, string key)
        {
            if (layers == null || index < 0 || index >= layers.Length || layers[index] == null) return;
            layers[index].SetKey(key);
            Apply();
        }

        void OnEnable() => Apply();

        void LateUpdate()
        {
            if (layers == null || layers.Length == 0 || layers[0] == null) return;
            var size = ((RectTransform)transform).rect.size;
            if (BackSprite != lastSprite || size != lastSize) Apply();
            else Move();
        }

        Sprite BackSprite
        {
            get
            {
                if (layers == null || layers.Length == 0 || layers[0] == null) return null;
                var image = layers[0].GetComponent<Image>();
                return image != null ? image.sprite : null;
            }
        }

        bool IsUsed(int i) => layers[i] != null && layers[i].gameObject.activeSelf;

        int UsedCount()
        {
            int n = 0;
            for (int i = 0; i < layers.Length; i++) if (IsUsed(i)) n++;
            return n;
        }

        public void Apply()
        {
            var back = BackSprite;
            Vector2 parentSize = ((RectTransform)transform).rect.size;
            lastSprite = back;
            lastSize = parentSize;
            if (back == null || back.rect.width <= 0f || back.rect.height <= 0f) return;

            Vector2 refSize = back.rect.size;
            if (fitInside) ApplyFit(parentSize, refSize, back);
            else
            {
                if (backdrop != null) backdrop.gameObject.SetActive(false);
                ApplyCover(parentSize, refSize);
            }
            Move();
        }

        // 아트 전체가 (위쪽 topInset을 뺀) 영역 안에 들어오도록 줄이고, 아래 중앙 피벗으로 세로 중앙에 둔다.
        void ApplyFit(Vector2 parentSize, Vector2 refSize, Sprite back)
        {
            float availH = Mathf.Max(0f, parentSize.y - topInset);
            float scale = Mathf.Min(parentSize.x / refSize.x, availH / refSize.y);
            float width = refSize.x * scale;
            baseY = (availH - refSize.y * scale) * 0.5f;

            for (int i = 0; i < layers.Length; i++)
            {
                if (!IsUsed(i)) continue;
                var image = layers[i].GetComponent<Image>();
                if (image == null) continue;
                var rt = image.rectTransform;
                Vector2 spriteSize = image.sprite != null ? image.sprite.rect.size : refSize;
                float height = spriteSize.x > 0f ? spriteSize.y * (refSize.x / spriteSize.x) * scale : refSize.y * scale;
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = new Vector2(width, height);
            }

            if (backdrop != null)
            {
                backdrop.gameObject.SetActive(true);
                backdrop.sprite = back;
                backdrop.color = new Color(backdropDim, backdropDim, backdropDim, 1f);
                var brt = backdrop.rectTransform;
                brt.anchorMin = new Vector2(0.5f, 0.5f);
                brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = Vector2.zero;
                float cover = Mathf.Max(parentSize.x / refSize.x, parentSize.y / refSize.y);
                brt.sizeDelta = refSize * cover;
            }
        }

        void ApplyCover(Vector2 parentSize, Vector2 refSize)
        {
            float targetHeight = maxHeight > 0f ? Mathf.Min(parentSize.y, maxHeight) : parentSize.y;
            float scale = Mathf.Max(parentSize.x / refSize.x, targetHeight / refSize.y);
            scale = Mathf.Max(scale, (parentSize.x + 2f * parallaxPixels) / refSize.x);
            float width = refSize.x * scale;

            for (int i = 0; i < layers.Length; i++)
            {
                if (!IsUsed(i)) continue;
                var image = layers[i].GetComponent<Image>();
                if (image == null) continue;
                var rt = image.rectTransform;
                Vector2 spriteSize = image.sprite != null ? image.sprite.rect.size : refSize;
                float height = spriteSize.x > 0f ? spriteSize.y * (refSize.x / spriteSize.x) * scale : refSize.y * scale;
                rt.anchorMin = new Vector2(anchorX, anchorY);
                rt.anchorMax = new Vector2(anchorX, anchorY);
                rt.pivot = new Vector2(anchorX, anchorY);
                rt.sizeDelta = new Vector2(width, height);
            }
        }

        // 뒤 레이어는 0.25배, 맨 앞은 1배 폭으로 좌우로 천천히 흔든다. 편집 모드에서는 움직이지 않는다.
        // fitInside 모드는 피벗이 모두 바닥이라 baseY 하나로 바닥선이 맞는다(cover 모드만 anchorY 보정식을 쓴다).
        void Move()
        {
            bool animate = parallaxPixels > 0f && parallaxPeriod > 0f && Application.isPlaying;
            float wave = animate ? Mathf.Sin(2f * Mathf.PI * Time.unscaledTime / parallaxPeriod) : 0f;
            int used = UsedCount();
            int order = 0;
            float refHeight = layers[0] != null ? layers[0].GetComponent<Image>().rectTransform.sizeDelta.y : 0f;
            for (int i = 0; i < layers.Length; i++)
            {
                if (!IsUsed(i)) continue;
                var image = layers[i].GetComponent<Image>();
                int rank = order++;
                if (image == null) continue;
                float depth = used > 1 ? Mathf.Lerp(0.25f, 1f, rank / (float)(used - 1)) : 1f;
                // 높이가 다른 레이어도 기준 레이어와 바닥선이 맞도록 피벗 차이만큼 보정한다.
                float y = fitInside ? baseY : anchorY * (image.rectTransform.sizeDelta.y - refHeight);
                image.rectTransform.anchoredPosition = new Vector2(parallaxPixels * depth * wave, y);
            }
        }
    }
}
