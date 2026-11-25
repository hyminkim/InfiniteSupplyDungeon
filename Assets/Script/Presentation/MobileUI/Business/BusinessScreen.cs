using System;
using System.Collections;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 영업 화면(Business 단계; Settlement 단계에는 결산 창 뒤에서 마지막 모습으로 남는다).
    /// 배경 위에 손님이 한 명씩 차례로 카운터 앞에 선다. 산 개수마다 말풍선이 하나씩 뜨고(말풍선은 늘 하나뿐 — 앞의 것이 사라진 뒤 다음 것),
    /// 그때마다 손님 머리 위에 코인, 카운터에 그 제품 아이콘이 뜨며 아래 판매 현황 판의 그 제품이 정확히 1 줄어든다.
    /// 아무것도 안 산 손님은 구경 말풍선 하나만 띄운다(코인·물건·판 변화 없음).
    /// 전체 길이는 <see cref="BusinessPlan.TotalSeconds"/>(5~10초)이고, 걸어오는 몫(0.6)과 말풍선 몫(0.7)을 같은 비율로 늘여 맞춘다.
    /// 끝나면(또는 건너뛰면 — 판은 곧바로 최종 수량) 0.8초 뒤 <c>session.Continue()</c>로 결산에 넘어간다.
    ///
    /// 연출 위치(대기열 맨 앞·카운터)는 배경 그림 RectTransform 안의 정규화 앵커라 화면 비율이 달라도 그림을 따라간다.
    /// 진열 수량(열 때) = 매대 수량(영업 중엔 이미 판매 반영) + 팔린 수량. 결산 중 정리로 매대가 바뀌어도 판은 그대로다.
    /// </summary>
    public sealed class BusinessScreen : MonoBehaviour
    {
        [Serializable]
        public class Column
        {
            public SkinImage tile;
            public TMP_Text itemName;
            public TMP_Text count;
            public Image gaugeFill;
        }

        [Header("머리글")]
        [SerializeField] TMP_Text subText;

        [Header("무대(배경 그림 RectTransform — 연출 앵커의 부모)")]
        [SerializeField] RectTransform stage;
        [SerializeField] RectTransform queueAnchor;
        [SerializeField] RectTransform counterAnchor;

        [Header("말풍선")]
        [SerializeField] RectTransform bubble;
        [SerializeField] TMP_Text bubbleText;
        [SerializeField] CanvasGroup bubbleGroup;
        [SerializeField] float bubbleMaxWidth = 520f;
        [Tooltip("말풍선이 화면 가장자리에서 떨어져야 하는 최소 거리(캔버스 단위)")]
        [SerializeField] float bubbleScreenMargin = 24f;
        [SerializeField] Vector2 bubblePadding = new Vector2(36f, 62f);

        [Header("팝 템플릿(꺼져 있는 Image + SkinImage; 복제해서 쓴다)")]
        [SerializeField] RectTransform coinTemplate;
        [SerializeField] RectTransform itemTemplate;

        [Header("판매 현황 판(ItemIds.Products 순서)")]
        [SerializeField] Column[] columns;

        [Header("건너뛰기")]
        [SerializeField] Button skipButton;

        [SerializeField] float continueDelay = 0.8f;

        GameSession session;
        ItemTable items;
        bool wired;

        readonly int[] displayed = new int[4];
        readonly int[] sold = new int[4];
        readonly int[] remaining = new int[4];
        int openedDay = -1;

        Coroutine main;
        Coroutine finishing;
        readonly List<GameObject> pops = new List<GameObject>();

        /// <summary>연출이 돌고 있는지(건너뛰기·종료 대기 포함). 검증 코드가 읽는다.</summary>
        public bool IsPlaying => main != null || finishing != null;
        public Button SkipButton => skipButton;
        public int RemainingOf(int productIndex) => remaining[productIndex];
        public int DisplayedOf(int productIndex) => displayed[productIndex];

        void Awake() => Wire();

        // 말풍선의 기본 위치(대기열 머리 앵커 기준). 빌더가 정한 값을 처음에 기억해 둔다.
        Vector2 BubbleHome => bubbleHome;
        Vector2 bubbleHome;

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (bubble != null) bubbleHome = bubble.anchoredPosition;
            if (skipButton != null) skipButton.onClick.AddListener(Skip);
            HideBubble();
            if (coinTemplate != null) coinTemplate.gameObject.SetActive(false);
            if (itemTemplate != null) itemTemplate.gameObject.SetActive(false);
        }

        void OnDisable() => StopAnimation();

        // ── 진입 ────────────────────────────────────────────────

        /// <summary>Business 단계에 들어올 때 한 번. 연출을 처음부터 시작한다.</summary>
        public void Begin(GameSession s, ItemTable itemTable)
        {
            Wire();
            StopAnimation();
            Bind(s, itemTable);
            ReadNumbers();
            ShowNumbers();
            if (skipButton != null) skipButton.gameObject.SetActive(true);
            main = StartCoroutine(Run());
        }

        /// <summary>Settlement 단계(또는 연출 없이 들어올 때): 연출을 멈추고 마지막 모습으로 둔다.</summary>
        public void ShowFinal(GameSession s, ItemTable itemTable)
        {
            Wire();
            StopAnimation();
            Bind(s, itemTable);
            if (openedDay != s.Day) ReadNumbers(); // 영업 연출 없이 결산에 들어온 경우의 안전판
            ApplyFinalNumbers();
            ShowNumbers();
            if (skipButton != null) skipButton.gameObject.SetActive(false);
        }

        void Bind(GameSession s, ItemTable itemTable)
        {
            session = s;
            items = itemTable;
            if (subText != null) subText.text = "DAY " + s.Day;
        }

        void ReadNumbers()
        {
            openedDay = session.Day;
            var shop = session.Shop;
            var report = session.Business;
            for (int i = 0; i < ItemIds.Products.Length; i++)
            {
                var product = ItemIds.Products[i];
                sold[i] = report != null ? report.SoldOf(product).Quantity : 0;
                displayed[i] = shop.ItemOf(product).OnCounter + sold[i];
                remaining[i] = displayed[i];
            }
        }

        void ApplyFinalNumbers()
        {
            for (int i = 0; i < remaining.Length; i++) remaining[i] = displayed[i] - sold[i];
        }

        // ── 판 ──────────────────────────────────────────────────

        void ShowNumbers()
        {
            for (int i = 0; i < columns.Length && i < ItemIds.Products.Length; i++)
            {
                var product = ItemIds.Products[i];
                var column = columns[i];
                if (column.tile != null) column.tile.SetKey(SkinKeys.Tile(product));
                if (column.itemName != null) column.itemName.text = items != null ? items.DisplayNameOf(product) : product.ToString();
                if (column.count != null) column.count.text = remaining[i] + " / " + displayed[i];
                if (column.gaugeFill != null) column.gaugeFill.fillAmount = displayed[i] > 0 ? remaining[i] / (float)displayed[i] : 0f;
            }
        }

        // ── 연출 ────────────────────────────────────────────────

        IEnumerator Run()
        {
            var report = session.Business;
            int customers = Mathf.Max(1, report != null ? report.CustomerCount : 1);

            var rumours = new List<string>();
            var morning = session.Morning;
            if (morning != null && morning.Day == session.Day)
                foreach (var rumour in morning.Rumours) rumours.Add(rumour.Text);

            var plans = BusinessPlan.Build(customers, sold, rumours, session.Day);

            // 전체를 5~10초에 맞추려고 걸어오는 몫과 말풍선 몫을 같은 비율로 늘이거나 줄인다.
            int bubbles = BusinessPlan.BubbleCount(plans);
            float raw = BusinessPlan.RawSeconds(plans.Count, bubbles);
            float scale = raw > 0f ? BusinessPlan.TotalSeconds(plans.Count, bubbles) / raw : 1f;
            float walk = BusinessPlan.SecondsPerCustomer * scale;
            float bubbleSeconds = BusinessPlan.SecondsPerBubble * scale;

            for (int i = 0; i < plans.Count; i++)
                yield return Serve(plans[i], walk, bubbleSeconds);

            main = null;
            finishing = StartCoroutine(FinishAfterDelay());
        }

        IEnumerator Serve(CustomerPlan plan, float walkSeconds, float bubbleSeconds)
        {
            if (walkSeconds > 0f) yield return new WaitForSecondsRealtime(walkSeconds);

            float fade = Mathf.Min(0.15f, bubbleSeconds * 0.2f);
            for (int i = 0; i < plan.Lines.Count; i++)
            {
                ShowBubble(plan.Lines[i]);
                StartCoroutine(UiTween.Run(fade, t => bubbleGroup.alpha = t));

                if (i < plan.Units.Count)
                {
                    var product = plan.Units[i];
                    StartCoroutine(PopCoin());
                    StartCoroutine(PopItem(product));
                    Reduce(product, 1);
                }

                yield return new WaitForSecondsRealtime(Mathf.Max(0f, bubbleSeconds - fade));
                yield return UiTween.Run(fade, t => bubbleGroup.alpha = 1f - t);
                HideBubble();
            }
        }

        void Reduce(ItemId product, int units)
        {
            int index = Array.IndexOf(ItemIds.Products, product);
            if (index < 0) return;
            remaining[index] = Mathf.Max(0, remaining[index] - units);
            var column = columns[index];
            if (column.count != null) column.count.text = remaining[index] + " / " + displayed[index];
            float target = displayed[index] > 0 ? remaining[index] / (float)displayed[index] : 0f;
            if (column.gaugeFill != null) StartCoroutine(TweenGauge(column.gaugeFill, target));
        }

        static IEnumerator TweenGauge(Image fill, float target)
        {
            float from = fill.fillAmount;
            yield return UiTween.Run(0.25f, t =>
            {
                if (fill != null) fill.fillAmount = Mathf.Lerp(from, target, t);
            }, UiTween.EaseOutCubic);
        }

        void ShowBubble(string line)
        {
            if (bubble == null || bubbleText == null) return;
            bubbleText.text = line;
            bubbleText.textWrappingMode = TextWrappingModes.Normal;
            // 최대 폭은 보이는 화면 폭에서 양쪽 여백을 뺀 값으로도 제한한다. 긴 글은 줄바꿈으로 풍선이 커지고 화면 밖으로 나가지 않는다.
            var screenRect = (RectTransform)transform;
            float scale = screenRect.lossyScale.x > 0f ? screenRect.lossyScale.x : 1f;
            float visibleWidth = screenRect.rect.width;
            float maxWidth = Mathf.Min(bubbleMaxWidth, Mathf.Max(200f, visibleWidth - 2f * bubbleScreenMargin));
            float innerMax = maxWidth - bubblePadding.x;
            var preferred = bubbleText.GetPreferredValues(line, innerMax, 0f);
            float width = Mathf.Min(maxWidth, preferred.x + bubblePadding.x);
            float height = preferred.y + bubblePadding.y;
            bubble.sizeDelta = new Vector2(width, height);
            bubble.anchoredPosition = BubbleHome;
            if (bubbleGroup != null) bubbleGroup.alpha = 0f;
            bubble.gameObject.SetActive(true);
            ClampBubble(screenRect, scale);
        }

        // 풍선을 보이는 화면(이 화면 RectTransform) 안으로 밀어 넣는다: 가로·세로 모두 여백을 남긴다.
        void ClampBubble(RectTransform screenRect, float scale)
        {
            Canvas.ForceUpdateCanvases();
            var screenCorners = new Vector3[4];
            var bubbleCorners = new Vector3[4];
            screenRect.GetWorldCorners(screenCorners);
            bubble.GetWorldCorners(bubbleCorners);
            float margin = bubbleScreenMargin * scale;
            float dx = 0f, dy = 0f;
            if (bubbleCorners[2].x > screenCorners[2].x - margin) dx = screenCorners[2].x - margin - bubbleCorners[2].x;
            if (bubbleCorners[0].x + dx < screenCorners[0].x + margin) dx = screenCorners[0].x + margin - bubbleCorners[0].x;
            if (bubbleCorners[2].y > screenCorners[2].y - margin) dy = screenCorners[2].y - margin - bubbleCorners[2].y;
            if (bubbleCorners[0].y + dy < screenCorners[0].y + margin) dy = screenCorners[0].y + margin - bubbleCorners[0].y;
            if (dx != 0f || dy != 0f) bubble.position += new Vector3(dx, dy, 0f);
        }

        void HideBubble()
        {
            if (bubbleGroup != null) bubbleGroup.alpha = 0f;
            if (bubble != null) bubble.gameObject.SetActive(false);
        }

        // 팝 연출은 말풍선 길이(seconds)와 무관하게 자기 길이만큼 가고, 별도 코루틴이라 영업 전체 시간(BusinessPlan)을 늘리지 않는다.
        // 끝날 때 남은 팝은 StopAnimation/OnDisable이 지운다.
        IEnumerator PopCoin()
        {
            var coin = Spawn(coinTemplate, queueAnchor, null);
            if (coin == null) yield break;
            var group = coin.GetComponent<CanvasGroup>();
            var rect = (RectTransform)coin.transform;
            // 코인은 무대 상단 띠(위 25%) 어딘가에서 나타난다. 위로 300 떠오르면 화면 밖이라 상단 시작일 땐 올라가는 폭을 줄인다.
            Vector2 start = RandomStagePoint(coin.transform.parent, rect, 12f, 0.59f, 0.77f, new Vector2(0f, 20f));
            // 풍선처럼 느리게 떠올라(감속) 좌우로 살랑이며, 알파는 내내 일정하게 줄어든다.
            yield return UiTween.Run(1.2f, t =>
            {
                if (rect == null) return;
                float sway = 12f * Mathf.Sin(t * 1.5f * 2f * Mathf.PI);
                rect.anchoredPosition = start + new Vector2(sway, 120f * UiTween.EaseOutCubic(t));
                float scale = Mathf.Lerp(0.4f, 1f, UiTween.EaseOutBack(Mathf.Clamp01(t * 6f)));
                rect.localScale = new Vector3(scale, scale, 1f);
                group.alpha = 1f - t;
            });
            Despawn(coin);
        }

        IEnumerator PopItem(ItemId product)
        {
            var icon = Spawn(itemTemplate, counterAnchor, SkinKeys.Icon(product));
            if (icon == null) yield break;
            var rect = (RectTransform)icon.transform;
            // 아이템은 무대 하단 띠(아래 25%) 어딘가에서 나타난다.
            Vector2 start = RandomStagePoint(icon.transform.parent, rect, 0f, 0.03f, 0.25f, Vector2.zero);
            rect.anchoredPosition = start;
            var group = icon.GetComponent<CanvasGroup>();

            // 매대에서 팔려 아래로 내려가며 선형으로 사라진다.
            yield return UiTween.Run(1.0f, t =>
            {
                if (rect == null) return;
                float scale = Mathf.Lerp(0.3f, 1f, UiTween.EaseOutBack(Mathf.Clamp01(t * 4f)));
                rect.localScale = new Vector3(scale, scale, 1f);
                rect.anchoredPosition = start + new Vector2(0f, -60f * t);
                group.alpha = 1f - t;
            });
            Despawn(icon);
        }

        // 무대 사각형 안의 무작위 점(세로는 yMin~yMax 비율 구간, 가로는 양 끝 여백 제외)을 anchor 로컬 좌표로 돌려준다.
        // 무대가 없으면 fallback.
        // 가로는 무대와 보이는 화면(이 화면 RectTransform)이 겹치는 구간만 쓰고, 팝 자신의 반폭(+흔들림 sway)만큼 안쪽으로 들인다.
        // 무대 배경이 화면보다 넓어도 팝이 화면 가장자리에서 잘리지 않는다.
        Vector2 RandomStagePoint(Transform anchor, RectTransform pop, float sway, float yMin, float yMax, Vector2 fallback)
        {
            if (stage == null || anchor == null) return fallback;
            var stageCorners = new Vector3[4];
            var screenCorners = new Vector3[4];
            stage.GetWorldCorners(stageCorners);
            ((RectTransform)transform).GetWorldCorners(screenCorners);

            float scale = anchor.lossyScale.x > 0f ? anchor.lossyScale.x : 1f;
            float inset = (pop.rect.width * 0.5f + sway) * scale;
            float left = Mathf.Max(stageCorners[0].x, screenCorners[0].x) + inset;
            float right = Mathf.Min(stageCorners[2].x, screenCorners[2].x) - inset;
            float worldX = left < right ? UnityEngine.Random.Range(left, right) : (left + right) * 0.5f;

            Rect r = stage.rect;
            float y = Mathf.Lerp(r.yMin, r.yMax, UnityEngine.Random.Range(yMin, yMax));
            Vector3 worldY = stage.TransformPoint(new Vector3(0f, y, 0f));
            Vector3 local = anchor.InverseTransformPoint(new Vector3(worldX, worldY.y, worldY.z));
            return new Vector2(local.x, local.y);
        }

        // 템플릿을 복제해 앵커 아래에 둔다. 앵커 위치가 곧 (0,0)이다.
        GameObject Spawn(RectTransform template, RectTransform anchor, string key)
        {
            if (template == null || anchor == null) return null;
            var clone = Instantiate(template.gameObject, anchor);
            clone.SetActive(true);
            var rect = (RectTransform)clone.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            if (!clone.TryGetComponent<CanvasGroup>(out _)) clone.AddComponent<CanvasGroup>();
            if (key != null)
            {
                var skin = clone.GetComponent<SkinImage>();
                if (skin != null) skin.SetKey(key);
            }
            pops.Add(clone);
            return clone;
        }

        void Despawn(GameObject go)
        {
            if (go == null) return;
            pops.Remove(go);
            Destroy(go);
        }

        // ── 끝내기 ──────────────────────────────────────────────

        /// <summary>[건너뛰기]: 연출을 멈추고 마지막 상태로 점프한 뒤 곧 결산으로 넘어간다.</summary>
        public void Skip()
        {
            if (main == null || session == null) return; // 이미 끝나 가는 중이거나 연출이 없다.
            StopAnimation();
            ApplyFinalNumbers();
            ShowNumbers();
            if (skipButton != null) skipButton.gameObject.SetActive(false);
            finishing = StartCoroutine(FinishAfterDelay());
        }

        IEnumerator FinishAfterDelay()
        {
            yield return new WaitForSecondsRealtime(continueDelay);
            finishing = null;
            // 다른 이유로 단계가 바뀌었으면(예: 디버그) 아무것도 하지 않는다. Continue가 마지막 문장이다.
            if (session != null && session.Phase == GamePhase.Business) session.Continue();
        }

        void StopAnimation()
        {
            if (main != null) StopCoroutine(main);
            if (finishing != null) StopCoroutine(finishing);
            main = null;
            finishing = null;
            StopAllCoroutines(); // 걸어 둔 트윈(말풍선·코인·게이지)도 함께 멈춘다.
            foreach (var pop in pops)
                if (pop != null) Destroy(pop);
            pops.Clear();
            HideBubble();
        }
    }
}
