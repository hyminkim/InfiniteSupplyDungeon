using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 튜토리얼 안내 층. 화면 전체를 어둡게 덮되 UI 대상 주변만 구멍을 뚫는다 —
    /// 어두운 막은 구멍 둘레를 채우는 Image 여러 장이라 구멍 속만 클릭이 통과한다. 구멍마다 테두리를 두르고,
    /// 대사창(이름표·초상·본문·[다음])과 상시 [건너뛰기]를 보여 준다. 대상 RectTransform은 매 프레임 따라간다(스크롤·레이아웃 변화 대응).
    /// 보이지 않을 때는 <c>content</c>가 꺼져 어떤 입력도 막지 않는다. 진행 판단은 <see cref="TutorialDirector"/>가 한다.
    /// </summary>
    public sealed class TutorialOverlay : MonoBehaviour
    {
        [Tooltip("켜고 끄는 루트. 꺼지면 아무것도 막지 않는다.")]
        [SerializeField] GameObject content;
        [Tooltip("어두운 막 조각들의 부모(전체 늘임)")]
        [SerializeField] RectTransform dimRoot;
        [Tooltip("복제할 어두운 막 조각(꺼 둔다)")]
        [SerializeField] Image dimTemplate;
        [Tooltip("테두리들의 부모(전체 늘임)")]
        [SerializeField] RectTransform outlineRoot;
        [Tooltip("복제할 테두리(꺼 둔다; 네 변 막대가 자식)")]
        [SerializeField] RectTransform outlineTemplate;

        [Header("대사창")]
        [SerializeField] RectTransform dialogue;
        [SerializeField] TMP_Text nameText;
        [SerializeField] SkinImage portrait;
        [SerializeField] RectTransform bodyRect;
        [SerializeField] TMP_Text bodyText;
        [SerializeField] Button nextButton;
        [SerializeField] TMP_Text nextLabel;
        [SerializeField] Button skipButton;
        [SerializeField] TMP_Text skipLabel;

        [Header("배치")]
        [SerializeField] float holePadding = 10f;
        [SerializeField] float dialogueMargin = 40f;
        [SerializeField] float dialogueSideMargin = 24f;
        [SerializeField] float portraitBodyLeft = 270f;
        [SerializeField] float plainBodyLeft = 48f;

        public event Action NextClicked;
        public event Action SkipClicked;

        static readonly Vector3[] corners = new Vector3[4];

        readonly List<RectTransform> uiTargets = new List<RectTransform>();
        readonly List<Rect> uiHoles = new List<Rect>();
        readonly List<RectTransform> avoidTargets = new List<RectTransform>();
        readonly List<Rect> avoidRects = new List<Rect>();
        readonly List<Rect> bandHoles = new List<Rect>();
        readonly List<float> ys = new List<float>();
        readonly List<Image> dimPool = new List<Image>();
        readonly List<RectTransform> outlinePool = new List<RectTransform>();
        int dimUsed;
        bool dialogueOnTop;
        bool placedOnce;
        bool wired;
        float baseHeight = -1f;
        bool measured;
        float lastMeasureWidth;
        float neededHeight;

        public bool IsVisible => content != null && content.activeSelf;
        /// <summary>대상 주변의 구멍(오버레이 로컬 좌표). 검증용.</summary>
        public IReadOnlyList<Rect> UiHoles => uiHoles;
        public bool DialogueOnTop => dialogueOnTop;
        public bool NextVisible => nextButton != null && nextButton.gameObject.activeSelf;
        public bool SkipVisible => skipButton != null && skipButton.gameObject.activeInHierarchy;
        public string BodyText => bodyText != null ? bodyText.text : "";
        public string SpeakerLabel => nameText != null ? nameText.text : "";
        public bool PortraitVisible => portrait != null && portrait.gameObject.activeSelf;
        public RectTransform Dialogue => dialogue;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (baseHeight < 0f && dialogue != null) baseHeight = dialogue.sizeDelta.y;
            if (nextButton != null) nextButton.onClick.AddListener(() => NextClicked?.Invoke());
            if (skipButton != null) skipButton.onClick.AddListener(() => SkipClicked?.Invoke());
            if (nextLabel != null) nextLabel.text = TutorialText.NextLabel;
            if (skipLabel != null) skipLabel.text = TutorialText.SkipLabel;
        }

        public void SetVisible(bool visible)
        {
            Wire();
            if (content == null) return;
            if (content.activeSelf == visible) return;
            content.SetActive(visible);
            if (visible)
            {
                Canvas.ForceUpdateCanvases();
                Layout();
            }
        }

        /// <summary>대사와 이름표·초상을 바꾼다. 초상 스프라이트가 스킨에 없으면 초상은 숨긴다.</summary>
        public void SetStep(TutorialStep step, bool showNext)
        {
            Wire();
            if (nameText != null) nameText.text = TutorialText.SpeakerName(step.Speaker);
            if (bodyText != null) bodyText.text = step.Text;
            if (nextButton != null) nextButton.gameObject.SetActive(showNext);

            string key = TutorialText.PortraitKey(step.Speaker);
            var provider = SkinProvider.Current;
            bool hasPortrait = portrait != null && provider != null && provider.Has(key);
            if (portrait != null)
            {
                portrait.gameObject.SetActive(hasPortrait);
                if (hasPortrait) portrait.SetKey(key);
            }
            if (bodyRect != null)
            {
                var min = bodyRect.offsetMin;
                min.x = hasPortrait ? portraitBodyLeft : plainBodyLeft;
                bodyRect.offsetMin = min;
            }
            placedOnce = false;
            measured = false;
        }

        /// <summary>하이라이트 대상. 목록은 복사해 두고 매 프레임 따라간다. 비었거나 꺼진 대상은 건너뛴다.
        /// avoid = 구멍은 뚫지 않지만 대사창이 가리면 안 되는 대상(예: 정보 탭 하위 탭 바).</summary>
        public void SetTargets(IReadOnlyList<RectTransform> ui, IReadOnlyList<RectTransform> avoid = null)
        {
            uiTargets.Clear();
            if (ui != null)
                for (int i = 0; i < ui.Count; i++) uiTargets.Add(ui[i]);
            avoidTargets.Clear();
            if (avoid != null)
                for (int i = 0; i < avoid.Count; i++) avoidTargets.Add(avoid[i]);
        }

        void LateUpdate()
        {
            if (IsVisible) Layout();
        }

        // ── 배치 ────────────────────────────────────────────────

        void Layout()
        {
            var bounds = ((RectTransform)transform).rect;
            uiHoles.Clear();

            foreach (var target in uiTargets)
                if (TryLocalRect(target, bounds, out var rect)) uiHoles.Add(Pad(rect, bounds));

            avoidRects.Clear();
            foreach (var target in avoidTargets)
                if (TryLocalRect(target, bounds, out var rect)) avoidRects.Add(rect);

            LayoutDim(bounds);
            LayoutOutlines(bounds);
            LayoutDialogue(bounds);
        }

        bool TryLocalRect(RectTransform target, Rect bounds, out Rect result)
        {
            result = default;
            if (target == null || !target.gameObject.activeInHierarchy) return false;
            target.GetWorldCorners(corners);
            var self = (RectTransform)transform;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var local = self.InverseTransformPoint(corners[i]);
                minX = Mathf.Min(minX, local.x);
                maxX = Mathf.Max(maxX, local.x);
                minY = Mathf.Min(minY, local.y);
                maxY = Mathf.Max(maxY, local.y);
            }
            result = Intersect(Rect.MinMaxRect(minX, minY, maxX, maxY), bounds);
            return result.width > 1f && result.height > 1f;
        }

        static Rect Intersect(Rect a, Rect b)
        {
            float xMin = Mathf.Max(a.xMin, b.xMin), xMax = Mathf.Min(a.xMax, b.xMax);
            float yMin = Mathf.Max(a.yMin, b.yMin), yMax = Mathf.Min(a.yMax, b.yMax);
            if (xMax <= xMin || yMax <= yMin) return new Rect(xMin, yMin, 0f, 0f);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        Rect Pad(Rect rect, Rect bounds)
        {
            var padded = Rect.MinMaxRect(rect.xMin - holePadding, rect.yMin - holePadding, rect.xMax + holePadding, rect.yMax + holePadding);
            return Intersect(padded, bounds);
        }

        // 어두운 막: 구멍들의 y 경계로 가로 띠를 나누고, 띠마다 구멍이 덮은 x 구간의 나머지를 조각으로 채운다.
        void LayoutDim(Rect bounds)
        {
            dimUsed = 0;
            ys.Clear();
            ys.Add(bounds.yMin);
            ys.Add(bounds.yMax);
            foreach (var hole in uiHoles)
            {
                ys.Add(hole.yMin);
                ys.Add(hole.yMax);
            }
            ys.Sort();

            for (int i = 0; i + 1 < ys.Count; i++)
            {
                float y0 = ys[i], y1 = ys[i + 1];
                if (y1 - y0 < 0.5f) continue;
                float mid = (y0 + y1) * 0.5f;

                bandHoles.Clear();
                foreach (var hole in uiHoles)
                    if (hole.yMin <= mid && hole.yMax >= mid) bandHoles.Add(hole);
                bandHoles.Sort((a, b) => a.xMin.CompareTo(b.xMin));

                float cursor = bounds.xMin;
                foreach (var hole in bandHoles)
                {
                    if (hole.xMin > cursor) PlaceDim(bounds, cursor, y0, hole.xMin, y1);
                    cursor = Mathf.Max(cursor, hole.xMax);
                }
                if (cursor < bounds.xMax) PlaceDim(bounds, cursor, y0, bounds.xMax, y1);
            }

            for (int i = dimUsed; i < dimPool.Count; i++)
                if (dimPool[i] != null) dimPool[i].gameObject.SetActive(false);
        }

        void PlaceDim(Rect bounds, float x0, float y0, float x1, float y1)
        {
            if (dimTemplate == null || dimRoot == null) return;
            while (dimPool.Count <= dimUsed)
            {
                var piece = Instantiate(dimTemplate, dimRoot);
                piece.name = "Dim_" + dimPool.Count;
                dimPool.Add(piece);
            }
            var image = dimPool[dimUsed++];
            image.gameObject.SetActive(true);
            SetRect((RectTransform)image.transform, bounds, Rect.MinMaxRect(x0, y0, x1, y1));
        }

        void LayoutOutlines(Rect bounds)
        {
            for (int i = 0; i < uiHoles.Count; i++)
            {
                while (outlinePool.Count <= i)
                {
                    if (outlineTemplate == null || outlineRoot == null) return;
                    var outline = Instantiate(outlineTemplate, outlineRoot);
                    outline.name = "Outline_" + outlinePool.Count;
                    outlinePool.Add(outline);
                }
                outlinePool[i].gameObject.SetActive(true);
                SetRect(outlinePool[i], bounds, uiHoles[i]);
            }
            for (int i = uiHoles.Count; i < outlinePool.Count; i++)
                outlinePool[i].gameObject.SetActive(false);
        }

        // 조각·테두리는 오버레이 왼쪽 아래(앵커 0,0)에서의 위치로 놓는다.
        static void SetRect(RectTransform rect, Rect bounds, Rect local)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(local.xMin - bounds.xMin, local.yMin - bounds.yMin);
            rect.sizeDelta = local.size;
        }

        // 대사창: 아래에서 위로 한 칸(DialogueStep)씩 올려 보며 UI 구멍을 덮지 않는 가장 낮은 자리를 고른다.
        // 빈 자리가 있으면 그곳(가장 낮은 곳). 없으면 UI 구멍을 가장 덜 가리는 곳.
        const float DialogueStep = 20f;

        void LayoutDialogue(Rect bounds)
        {
            if (dialogue == null) return;
            // 대사창의 부모는 가운데 정렬된 콘텐츠 열이다(폭 = min(화면, 1080)). 열의 폭에서 양쪽 여백을 뺀 만큼이 대사창 폭이다.
            float columnWidth = dialogue.parent is RectTransform column && column.rect.width > 1f ? column.rect.width : bounds.width;
            float x0 = bounds.center.x - columnWidth * 0.5f + dialogueSideMargin, x1 = bounds.center.x + columnWidth * 0.5f - dialogueSideMargin;

            float width = x1 - x0;
            if (!measured || Mathf.Abs(width - lastMeasureWidth) > 0.5f) { neededHeight = MeasureHeight(width); measured = true; lastMeasureWidth = width; }
            float height = neededHeight;

            float lowest = bounds.yMin + dialogueMargin;
            float highest = bounds.yMax - dialogueMargin - height;
            // 1차: 아무것도 가리지 않는 가장 낮은 자리. 2차(빈 자리가 없을 때): 가장 덜 가리는 자리, 같으면 높은 자리.
            // 높은 쪽을 고르는 이유: 큰 창(결산 창)은 아래에 버튼, 위에 제목이 있다 — 제목을 가리는 편이 낫다.
            float bestY = lowest, bestCost = float.MaxValue;
            bool free = false;
            for (float y = lowest; ; y += DialogueStep)
            {
                if (y > highest) y = highest; // 맨 위 자리도 꼭 후보에 넣는다(칸 간격 때문에 빠지지 않게)
                var candidate = Rect.MinMaxRect(x0, y, x1, y + height);
                float cost = Overlap(candidate, uiHoles, 1f) + Overlap(candidate, avoidRects, 4f);
                if (cost <= 0f) { bestY = y; free = true; break; }
                if (cost <= bestCost + 1f) { bestCost = Mathf.Min(cost, bestCost); bestY = y; }
                if (y >= highest) break;
            }
            if (!free && highest < lowest) bestY = lowest; // 화면이 대사창보다 낮은 경우(있을 수 없지만 안전하게)

            float offset = bestY - bounds.yMin;
            bool onTop = bestY + height * 0.5f > bounds.center.y;
            if (placedOnce && Mathf.Abs(dialogue.anchoredPosition.y - offset) < 0.5f && Mathf.Abs(dialogue.sizeDelta.y - height) < 0.5f) return;
            placedOnce = true;
            dialogueOnTop = onTop;

            dialogue.anchorMin = new Vector2(0f, 0f);
            dialogue.anchorMax = new Vector2(1f, 0f);
            dialogue.pivot = new Vector2(0.5f, 0f);
            dialogue.anchoredPosition = new Vector2(0f, offset);
            dialogue.sizeDelta = new Vector2(-2f * dialogueSideMargin, height);
        }

        // 본문이 기본 높이에 다 들어가지 않으면 대사창을 세로로 키운다(자동 크기는 최대 글자 크기 기준으로 잰다).
        float MeasureHeight(float dialogueWidth)
        {
            float fallback = baseHeight > 1f ? baseHeight : (dialogue.rect.height > 1f ? dialogue.rect.height : dialogue.sizeDelta.y);
            if (bodyText == null || bodyRect == null) return fallback;
            float bodyWidth = dialogueWidth - bodyRect.offsetMin.x + bodyRect.offsetMax.x;
            if (bodyWidth <= 1f) return fallback;
            float pref = bodyText.GetPreferredValues(bodyText.text, bodyWidth, 0f).y;
            float padding = bodyRect.offsetMin.y - bodyRect.offsetMax.y;
            return Mathf.Max(fallback, Mathf.Ceil(pref + padding));
        }

        static float Overlap(Rect a, IReadOnlyList<Rect> holes, float weight)
        {
            float total = 0f;
            foreach (var hole in holes) total += Overlap(a, hole, weight);
            return total;
        }

        static float Overlap(Rect a, Rect b, float weight)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h * weight : 0f;
        }
    }
}
