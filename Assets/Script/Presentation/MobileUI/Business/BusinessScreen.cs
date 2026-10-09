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
    /// 배경 위에 손님이 한 명씩 차례로 카운터 앞에 서서 말풍선을 띄우고, 산 것이 있으면 머리 위에 코인, 카운터에 물건이 뜨며
    /// 아래 판매 현황 판의 남은 수량·게이지가 줄어든다. 끝나면(또는 건너뛰면) 0.8초 뒤 <c>session.Continue()</c>로 결산에 넘어간다.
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
        EventTable events;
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

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (skipButton != null) skipButton.onClick.AddListener(Skip);
            HideBubble();
            if (coinTemplate != null) coinTemplate.gameObject.SetActive(false);
            if (itemTemplate != null) itemTemplate.gameObject.SetActive(false);
        }

        void OnDisable() => StopAnimation();

        // ── 진입 ────────────────────────────────────────────────

        /// <summary>Business 단계에 들어올 때 한 번. 연출을 처음부터 시작한다.</summary>
        public void Begin(GameSession s, ItemTable itemTable, EventTable eventTable)
        {
            Wire();
            StopAnimation();
            Bind(s, itemTable, eventTable);
            ReadNumbers();
            ShowNumbers();
            if (skipButton != null) skipButton.gameObject.SetActive(true);
            main = StartCoroutine(Run());
        }

        /// <summary>Settlement 단계(또는 연출 없이 들어올 때): 연출을 멈추고 마지막 모습으로 둔다.</summary>
        public void ShowFinal(GameSession s, ItemTable itemTable, EventTable eventTable)
        {
            Wire();
            StopAnimation();
            Bind(s, itemTable, eventTable);
            if (openedDay != s.Day) ReadNumbers(); // 영업 연출 없이 결산에 들어온 경우의 안전판
            ApplyFinalNumbers();
            ShowNumbers();
            if (skipButton != null) skipButton.gameObject.SetActive(false);
        }

        void Bind(GameSession s, ItemTable itemTable, EventTable eventTable)
        {
            session = s;
            items = itemTable;
            events = eventTable;
            if (subText != null) subText.text = s.Day + "일차 - 오후";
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
            float per = BusinessPlan.TotalSeconds(customers) / customers;

            var rumours = new List<string>();
            var morning = session.Morning;
            if (morning != null && morning.Day == session.Day && events != null)
                foreach (var rumour in morning.Rumours) rumours.Add(events.PhraseTextOf(rumour.PhraseId));

            var plans = BusinessPlan.Build(customers, sold, rumours, session.Day);
            for (int i = 0; i < plans.Count; i++)
                yield return Serve(plans[i], per);

            main = null;
            finishing = StartCoroutine(FinishAfterDelay());
        }

        IEnumerator Serve(CustomerPlan plan, float seconds)
        {
            float fade = Mathf.Min(0.15f, seconds * 0.2f);
            ShowBubble(plan.Line);
            StartCoroutine(UiTween.Run(fade, t => bubbleGroup.alpha = t));

            if (plan.HasPurchase)
            {
                StartCoroutine(PopCoin(seconds));
                StartCoroutine(PopItems(plan, seconds));
                foreach (var pair in plan.Bought) Reduce(pair.Key, pair.Value);
            }

            yield return new WaitForSecondsRealtime(Mathf.Max(0f, seconds - fade));
            yield return UiTween.Run(fade, t => bubbleGroup.alpha = 1f - t);
            HideBubble();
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
            float innerMax = bubbleMaxWidth - bubblePadding.x;
            var preferred = bubbleText.GetPreferredValues(line, innerMax, 0f);
            float width = Mathf.Min(bubbleMaxWidth, preferred.x + bubblePadding.x);
            float height = preferred.y + bubblePadding.y;
            bubble.sizeDelta = new Vector2(width, height);
            if (bubbleGroup != null) bubbleGroup.alpha = 0f;
            bubble.gameObject.SetActive(true);
        }

        void HideBubble()
        {
            if (bubbleGroup != null) bubbleGroup.alpha = 0f;
            if (bubble != null) bubble.gameObject.SetActive(false);
        }

        IEnumerator PopCoin(float seconds)
        {
            var coin = Spawn(coinTemplate, queueAnchor, null);
            if (coin == null) yield break;
            var group = coin.GetComponent<CanvasGroup>();
            var rect = (RectTransform)coin.transform;
            float life = Mathf.Min(1.1f, seconds * 0.9f);
            Vector2 start = new Vector2(0f, 20f);
            yield return UiTween.Run(life, t =>
            {
                if (rect == null) return;
                rect.anchoredPosition = start + new Vector2(0f, 150f * UiTween.EaseOutCubic(t));
                float scale = Mathf.Lerp(0.4f, 1f, UiTween.EaseOutBack(Mathf.Clamp01(t * 3f)));
                rect.localScale = new Vector3(scale, scale, 1f);
                group.alpha = t < 0.5f ? 1f : 1f - (t - 0.5f) * 2f;
            });
            Despawn(coin);
        }

        IEnumerator PopItems(CustomerPlan plan, float seconds)
        {
            var spawned = new List<GameObject>();
            int count = plan.Bought.Count;
            for (int i = 0; i < count; i++)
            {
                var icon = Spawn(itemTemplate, counterAnchor, SkinKeys.Icon(plan.Bought[i].Key));
                if (icon == null) continue;
                var rect = (RectTransform)icon.transform;
                float spread = 100f;
                rect.anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * spread, 0f);
                spawned.Add(icon);
            }

            float life = Mathf.Min(1.3f, seconds * 0.95f);
            yield return UiTween.Run(life, t =>
            {
                foreach (var icon in spawned)
                {
                    if (icon == null) continue;
                    var rect = (RectTransform)icon.transform;
                    float scale = Mathf.Lerp(0.3f, 1f, UiTween.EaseOutBack(Mathf.Clamp01(t * 4f)));
                    rect.localScale = new Vector3(scale, scale, 1f);
                    var pos = rect.anchoredPosition;
                    pos.y = 36f * UiTween.EaseOutCubic(t);
                    rect.anchoredPosition = pos;
                    icon.GetComponent<CanvasGroup>().alpha = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                }
            });
            foreach (var icon in spawned) Despawn(icon);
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
