using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 일러스트 레이어 2~3장(뒤→앞)을 정렬해 겹쳐 쌓고, 기본은 부모(이 RectTransform)를 <see cref="CoverImage"/>처럼 꽉 채운다
    /// (넘치는 부분은 잘림 — 부모에 RectMask2D를 둔다). <see cref="fitInside"/>가 켜지면 반대로 뒤 레이어(layers[0])만
    /// 위쪽 <see cref="topInset"/> 영역까지 포함한 부모 전체를 cover로 채우고(가운데 정렬, 넘침은 부모의 RectMask2D가 자른다),
    /// 중·앞 레이어는 아트 전체가 영역 안에 들어오도록 줄여 맞춘다(contain, 위쪽 <see cref="topInset"/>은 비움).
    /// 중·앞 레이어의 크기 기준 높이는 <see cref="maxFitHeight"/>로 상한을 둬 키 큰 폰에서 캐릭터가 같이 커지지 않게 한다.
    /// <see cref="LayerAdjust.coverStage"/>가 켜진 레이어는 비율을 유지한 채 영역(topInset 제외)을 덮는 같은 크기·같은 위치의 "무대"가 된다(상한 없음).
    /// 이때 scale·stageFocusY는 <see cref="referenceStageSize"/>에서의 프레임(보이는 아트 범위)을 뜻하며, 다른 화면 비율에서는 그 프레임이 통째로 보이도록 배율을 고르되(영역은 항상 덮는다) stageFocusY 지점(0.99면 윗변)을 같은 자리에 둔다. 기준보다 세로로 긴 영역에서는 <see cref="tallZoomBlend"/>만큼 더 확대해 남는 높이를 일부 채운다. 기준 무대에서 아래 끝이 가려져 있던 onStage 레이어의 아래 끝은 어느 화면에서도 드러나지 않도록 창 바닥을 그 위로 막는다(필요하면 더 확대).
    /// 중·앞 레이어의 배율은 뒤 레이어 스프라이트 크기를 기준으로 정하고,
    /// 나머지 레이어는 가로 폭을 기준 레이어에 맞춘다(픽셀 크기가 달라도 같은 폭이 된다). 모든 레이어는 (anchorX, anchorY)에 피벗을 두므로
    /// 더 짧은 레이어는 anchorY=0일 때 바닥에 맞춰진다. 세로로 넘치는 부분 중 어디를 보일지는 <see cref="SetFocusY"/>가 정한다.
    /// 움직임(패럴랙스)은 기본적으로 꺼져 있다(parallaxPixels = 0). parallaxPixels를 0보다 크게 하면 앞 레이어일수록 크게 흔들리고,
    /// 이때 가장자리가 드러나지 않도록 배율에 흔들림 폭만큼 여유를 둔다.
    /// 레이어마다 별도 GameObject(Back/Mid/Fore)라 나중에 Animator나 스프라이트 교체 애니메이션을 붙일 수 있다(<see cref="SetLayerKey"/>).
    /// <see cref="SetAdjust"/>로 레이어별 조정(<see cref="LayerAdjust"/>)을 얹을 수 있다: scale은 맞춰진 크기에 곱하는 균등 배율, scaleX는 가로 추가 배율,
    /// offset은 부모 크기에 대한 비율(화면 비율이 바뀌어도 같은 모양), pinBottomLeft는 앞 2장의 불투명 내용을 영역 왼쪽·아래 변에 붙인다.
    /// <see cref="LayerAdjust.onStage"/>가 켜진 레이어(0번이 coverStage이거나 기본 cover일 때)는 뒤 레이어 아트 위의 한 점(stagePos)에 원래 픽셀 비율로 올라간다:
    /// 크기 = 스프라이트 px x (뒤 레이어 표시 폭 / 뒤 스프라이트 폭) x stagePixelScale x scale, 기준점은 stagePivot. 배경을 확대하면 같이 따라가고 도트 비율이 유지된다.
    /// <see cref="LayerAdjust.screenBlend"/>가 켜진 레이어는 screenMaterial(스크린 혼합)로 그린다. 프레임 애니메이션은 <see cref="LayerAnimator"/>가 <see cref="SetLayerKey"/>로 돌린다.
    /// 인스펙터에서 플레이 중에 만지는 값이라 설정돼 있으면 LateUpdate가 매 프레임 다시 배치한다.
    /// 레이어 스프라이트가 없으면 <see cref="TrySetKeys"/>가 false를 돌려주고, 호출한 쪽이 단일 일러스트로 폴백한다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class LayeredIllustration : MonoBehaviour
    {
        [Tooltip("뒤→앞 순서. 각 SkinImage와 같은 오브젝트의 Image를 쓴다. 첫 레이어가 크기 기준이다.")]
        [SerializeField] SkinImage[] layers;
        [Range(0f, 1f)] [SerializeField] float anchorX = 0.5f;
        [Range(0f, 1f)] [SerializeField] float anchorY = 0f;

        [Tooltip("LayerAdjust.screenBlend 레이어에 쓰는 스크린 혼합 머티리얼(ISD/UI/Screen). 없으면 일반 혼합.")]
        [SerializeField] Material screenMaterial;

        [Tooltip("true면 아트 전체가 보이도록 영역 안에 맞춘다(contain). false면 영역을 꽉 채운다(cover, 넘치는 부분은 잘림).")]
        [SerializeField] bool fitInside = false;
        [Tooltip("fitInside일 때 영역 위쪽에서 비워 둘 높이(상단 바가 겹치는 만큼, 캔버스 단위).")]
        [SerializeField] float topInset = 0f;

        [Tooltip("fitInside일 때 중·앞 레이어의 크기를 정하는 영역 높이의 상한(캔버스 단위). 키 큰 폰에서 일러스트 영역이 커져도 캐릭터가 같이 커지지 않게 한다. 기본 550 = 1080x1920 기준에서 영역(700) − topInset(150). 0이면 제한 없음.")]
        [SerializeField] float maxFitHeight = 550f;

        [Tooltip("coverStage 레이어의 scale·stageFocusY를 맞춘 기준 무대 크기(캔버스 단위, topInset 제외). 기본 = iPhone 12(1080 x 573). 다른 화면 비율에서는 이 크기에서 보이던 아트 범위(프레임)가 통째로 보이도록 배율을 고른다(영역은 항상 덮는다).")]
        [SerializeField] Vector2 referenceStageSize = new Vector2(1080f, 573f);

        [Tooltip("coverStage용. 영역이 기준 무대보다 세로로 길 때(Z 플립·폴드 커버 등) 얼마나 확대할지. 0 = 확대 안 함(프레임 전체 + 위아래 배경이 더 보임), 1 = 프레임 높이가 영역을 꽉 채움(좌우가 많이 잘림). 배율 비의 거듭제곱이라 0.5 = 중간(기하평균).")]
        [Range(0f, 1f)] [SerializeField] float tallZoomBlend = 0.5f;

        [Tooltip("0보다 크면 세로 기준 크기를 min(부모 높이, 이 값)으로 제한한다(CoverImage.maxHeight와 같다).")]
        [SerializeField] float maxHeight = 0f;

        [Tooltip("가장 앞 레이어의 좌우 흔들림 폭(캔버스 단위). 기본 0 = 움직이지 않는다. 0보다 크게 하면 패럴랙스가 켜진다.")]
        [SerializeField] float parallaxPixels = 0f;
        [Tooltip("흔들림 한 주기(초).")]
        [SerializeField] float parallaxPeriod = 9f;

        Sprite lastSprite;
        Vector2 lastSize = new Vector2(-1f, -1f);
        float baseY; // fitInside 모드에서 모든 레이어의 바닥선 y
        Vector2 parentSize; // 비율 오프셋을 픽셀로 바꿀 때 쓰는 현재 부모(Layers 영역) 크기
        LayerAdjust[] adjust; // null = 조정 없음
        float[] stageY; // coverStage 레이어별 세로 위치(ApplyFit이 계산, Move가 읽는다)

        /// <summary>레이어별 조정값(인덱스 = layers 인덱스)을 참조로 받는다. 인스펙터에서 고치는 값을 매 프레임 읽으려고 복사하지 않는다.</summary>
        public void SetAdjust(LayerAdjust[] value)
        {
            adjust = value;
            if (isActiveAndEnabled) Apply();
        }

        LayerAdjust AdjustOf(int i) => adjust != null && i >= 0 && i < adjust.Length ? adjust[i] : null;

        // 배율. 맞춰진 크기에 곱하므로 화면 비율과 무관하다.
        Vector2 Scaled(int i, Vector2 size)
        {
            var a = AdjustOf(i);
            return a == null ? size : new Vector2(size.x * a.scale * a.scaleX, size.y * a.scale);
        }

        // 앞 레이어를 좌하단에 붙이는 모드인가(fitInside 전용, 뒤 레이어 제외).
        bool IsPinned(int i)
        {
            var a = AdjustOf(i);
            return fitInside && i >= 1 && a != null && a.pinBottomLeft;
        }

        // 앞 레이어를 영역 오른쪽 아래에 붙이는 모드인가(fitInside 전용, 뒤 레이어 제외). 바닥선도 영역 바닥(0)이다.
        bool IsPinnedRight(int i)
        {
            var a = AdjustOf(i);
            return fitInside && i >= 1 && a != null && a.pinRight;
        }

        // 비율을 유지한 채 영역을 덮는 공유 무대 레이어인가(fitInside 전용).
        bool IsStage(int i)
        {
            var a = AdjustOf(i);
            return fitInside && a != null && a.coverStage;
        }

        // 뒤 레이어 아트 위의 한 점에 올려 두는 레이어인가(fitInside 전용). 0번은 coverStage이거나 기본 cover(영역 전체, 중앙 피벗)여도 된다(늘려 맞춤 제외).
        bool IsOnStage(int i)
        {
            var a = AdjustOf(i);
            return fitInside && i >= 1 && a != null && a.onStage && !IsStretched(0);
        }

        // 0번 레이어와 같은 크기·위치로 포개는 레이어인가(fitInside 전용, 1번 이상).
        bool IsMatchBack(int i)
        {
            var a = AdjustOf(i);
            return fitInside && i >= 1 && a != null && a.matchBack;
        }

        // 영역 전체로 늘려 맞추는 레이어인가(fitInside 전용).
        bool IsStretched(int i)
        {
            var a = AdjustOf(i);
            return fitInside && a != null && a.stretchToFill;
        }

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
            // 조정값이 있으면 인스펙터 편집을 따라가도록 매 프레임 다시 배치한다(레이어 3장이라 싸다).
            if (adjust != null || BackSprite != lastSprite || size != lastSize) Apply();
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
            ApplyMaterials();
            var back = BackSprite;
            Vector2 size = ((RectTransform)transform).rect.size;
            parentSize = size;
            lastSprite = back;
            lastSize = size;
            if (back == null || back.rect.width <= 0f || back.rect.height <= 0f) return;

            Vector2 refSize = back.rect.size;
            if (fitInside) ApplyFit(size, refSize);
            else ApplyCover(size, refSize);
            Move();
        }

        // screenBlend 레이어에는 스크린 머티리얼을, 나머지는 기본 머티리얼(null)을 쓴다.
        void ApplyMaterials()
        {
            if (layers == null) return;
            for (int i = 0; i < layers.Length; i++)
            {
                if (!IsUsed(i)) continue;
                var image = layers[i].GetComponent<Image>();
                if (image == null) continue;
                var a = AdjustOf(i);
                bool screen = a != null && a.screenBlend && screenMaterial != null;
                // Image.material은 비어 있으면 기본 머티리얼을 돌려주므로, 바뀔 때만 대입한다(매 프레임 Apply가 불려도 더럽히지 않게).
                if (screen) { if (image.material != screenMaterial) image.material = screenMaterial; }
                else if (screenMaterial != null && image.material == screenMaterial) image.material = null;
            }
        }

        // 뒤 레이어는 부모 전체를 cover로 채우고, 나머지는 (위쪽 topInset을 뺀) 영역 안에 들어오도록 줄여 세로 중앙에 둔다.
        void ApplyFit(Vector2 parentSize, Vector2 refSize)
        {
            float availH = Mathf.Max(0f, parentSize.y - topInset);
            // 키 큰 폰에서 영역이 커져도 캐릭터가 같이 커지지 않도록 크기 기준 높이에 상한을 둔다.
            float fitH = maxFitHeight > 0f ? Mathf.Min(availH, maxFitHeight) : availH;
            float scale = Mathf.Min(parentSize.x / refSize.x, fitH / refSize.y);
            float width = refSize.x * scale;
            baseY = (fitH - refSize.y * scale) * 0.5f;
            float coverScale = Mathf.Max(parentSize.x / refSize.x, parentSize.y / refSize.y);
            if (stageY == null || stageY.Length < layers.Length) stageY = new float[layers.Length];

            for (int i = 0; i < layers.Length; i++)
            {
                if (!IsUsed(i)) continue;
                var image = layers[i].GetComponent<Image>();
                if (image == null) continue;
                var rt = image.rectTransform;
                if (IsMatchBack(i))
                {
                    // 0번과 같은 앵커·피벗·크기. scale·scaleX는 그 위에 곱한다(1 = 배경과 똑같이 포개짐).
                    var backRt = layers[0].GetComponent<Image>().rectTransform;
                    rt.anchorMin = backRt.anchorMin;
                    rt.anchorMax = backRt.anchorMax;
                    rt.pivot = backRt.pivot;
                    rt.sizeDelta = Scaled(i, backRt.sizeDelta);
                    continue;
                }
                if (IsOnStage(i))
                {
                    // 원래 픽셀 비율: 뒤 레이어가 화면에 그려진 배율(표시 폭 / 스프라이트 폭)을 스프라이트 px에 그대로 곱한다.
                    var backRt = layers[0].GetComponent<Image>().rectTransform;
                    float pixel = backRt.sizeDelta.x / refSize.x;
                    var a = AdjustOf(i);
                    Vector2 px = image.sprite != null ? image.sprite.rect.size : Vector2.one;
                    rt.anchorMin = rt.anchorMax = backRt.anchorMin; // 뒤 레이어와 같은 앵커라야 Move의 위치 계산이 맞는다
                    rt.pivot = a.stagePivot;
                    rt.sizeDelta = new Vector2(px.x * pixel * a.stagePixelScale * a.scale * a.scaleX, px.y * pixel * a.stagePixelScale * a.scale);
                    continue;
                }
                if (IsStage(i))
                {
                    // 기준 무대에서 보이던 아트 범위(프레임, 아트 대비 비율)를 구하고, 지금 영역에서는 그 프레임이 다 들어오는 배율과 영역을 덮는 배율 중 큰 쪽을 쓴다.
                    var a = AdjustOf(i);
                    Vector2 stageSprite = image.sprite != null ? image.sprite.rect.size : refSize;
                    float aspect = stageSprite.x > 0f ? stageSprite.y / stageSprite.x : refSize.y / refSize.x; // 높이/폭
                    float artW = refSize.x, artH = refSize.x * aspect; // 폭을 기준 레이어에 맞춘 아트 크기(px)
                    Vector2 refArea = referenceStageSize;
                    float refScale = Mathf.Max(refArea.x / artW, refArea.y / artH) * a.scale;
                    float fw = Mathf.Min(1f, refArea.x / (artW * refScale));
                    float fh = Mathf.Min(1f, refArea.y / (artH * refScale));
                    float fillH = availH / (fh * artH); // 프레임 높이가 영역 높이를 꽉 채우는 배율
                    float fitScale = Mathf.Min(parentSize.x / (fw * artW), fillH);
                    float coverAll = Mathf.Max(parentSize.x / artW, availH / artH);
                    float k = Mathf.Max(coverAll, fitScale);
                    // 기준보다 세로로 긴 영역(Z 플립 등)이면 남는 높이의 일부만큼 확대한다(좌우는 그만큼 더 잘린다).
                    if (fillH > k) k *= Mathf.Pow(fillH / k, tallZoomBlend);
                    // 기준 무대에서 아래 끝이 가려져 있던 onStage 레이어(잘린 몸통 등)는 어느 화면에서도 아래 끝이 보이면 안 된다.
                    // 그런 레이어 중 가장 높은 아래 끝(아트 비율 B)보다 창 바닥이 낮아지지 않도록, 필요하면 더 확대하고 창을 올린다.
                    float guard = i == 0 ? HiddenBottomGuard(a.stageFocusY * (1f - fh), artH, a.scaleX) : 0f;
                    if (guard > 0f && availH / (artH * k) > 1f - guard) k = availH / ((1f - guard) * artH);
                    rt.sizeDelta = new Vector2(artW * k * a.scaleX, artH * k); // scale은 프레임에 이미 반영돼 있다
                    float visH = artH * k;
                    float visFrac = Mathf.Min(1f, availH / visH);
                    // 아트의 stageFocusY 지점이 보이는 창의 같은 비율 위치에 오게 한다(0.99 = 윗변 고정, 0.5 = 가운데). 보이는 높이가 달라져도 기준 프레임과 같은 쪽이 남는다.
                    float bottom = a.stageFocusY * (1f - visFrac);
                    bottom = Mathf.Min(Mathf.Max(bottom, guard), 1f - visFrac);
                    stageY[i] = -bottom * visH;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
                    continue;
                }
                if (IsStretched(i))
                {
                    // 비율을 무시하고 부모 전체를 채운다. 모든 레이어가 같은 크기라 아트끼리 어긋나지 않는다.
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = Scaled(i, parentSize);
                    continue;
                }
                if (i == 0)
                {
                    var back = AdjustOf(0);
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = Scaled(i, refSize * coverScale);
                    // 피벗을 옮겨도 그림이 영역 위·아래 끝을 넘지 않게 한다. 위쪽이 비게 되면 그림 윗변을 영역 윗변에 붙인다(아래쪽도 마찬가지).
                    float pivotY = back != null ? back.coverPivotY : 0.5f;
                    float h = rt.sizeDelta.y;
                    if (h > 0f)
                    {
                        float edge = Mathf.Clamp01(parentSize.y * 0.5f / h); // 중앙 앵커에서 영역 반높이가 그림 높이의 몇 배인가
                        pivotY = edge >= 0.5f ? 0.5f : Mathf.Clamp(pivotY, edge, 1f - edge);
                    }
                    rt.pivot = new Vector2(0.5f, pivotY);
                    continue;
                }
                Vector2 spriteSize = image.sprite != null ? image.sprite.rect.size : refSize;
                float height = spriteSize.x > 0f ? spriteSize.y * (refSize.x / spriteSize.x) * scale : refSize.y * scale;
                // 좌하단 고정이면 앵커·피벗을 (0,0)에 둬 Move가 contentMin만큼 밀어 내용 가장자리를 영역 변에 붙인다.
                var corner = IsPinned(i) ? Vector2.zero : IsPinnedRight(i) ? new Vector2(1f, 0f) : new Vector2(0.5f, 0f);
                rt.anchorMin = corner;
                rt.anchorMax = corner;
                rt.pivot = corner;
                rt.sizeDelta = Scaled(i, new Vector2(width, height));
            }
        }

        // 기준 창 바닥(refBottom, 아트 비율)보다 아래 끝이 낮은 onStage 레이어들 중 가장 높은 아래 끝을 아트 비율로 돌려준다(없으면 0).
        // onStage 크기 = 스프라이트 px x (뒤 표시 폭 / 뒤 스프라이트 폭) x stagePixelScale x scale 이므로, 뒤 아트 높이(artH, 뒤 px) 대비 비율은 px.y x scaleX(뒤) x stagePixelScale x scale / artH.
        float HiddenBottomGuard(float refBottom, float artH, float backScaleX)
        {
            float guard = 0f;
            for (int j = 1; j < layers.Length; j++)
            {
                if (!IsUsed(j) || !IsOnStage(j)) continue;
                var image = layers[j].GetComponent<Image>();
                if (image == null || image.sprite == null || artH <= 0f) continue;
                var b = AdjustOf(j);
                float h = image.sprite.rect.height * backScaleX * b.stagePixelScale * b.scale / artH;
                float layerBottom = b.stagePos.y - b.stagePivot.y * h;
                if (layerBottom < refBottom - 0.001f) guard = Mathf.Max(guard, layerBottom);
            }
            return Mathf.Clamp(guard, 0f, 0.95f);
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
                rt.sizeDelta = Scaled(i, new Vector2(width, height));
            }
        }

        // 뒤 레이어는 0.25배, 맨 앞은 1배 폭으로 좌우로 천천히 흔든다. 편집 모드에서는 움직이지 않는다.
        // fitInside 모드는 중·앞 레이어의 피벗이 모두 바닥이라 baseY 하나로 바닥선이 맞고, 뒤 레이어는 가운데 피벗이라 y=0(cover 모드만 anchorY 보정식을 쓴다).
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
                float y = fitInside ? (i == 0 || IsStage(i) || IsStretched(i) || IsPinnedRight(i) ? 0f : baseY) : anchorY * (image.rectTransform.sizeDelta.y - refHeight);
                var a = AdjustOf(i);
                if (IsStage(i))
                {
                    // 세로 위치는 ApplyFit이 프레임 중심을 기준으로 정해 둔다.
                    y = stageY != null && i < stageY.Length ? stageY[i] : 0f;
                }
                var pos = new Vector2(parallaxPixels * depth * wave, y);
                if (IsOnStage(i))
                {
                    // 0번 레이어의 피벗 점(coverStage = 바닥 가운데, 기본 cover = 정중앙)에서 stagePos까지 옮긴다.
                    var backRt = layers[0].GetComponent<Image>().rectTransform;
                    Vector2 backSize = backRt.sizeDelta;
                    pos = backRt.anchoredPosition + new Vector2((a.stagePos.x - backRt.pivot.x) * backSize.x, (a.stagePos.y - backRt.pivot.y) * backSize.y);
                }
                if (IsPinned(i))
                {
                    // 피벗이 좌하단이라 내용 가장자리(contentMin)만큼 왼쪽·아래로 당기면 불투명 부분이 영역 변에 닿는다.
                    var size = image.rectTransform.sizeDelta;
                    pos = new Vector2(parallaxPixels * depth * wave - a.contentMin.x * size.x, -a.contentMin.y * size.y);
                }
                // 0번 레이어 위치를 그대로 따른다(0번이 먼저 배치된다).
                if (IsMatchBack(i)) pos = layers[0].GetComponent<Image>().rectTransform.anchoredPosition;
                // 오프셋은 부모 크기에 대한 비율이라 픽셀로 바꿔 더한다.
                if (a != null) pos += new Vector2(a.offset.x * parentSize.x, a.offset.y * parentSize.y);
                image.rectTransform.anchoredPosition = pos;
            }
        }
    }
}
