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
    /// 장면 = 배경(화면 전체 cover) + 점원(배경과 같은 크기로 포갬) + 손님 뒷모습 레이어(<see cref="LayeredIllustration"/>).
    /// 손님은 가게 앞에서부터 왼쪽 아래로 일정 간격을 두고 3명이 줄을 선다(그림은 6종 중 무작위). 맨 앞 손님이 물건을 사고 나면
    /// 흐려지며 사라지고, 뒤 손님들이 한 칸씩 앞으로 오며 새 손님이 줄 끝에 나타난다. 줄 위치·간격·크기는 인스펙터(손님 줄)에서 바로 만질 수 있다.
    /// 물건 하나가 팔릴 때마다 맨 앞 손님이 바뀐다: 말풍선 하나(= 물건 하나)가 손님 한 명이고, 말풍선은 늘 하나뿐이다.
    /// 그때마다 손님 머리 위에 코인, 카운터에 그 제품 아이콘이 뜨며 아래 판매 현황 판의 그 제품이 정확히 1 줄어든다.
    /// 아무것도 안 산 손님은 구경 말풍선 하나만 띄운다(코인·물건·판 변화 없음).
    /// 전체 길이는 <see cref="BusinessPlan.TotalSeconds"/>(5~10초)이고, 말풍선 하나마다 줄 당기기 40% + 말풍선 60%로 나눈다.
    /// 끝나면(또는 건너뛰면 — 판은 곧바로 최종 수량) 0.8초 뒤 <c>session.Continue()</c>로 결산에 넘어간다.
    ///
    /// 연출 위치(말풍선·코인·물건)는 배경 레이어와 같은 크기·위치로 맞춘 무대 안의 정규화 좌표라 화면 비율이 달라도 그림을 따라간다.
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

        [Header("장면(배경 + 점원 + 손님 레이어)")]
        [Tooltip("레이어 순서: 0 배경, 1 점원, 2 카운터, 3 팔, 4~7 손님 자리(4 = 맨 앞, 7 = 줄 끝 뒤에서 들어오는 자리).")]
        [SerializeField] LayeredIllustration layered;
        [Tooltip("손님 자리 레이어 Image 4장(layered의 4~7번과 같은 오브젝트). 투명도로 보이고 숨긴다.")]
        [SerializeField] Image[] customerLayers;
        [Tooltip("배경 레이어 Image(layered의 0번). 연출 무대가 이 크기·위치를 따라간다.")]
        [SerializeField] Image backLayer;
        [Tooltip("0 = 배경만 쓴다(점원은 아래 '점원' 값). 배경 coverPivotY 0.7 = 화면이 그림보다 넓을 때 위쪽이 더 보인다. 비어 있으면 코드 기본값(SceneDefault)으로 채운다.")]
        [SerializeField] LayerAdjust[] sceneAdjust;

        [Header("점원(배경 그림 안의 비율 좌표, 원점 = 좌하단) — 배경에 붙어 움직여 해상도가 바뀌어도 같은 자리")]
        [Tooltip("점원·팔 그림 가운데가 놓일 배경 위 위치. (0.5, 0.5) + 크기 1 = 배경과 정확히 포개짐. 기본 크기 0.5 = 손님과 비슷한 크기, x 0.62 = 세로로 긴 폰에서도 오른쪽에 조금만 여백을 남기고 붙는 자리. 줄일 때는 y = 0.28 + 0.22 x 크기로 두면 소녀 몸 아래 끝이 카운터 뒤에 그대로 숨는다.")]
        [SerializeField] Vector2 clerkPos = new Vector2(0.62f, 0.39f);
        [Tooltip("점원·팔 크기. 1 = 배경과 같은 크기(원본 그대로 포개짐).")]
        [SerializeField] float clerkScale = 0.5f;

        [Header("손님 줄(배경 그림 안의 비율 좌표, 원점 = 좌하단)")]
        [Tooltip("위치 조정용. 켜면 영업 연출을 멈추고 손님 3명을 줄 선 채로 계속 보여 준다(결산으로 안 넘어간다). 끄면 영업을 마치고 결산으로 넘어간다. 플레이 전에 켜 두면 영업 화면에 들어오자마자 멈춘다.")]
        [SerializeField] bool previewQueue;
        [Tooltip("맨 앞 손님(가게 앞)의 발밑 가운데 위치. x 0.5 = 화면 가운데. 손님 그림은 아래가 잘린 상반신이라 바닥 근처에 둔다.")]
        [SerializeField] Vector2 queueFront = new Vector2(0.5f, 0.14f);
        [Tooltip("한 사람 뒤로 갈 때마다 더하는 위치. 왼쪽 아래 = (-x, -y).")]
        [SerializeField] Vector2 queueStep = new Vector2(-0.2f, -0.08f);
        [Tooltip("맨 앞 손님 크기. 1 = 손님 그림 픽셀이 배경 그림 픽셀과 같은 크기.")]
        [SerializeField] float customerScale = 0.55f;
        [Tooltip("한 사람 뒤로 갈 때마다 곱하는 크기. 1보다 크면 줄 뒤(화면 앞쪽) 손님이 더 크다.")]
        [SerializeField] float queueScaleStep = 1.15f;
        [Tooltip("다 산 손님이 흐려지며 사라지는 동안 미끄러지는 거리(배경 비율). 기본 = 왼쪽으로.")]
        [SerializeField] Vector2 leaveDrift = new Vector2(-0.15f, 0f);
        [Tooltip("말풍선·코인 기준점: 맨 앞 손님 그림 윗변 가운데에서 더하는 위치(배경 비율).")]
        [SerializeField] Vector2 bubbleOffset = new Vector2(0f, -0.03f);
        [Tooltip("코인이 나타나는 세로 구간(배경 높이 비율, x = 아래, y = 위).")]
        [SerializeField] Vector2 coinBandY = new Vector2(0.44f, 0.56f);
        [Tooltip("팔린 물건 아이콘이 나타나는 세로 구간(배경 높이 비율, 카운터 위).")]
        [SerializeField] Vector2 itemBandY = new Vector2(0.29f, 0.36f);

        [Header("무대(배경 레이어를 따라가는 빈 RectTransform — 연출 앵커의 부모, 손님 레이어보다 위에 그려진다)")]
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

        // 손님 줄 상태
        const int QueueSlots = 3; // 줄 서는 손님 수
        const int CustomerLayerStart = 4; // layered 안에서 손님 레이어가 시작하는 번호(0 배경, 1 점원, 2 카운터, 3 팔)
        readonly List<int> customerLooks = new List<int>(); // 손님 순번 → 그림 번호(SkinKeys.IllustSaleCustomers)
        int head; // 지금 맨 앞(카운터 앞)에 선 손님 순번
        int customerTotal;
        bool queueVisible;
        float advance; // 0..1: 맨 앞 손님이 떠나고 줄이 한 칸 당겨지는 진행도(0 = 멈춤)
        LayerAdjust[] runtimeAdjust;
        bool previewing; // previewQueue가 실제로 적용된 상태
        bool resumeAfterPreview; // 미리보기를 끄면 영업을 마치고 결산으로 넘어가야 하는가
        Image clerkImage;
        readonly LayerAdjust clerkAdjust = new LayerAdjust { onStage = true, stagePivot = new Vector2(0.5f, 0.5f) };
        readonly LayerAdjust deskAdjust = new LayerAdjust { onStage = true, stagePivot = new Vector2(0.5f, 0.5f), stagePos = new Vector2(0.5f, 0.5f), stagePixelScale = 1f };
        readonly LayerAdjust armAdjust = new LayerAdjust { onStage = true, stagePivot = new Vector2(0.5f, 0.5f) };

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

        void Update()
        {
            if (previewQueue != previewing) TogglePreview();
            if (previewing)
            {
                head = 0;
                advance = 0f;
                queueVisible = true;
            }
            if (runtimeAdjust != null) UpdateQueue();
        }

        // 손님 줄 미리보기: 연출을 멈추고 맨 앞부터 3명을 세워 둔다. 끄면(영업 중이었다면) 최종 수량으로 맞추고 결산으로 넘어간다.
        void TogglePreview()
        {
            previewing = previewQueue;
            if (previewing)
            {
                if (main != null || finishing != null)
                {
                    StopAnimation();
                    resumeAfterPreview = true;
                }
                EnsurePreviewQueue();
                return;
            }
            HideQueue();
            if (!resumeAfterPreview) return;
            resumeAfterPreview = false;
            ApplyFinalNumbers();
            ShowNumbers();
            if (skipButton != null) skipButton.gameObject.SetActive(false);
            finishing = StartCoroutine(FinishAfterDelay());
        }

        void EnsurePreviewQueue()
        {
            if (runtimeAdjust == null) SetupScene();
            if (customerLooks.Count < QueueSlots) StartQueue(Mathf.Max(customerTotal, QueueSlots));
            customerTotal = Mathf.Max(customerTotal, QueueSlots);
            head = 0;
            advance = 0f;
            queueVisible = true;
            ApplyCustomerKeys();
            UpdateQueue();
        }

        // ── 진입 ────────────────────────────────────────────────

        /// <summary>Business 단계에 들어올 때 한 번. 연출을 처음부터 시작한다.</summary>
        public void Begin(GameSession s, ItemTable itemTable)
        {
            Wire();
            StopAnimation();
            Bind(s, itemTable);
            ReadNumbers();
            ShowNumbers();
            var plans = BuildPlans();
            StartQueue(Mathf.Max(1, BusinessPlan.BubbleCount(plans))); // 말풍선 하나(= 팔린 물건 하나)마다 손님 한 명
            if (previewQueue)
            {
                // 위치 조정 미리보기: 연출을 시작하지 않고 줄만 세워 둔다. 끄면 결산으로 넘어간다.
                previewing = true;
                resumeAfterPreview = true;
                if (skipButton != null) skipButton.gameObject.SetActive(false);
                EnsurePreviewQueue();
                return;
            }
            if (skipButton != null) skipButton.gameObject.SetActive(true);
            main = StartCoroutine(Run(plans));
        }

        /// <summary>Settlement 단계(또는 연출 없이 들어올 때): 연출을 멈추고 마지막 모습으로 둔다.</summary>
        public void ShowFinal(GameSession s, ItemTable itemTable)
        {
            Wire();
            StopAnimation();
            Bind(s, itemTable);
            SetupScene();
            HideQueue(); // 결산 때는 손님이 다 돌아간 뒤의 가게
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

        // 오늘의 손님 계획(대사·산 물건). 손님 수는 세션 값이지만, 화면에서는 말풍선 하나(= 물건 하나)마다 손님 한 명이 카운터에 선다.
        List<CustomerPlan> BuildPlans()
        {
            var report = session.Business;
            int customers = Mathf.Max(1, report != null ? report.CustomerCount : 1);
            var rumours = new List<string>();
            var morning = session.Morning;
            if (morning != null && morning.Day == session.Day)
                foreach (var rumour in morning.Rumours) rumours.Add(rumour.Text);
            return BusinessPlan.Build(customers, sold, rumours, session.Day);
        }

        IEnumerator Run(List<CustomerPlan> plans)
        {
            // 전체를 5~10초(BusinessPlan.TotalSeconds)에 맞추고, 말풍선 하나마다 [줄 당기기 40% + 말풍선 60%]로 나눈다.
            int bubbles = Mathf.Max(1, BusinessPlan.BubbleCount(plans));
            float per = BusinessPlan.TotalSeconds(plans.Count, bubbles) / bubbles;
            float walk = per * 0.4f;
            float bubbleSeconds = per * 0.6f;

            // 말풍선 하나 = 손님 한 명. 첫 손님은 이미 줄 맨 앞에 서 있으니 잠깐 쉬고, 그다음부터는 앞 손님이 떠나며 줄이 당겨진다.
            int step = 0;
            foreach (var plan in plans)
            {
                for (int i = 0; i < plan.Lines.Count; i++, step++)
                {
                    if (step == 0) { if (walk > 0f) yield return new WaitForSecondsRealtime(walk); }
                    else yield return AdvanceQueue(walk);
                    yield return ServeLine(plan.Lines[i], i < plan.Units.Count ? plan.Units[i] : (ItemId?)null, bubbleSeconds);
                }
            }

            main = null;
            StartCoroutine(AdvanceQueue(walk)); // 마지막 손님도 흐려지며 떠난다(결산으로 넘어가기 전 대기와 겹친다)
            finishing = StartCoroutine(FinishAfterDelay());
        }

        // 맨 앞 손님 한 명의 말풍선 하나. 산 물건이 있으면 코인·물건 아이콘을 띄우고 판을 1 줄인다.
        IEnumerator ServeLine(string line, ItemId? product, float bubbleSeconds)
        {
            float fade = Mathf.Min(0.15f, bubbleSeconds * 0.2f);
            ShowBubble(line);
            StartCoroutine(UiTween.Run(fade, t => bubbleGroup.alpha = t));

            if (product.HasValue)
            {
                StartCoroutine(PopCoin());
                StartCoroutine(PopItem(product.Value));
                Reduce(product.Value, 1);
            }

            yield return new WaitForSecondsRealtime(Mathf.Max(0f, bubbleSeconds - fade));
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
            Vector2 start = RandomStagePoint(coin.transform.parent, rect, 12f, coinBandY.x, coinBandY.y, new Vector2(0f, 20f));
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
            // 아이템은 카운터 위 띠(itemBandY) 어딘가에서 나타난다.
            Vector2 start = RandomStagePoint(icon.transform.parent, rect, 0f, itemBandY.x, itemBandY.y, Vector2.zero);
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
            HideQueue();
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
            StopAllCoroutines(); // 걸어 둔 트윈(말풍선·코인·게이지·줄 당기기)도 함께 멈춘다.
            advance = 0f;
            foreach (var pop in pops)
                if (pop != null) Destroy(pop);
            pops.Clear();
            HideBubble();
        }

        // ── 장면·손님 줄 ────────────────────────────────────────

        static LayerAdjust[] SceneDefault() => new[] { new LayerAdjust { coverPivotY = 0.7f } };

        LayerAdjust[] SceneAdjust
        {
            get
            {
                if (sceneAdjust == null || sceneAdjust.Length < 1) sceneAdjust = SceneDefault();
                return sceneAdjust;
            }
        }

        int CustomerLayerCount => customerLayers != null ? Mathf.Min(customerLayers.Length, QueueSlots + 1) : 0;

        // 레이어 조정값을 붙이고 키를 넣는다. 손님 레이어는 배경 아트 위의 한 점(onStage)에 원래 픽셀 비율로 올라간다.
        void SetupScene()
        {
            if (layered == null) return;
            int count = CustomerLayerCount;
            if (runtimeAdjust == null || runtimeAdjust.Length != CustomerLayerStart + count)
            {
                runtimeAdjust = new LayerAdjust[CustomerLayerStart + count];
                for (int s = 0; s < count; s++)
                    runtimeAdjust[CustomerLayerStart + s] = new LayerAdjust { onStage = true, stagePivot = new Vector2(0.5f, 0f) };
            }
            runtimeAdjust[0] = SceneAdjust[0];
            runtimeAdjust[1] = clerkAdjust;
            runtimeAdjust[2] = deskAdjust;
            runtimeAdjust[3] = armAdjust;

            var keys = new string[CustomerLayerStart + count];
            keys[0] = SkinKeys.IllustSaleBack;
            keys[1] = SkinKeys.IllustSaleClerk;
            keys[2] = SkinKeys.IllustSaleDesk;
            keys[3] = SkinKeys.IllustSaleArm;
            for (int s = 0; s < count; s++) keys[CustomerLayerStart + s] = SkinKeys.IllustSaleCustomers[s % SkinKeys.IllustSaleCustomers.Length];
            layered.SetAdjust(runtimeAdjust);
            if (!layered.TrySetKeys(keys)) Debug.LogWarning("[BusinessScreen] 영업 화면 일러스트 키가 스킨에 없습니다(illust_sale_*).");
            UpdateQueue();
        }

        // 화면의 줄은 늘 꽉 차 있다: 실제로 사는 손님(customers) 뒤에 기다리는 손님을 (줄 길이 - 1)명 더 세운다.
        // 세션의 손님 수는 1 + N/100이라 보통 1~2명이어서, 그대로면 줄이 비어 보인다. 뒤 손님들은 연출이 끝날 때까지 기다리기만 한다.
        // 손님마다 그림을 무작위로 정한다. 바로 앞 세 사람과는 겹치지 않게 해서, 한 화면에 보이는 손님(최대 4명)이 모두 다르다.
        void StartQueue(int customers)
        {
            SetupScene();
            customers += QueueSlots - 1;
            customerTotal = customers;
            head = 0;
            advance = 0f;
            queueVisible = true;
            customerLooks.Clear();
            int looks = SkinKeys.IllustSaleCustomers.Length;
            var choices = new List<int>(looks);
            for (int c = 0; c < customers; c++)
            {
                choices.Clear();
                for (int k = 0; k < looks; k++)
                {
                    bool recent = false;
                    for (int back = 1; back <= QueueSlots && c - back >= 0; back++)
                        if (customerLooks[c - back] == k) recent = true;
                    if (!recent) choices.Add(k);
                }
                customerLooks.Add(choices.Count > 0 ? choices[UnityEngine.Random.Range(0, choices.Count)] : UnityEngine.Random.Range(0, looks));
            }
            ApplyCustomerKeys();
            UpdateQueue();
        }

        void HideQueue()
        {
            queueVisible = false;
            advance = 0f;
            UpdateQueue();
        }

        // 자리 s의 레이어에 손님 (head + s)의 그림을 넣는다.
        void ApplyCustomerKeys()
        {
            if (layered == null) return;
            for (int s = 0; s < CustomerLayerCount; s++)
            {
                int c = head + s;
                if (c < customerLooks.Count) layered.SetLayerKey(CustomerLayerStart + s, SkinKeys.IllustSaleCustomers[customerLooks[c]]);
            }
        }

        // 맨 앞 손님이 흐려지며 떠나고 나머지가 한 칸씩 앞으로 온다. 끝나면 자리별 그림을 한 칸씩 당겨 처음 배치로 되돌린다(겉보기는 그대로).
        IEnumerator AdvanceQueue(float seconds)
        {
            yield return UiTween.Run(Mathf.Max(0.05f, seconds), t =>
            {
                advance = t;
                UpdateQueue();
            });
            head++;
            advance = 0f;
            ApplyCustomerKeys();
            UpdateQueue();
        }

        Vector2 SlotPos(int slot) => queueFront + queueStep * slot;
        float SlotScale(int slot) => customerScale * Mathf.Pow(queueScaleStep, slot);

        // 자리별 위치·크기·투명도를 지금 상태(head, advance)와 인스펙터 값으로 다시 정한다. 매 프레임 불러도 싸다.
        void UpdateQueue()
        {
            if (runtimeAdjust == null) return;
            runtimeAdjust[0] = SceneAdjust[0];
            runtimeAdjust[1] = clerkAdjust;
            runtimeAdjust[2] = deskAdjust;
            runtimeAdjust[3] = armAdjust;
            ApplyClerk();
            float move = Mathf.SmoothStep(0f, 1f, advance);
            for (int s = 0; s < CustomerLayerCount; s++)
            {
                var a = runtimeAdjust[CustomerLayerStart + s];
                Vector2 pos;
                float scale, alpha;
                if (s == 0)
                {
                    pos = SlotPos(0) + leaveDrift * advance;
                    scale = SlotScale(0);
                    alpha = 1f - advance;
                }
                else
                {
                    pos = Vector2.Lerp(SlotPos(s), SlotPos(s - 1), move);
                    scale = Mathf.Lerp(SlotScale(s), SlotScale(s - 1), move);
                    alpha = s < QueueSlots ? 1f : advance; // 줄 끝 뒤 자리는 줄이 당겨질 때만 나타난다
                }
                a.stagePos = pos;
                a.stagePixelScale = scale;
                bool exists = queueVisible && head + s < customerTotal;
                var image = customerLayers[s];
                if (image != null) image.color = new Color(1f, 1f, 1f, exists ? alpha : 0f);
            }
            SyncStage();
        }

        // 점원(소녀)·팔은 배경 아트 위의 한 점에 같이 올린다(onStage). 픽셀 배율 = 배경 폭 / 점원 폭 x clerkScale이라 1이면 배경과 같은 크기로 포개진다.
        // 카운터는 clerkScale과 무관하게 배경과 같은 크기·자리로 포개 둔다.
        void ApplyClerk()
        {
            clerkAdjust.stagePos = clerkPos;
            clerkAdjust.scale = 1f;
            clerkAdjust.offset = Vector2.zero;
            float match = 1f;
            if (clerkImage == null && layered != null)
            {
                var found = layered.transform.Find("Clerk"); // 빌더가 만든 점원 레이어 이름
                if (found != null) clerkImage = found.GetComponent<Image>();
            }
            if (clerkImage != null && clerkImage.sprite != null && backLayer != null && backLayer.sprite != null && clerkImage.sprite.rect.width > 0f)
                match = backLayer.sprite.rect.width / clerkImage.sprite.rect.width;
            clerkAdjust.stagePixelScale = match * clerkScale;

            armAdjust.stagePos = clerkAdjust.stagePos;
            armAdjust.scale = 1f;
            armAdjust.offset = Vector2.zero;
            armAdjust.stagePixelScale = clerkAdjust.stagePixelScale;

            deskAdjust.stagePos = new Vector2(0.5f, 0.5f);
            deskAdjust.scale = 1f;
            deskAdjust.offset = Vector2.zero;
            deskAdjust.stagePixelScale = match;
        }

        // 연출 무대(말풍선·코인·물건의 부모)를 배경 레이어와 같은 크기·위치로 맞추고, 대기열 앵커를 맨 앞 손님 머리 위에 둔다.
        void SyncStage()
        {
            if (stage != null && backLayer != null)
            {
                var back = backLayer.rectTransform;
                stage.anchorMin = back.anchorMin;
                stage.anchorMax = back.anchorMax;
                stage.pivot = back.pivot;
                stage.sizeDelta = back.sizeDelta;
                stage.anchoredPosition = back.anchoredPosition;
            }

            var front = customerLayers != null && customerLayers.Length > 0 ? customerLayers[0] : null;
            float top = queueFront.y;
            if (front != null && front.sprite != null && backLayer != null && backLayer.sprite != null && backLayer.sprite.rect.height > 0f)
                top += front.sprite.rect.height * customerScale / backLayer.sprite.rect.height;
            var point = new Vector2(queueFront.x + bubbleOffset.x, top + bubbleOffset.y);
            if (queueAnchor != null) queueAnchor.anchorMin = queueAnchor.anchorMax = point;
            if (bubble != null) bubble.anchorMin = bubble.anchorMax = point;
        }
    }
}
