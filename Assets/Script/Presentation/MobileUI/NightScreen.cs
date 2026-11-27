using System.Collections;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 밤 전투 화면(Night 단계). 해 질 녘 대치 → 턴별 줄다리기(게이지·흔들림) → 등급별 엔딩 → "터치하여 계속" 순으로 연출한다.
    /// 전투는 시각으로만 보여 준다: 게이지에 숫자·퍼센트를 두지 않는다. 습격 여부도 여기서 밝히지 않는다(다음 날 아침 결과).
    /// 연출은 Night에 들어올 때 한 번 시작하고(<see cref="Begin"/>), 마지막의 터치가 <c>session.Continue()</c>를 부른다.
    /// 그림은 앞(artFront)·뒤(artBack) 두 장으로 크로스페이드한다.
    /// </summary>
    public sealed class NightScreen : MonoBehaviour
    {
        [Header("머리글")]
        [SerializeField] TMP_Text dayText;

        [Header("무대")]
        [SerializeField] RectTransform shaker;
        [SerializeField] Image artFront;
        [SerializeField] Image artBack;
        [Tooltip("화면 전체 어두운 배경(앞 그림을 따라간다)")]
        [SerializeField] SkinImage backdrop;

        [Header("게이지(채움; 가로 Filled)")]
        [SerializeField] Image blueFill;
        [SerializeField] Image redFill;

        [Header("배너·안내·번쩍임")]
        [SerializeField] RectTransform banner;
        [SerializeField] CanvasGroup bannerGroup;
        [SerializeField] TMP_Text bannerText;
        [Tooltip("결과 배너 스프라이트(승/패에 따라 갈아 끼운다)")]
        [SerializeField] SkinImage bannerArt;
        [Tooltip("결과 문장 뒤 전투 그림을 어둡게 누르는 판(알파 0.8)")]
        [SerializeField] Image resultDim;
        [SerializeField] GameObject promptRoot; // 어두운 받침 + 안내 글자. 켜고 끄는 단위다.
        [SerializeField] TMP_Text promptText;
        [SerializeField] Image flash;

        [Header("버튼")]
        [SerializeField] Button skipButton;
        [SerializeField] Button tapButton;
        [Tooltip("오른쪽 위 [?]. 터치 대기 중에만 보인다.")]
        [SerializeField] HelpButton helpButton;

        [Header("연출 값")]
        [SerializeField] float duskSeconds = 1.5f;
        [SerializeField] float fadeSeconds = 0.3f;
        [SerializeField] float roundsTotalSeconds = 4.5f;
        [SerializeField] float roundMin = 0.25f;
        [SerializeField] float roundMax = 0.8f;
        [SerializeField] float shakeAmount = 8f;
        [SerializeField] float shakeSeconds = 0.15f;
        [SerializeField] float dawnSeconds = 1.5f;

        [Header("아이템 분출(연출 전용). 거리·속도는 무대 크기 비율이라 기기가 바뀌어도 모양이 같다.")]
        [SerializeField] RectTransform dropLayer;
        [SerializeField] Image dropTemplate;
        [Tooltip("전투 구름 중심: 앞 그림 안의 정규 좌표(0~1, 왼쪽 아래 기준)")]
        [SerializeField] Vector2 cloudUv = new Vector2(0.53f, 0.18f);
        [Tooltip("발사 지점이 흩어지는 타원 반지름(무대 너비 비율)")]
        [SerializeField] Vector2 cloudRadius = new Vector2(0.3f, 0.15f);
        [Tooltip("중력(무대 높이/초²)")]
        [SerializeField] float dropGravity = 2.2f;
        [Tooltip("최고점 높이 범위(무대 높이 비율, 발사 지점 기준)")]
        [SerializeField] Vector2 dropPeakRange = new Vector2(0.08f, 0.4f);
        [Tooltip("가로 속도 범위(무대 너비/초). 방향은 좌우 무작위")]
        [SerializeField] Vector2 dropSideSpeedRange = new Vector2(0.15f, 1.1f);
        [SerializeField] float dropSpinMax = 360f;
        [SerializeField] float dropPopSeconds = 0.12f;
        [Tooltip("한 턴에 여러 개가 나올 때 사이 간격(초)")]
        [SerializeField] float dropStagger = 0.06f;

        static readonly Color DuskTint = new Color32(0xFF, 0xB0, 0x70, 0xFF);
        static readonly Color DawnTint = new Color32(0xFF, 0xC9, 0xA0, 0xFF);
        static readonly Color PotionTint = new Color(0.45f, 1f, 0.55f, 1f);
        static readonly Color BackdropColor = new Color(0.32f, 0.3f, 0.3f, 1f);

        GameSession session;
        NightReport night;
        bool wired;
        Coroutine main;
        string frontKey = SkinKeys.CombatStandoff;
        float finalBlue = 1f;
        float finalRed = 1f;
        readonly List<GameObject> drops = new List<GameObject>();
        int dropsSpawnedTotal;

        /// <summary>연출이 돌고 있는지(엔딩 포함, 안내가 뜨기 전까지). 검증 코드가 읽는다.</summary>
        public bool IsPlaying => main != null;
        /// <summary>"화면을 터치하여 계속"이 떠서 터치를 기다리는 중인지.</summary>
        public bool IsWaitingForTap => tapButton != null && tapButton.gameObject.activeSelf;
        /// <summary>모험가(파랑)·몬스터(빨강) 게이지 한 줄(아이콘 + 막대). 튜토리얼 하이라이트용.</summary>
        public RectTransform AdventurerGaugeRect => blueFill != null ? blueFill.rectTransform.parent.parent as RectTransform : null;
        public RectTransform MonsterGaugeRect => redFill != null ? redFill.rectTransform.parent.parent as RectTransform : null;

        /// <summary>
        /// Begin에서 연출을 시작하기 전에 부른다. true를 돌려주면 첫 모습(게이지가 보이는 채)으로 멈춰 두고, 넘겨 준 이어가기 동작을 부를 때 연출을 시작한다.
        /// 튜토리얼 16~17단계가 쓴다. 비어 있으면 곧바로 시작한다.
        /// </summary>
        public System.Func<System.Action, bool> BeforeStart;

        int beginId; // 보류 중에 Begin이 다시 불리면 이전 이어가기 동작은 무효다.

        public Button SkipButton => skipButton;
        public Button TapButton => tapButton;
        public float BlueFill => blueFill != null ? blueFill.fillAmount : 0f;
        public float RedFill => redFill != null ? redFill.fillAmount : 0f;
        public string BannerLabel => banner != null && banner.gameObject.activeSelf ? bannerText.text : "";
        public string FrontKey => frontKey;
        /// <summary>화면에 남아 있는 드롭 수(검증용).</summary>
        public int ActiveDropCount => drops.Count;
        /// <summary>이번 밤 연출에서 만든 드롭 누적 수(검증용).</summary>
        public int DropsSpawnedTotal => dropsSpawnedTotal;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (skipButton != null) skipButton.onClick.AddListener(Skip);
            if (tapButton != null) tapButton.onClick.AddListener(OnTap);
            if (helpButton != null) helpButton.VisibleWhen = () => IsWaitingForTap; // 연출이 끝나 터치 대기 중일 때만 [?]
        }

        void OnDisable() => StopAnimation();

        // ── 진입 ────────────────────────────────────────────────

        /// <summary>Night 단계에 들어올 때 한 번. 연출을 처음부터 시작한다.</summary>
        public void Begin(GameSession s)
        {
            Wire();
            StopAnimation();
            session = s;
            dropsSpawnedTotal = 0;
            night = s.Night;
            if (dayText != null) dayText.text = "DAY " + (night != null ? night.Day : s.Day);
            ComputeFinals();
            ResetVisuals();
            int id = ++beginId;
            if (BeforeStart != null && BeforeStart(() => { if (id == beginId && isActiveAndEnabled) StartRun(); }))
            {
                // 보류: 게이지가 보이는 첫 모습으로 멈춰 둔다(안내 중에 게이지가 비어 보이지 않게).
                SetFills(night != null ? night.StartBlue : 1f, 1f);
                if (skipButton != null) skipButton.gameObject.SetActive(false);
                return;
            }
            StartRun();
        }

        void StartRun()
        {
            if (skipButton != null) skipButton.gameObject.SetActive(true);
            main = StartCoroutine(Run());
        }

        void ResetVisuals()
        {
            SetFront(SkinKeys.CombatStandoff, DuskTint);
            HideBack();
            SetFills(0f, 0f);
            ClearDrops();
            if (blueFill != null) blueFill.color = Color.white;
            if (banner != null) banner.gameObject.SetActive(false);
            if (resultDim != null) resultDim.gameObject.SetActive(false);
            if (promptRoot != null) promptRoot.SetActive(false);
            if (tapButton != null) tapButton.gameObject.SetActive(false);
            SetFlash(0f);
            SetShake(Vector2.zero);
        }

        // 턴 기록 마지막 값으로 게이지의 최종 높이를 구한다(건너뛰기용). 턴이 없으면 파랑은 시작값, 빨강은 가득.
        void ComputeFinals()
        {
            finalBlue = night != null ? night.StartBlue : 1f;
            finalRed = 1f;
            if (night == null || night.Turns.Count == 0) return;
            var last = night.Turns[night.Turns.Count - 1];
            finalBlue = last.Blue;
            finalRed = last.Red;
        }

        // ── 연출 ────────────────────────────────────────────────

        IEnumerator Run()
        {
            // 1) 해 질 녘 → 밤: 대치 그림의 색이 따뜻한 노을빛에서 흰색으로, 파랑은 0에서 시작 기력까지, 빨강은 0에서 가득.
            float startBlue = night != null ? night.StartBlue : 1f;
            yield return UiTween.Run(duskSeconds, t =>
            {
                artFront.color = Color.Lerp(DuskTint, Color.white, t);
                SetFills(t * startBlue, t);
            }, UiTween.EaseOutCubic);

            // 2) 격돌: 턴마다 두 게이지가 줄다리기(파랑 = 기력, 빨강 = 남은 던전). 진행도 5%마다 산출물이 튀어 나간다(한 턴 최대 3개).
            if (night != null && night.Turns.Count > 0)
            {
                yield return Crossfade(SkinKeys.CombatFight, Color.white);
                float seconds = Mathf.Clamp(roundsTotalSeconds / night.Turns.Count, roundMin, roundMax);
                int dropsDone = 0;
                foreach (var turn in night.Turns)
                {
                    StartCoroutine(Shake());
                    if (turn.PotionUsed) StartCoroutine(PotionFlash());
                    int reached = Mathf.Min(20, Mathf.FloorToInt(turn.Advance * 20f + 1e-4f));
                    int count = Mathf.Min(3, reached - dropsDone);
                    for (int i = 0; i < count; i++) SpawnDrop(i * dropStagger);
                    dropsDone = Mathf.Max(dropsDone, reached);
                    float fromBlue = blueFill.fillAmount, fromRed = redFill.fillAmount;
                    float toBlue = turn.Blue, toRed = turn.Red;
                    yield return UiTween.Run(seconds, t => SetFills(Mathf.Lerp(fromBlue, toBlue, t), Mathf.Lerp(fromRed, toRed, t)),
                        UiTween.EaseOutCubic);
                }
            }

            // 3) 엔딩 → 4) 안내
            yield return Ending(night != null ? night.Grade : OutcomeGrade.Success);
        }

        IEnumerator Ending(OutcomeGrade grade)
        {
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess:
                    yield return Crossfade(SkinKeys.CombatWin, Color.white);
                    yield return PopBanner("대성공!", true);
                    break;
                case OutcomeGrade.Success:
                    yield return Crossfade(SkinKeys.CombatStandoff, Color.white);
                    StartCoroutine(PopBanner("성공", true));
                    yield return UiTween.Run(dawnSeconds, t => artFront.color = Color.Lerp(Color.white, DawnTint, t));
                    break;
                default:
                    yield return Crossfade(SkinKeys.CombatLose, Color.white);
                    StartCoroutine(RedFlash());
                    yield return PopBanner("실패…", false);
                    break;
            }
            yield return new WaitForSecondsRealtime(0.3f);
            main = null;
            ShowPrompt();
        }

        // 크로스페이드: 뒤 그림을 위에 올려 0.3초 동안 드러낸 뒤 앞 그림으로 확정한다.
        IEnumerator Crossfade(string key, Color tint)
        {
            if (artBack == null) yield break;
            var skin = artBack.GetComponent<SkinImage>();
            skin.SetKey(key);
            artBack.color = new Color(tint.r, tint.g, tint.b, 0f);
            artBack.transform.parent.gameObject.SetActive(true);
            yield return UiTween.Run(fadeSeconds, t => artBack.color = new Color(tint.r, tint.g, tint.b, t));
            SetFront(key, tint);
            HideBack();
        }

        // 결과 어둠의 목표 알파: 로딩 화면 Dim과 같은 값.
        const float ResultDimAlpha = 0.8f;

        void SetResultDim(float alpha)
        {
            if (resultDim == null) return;
            resultDim.gameObject.SetActive(true);
            resultDim.color = new Color(0f, 0f, 0f, alpha);
        }

        void SetBannerArt(bool win)
        {
            if (bannerArt != null) bannerArt.SetKey(win ? SkinKeys.CombatResultWin : SkinKeys.CombatResultLose);
        }

        IEnumerator PopBanner(string label, bool win)
        {
            bannerText.text = label;
            SetBannerArt(win);
            SetResultDim(0f);
            bannerGroup.alpha = 0f;
            banner.localScale = Vector3.one * 0.4f;
            banner.gameObject.SetActive(true);
            yield return UiTween.Run(0.4f, t =>
            {
                float scale = Mathf.Lerp(0.4f, 1f, UiTween.EaseOutBack(t));
                banner.localScale = new Vector3(scale, scale, 1f);
                bannerGroup.alpha = Mathf.Clamp01(t * 3f);
                SetResultDim(ResultDimAlpha * Mathf.Clamp01(t * 2f)); // 배너가 뜨는 같은 0.4초 안에 어두워진다.
            });
        }

        IEnumerator Shake()
        {
            yield return UiTween.Run(shakeSeconds, t =>
            {
                float fall = 1f - t;
                SetShake(new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * (shakeAmount * fall));
            });
            SetShake(Vector2.zero);
        }

        IEnumerator PotionFlash()
        {
            yield return UiTween.Run(0.3f, t => blueFill.color = Color.Lerp(PotionTint, Color.white, t));
        }

        IEnumerator RedFlash()
        {
            yield return UiTween.Run(0.45f, t => SetFlash(0.5f * (1f - t)));
            SetFlash(0f);
        }

        IEnumerator Blink()
        {
            float time = 0f;
            while (true)
            {
                time += Time.unscaledDeltaTime;
                var color = promptText.color;
                color.a = 0.7f + 0.3f * Mathf.Cos(time * 4.5f);
                promptText.color = color;
                yield return null;
            }
        }

        void ShowPrompt()
        {
            if (skipButton != null) skipButton.gameObject.SetActive(false);
            if (promptRoot != null && promptText != null)
            {
                promptRoot.SetActive(true);
                StartCoroutine(Blink());
            }
            if (tapButton != null) tapButton.gameObject.SetActive(true);
        }

        // ── 작은 도우미 ─────────────────────────────────────────

        void SetFront(string key, Color tint)
        {
            frontKey = key;
            artFront.GetComponent<SkinImage>().SetKey(key);
            artFront.color = tint;
            if (backdrop != null)
            {
                backdrop.SetKey(key);
                backdrop.GetComponent<Image>().color = BackdropColor;
            }
        }

        void HideBack()
        {
            if (artBack != null) artBack.transform.parent.gameObject.SetActive(false);
        }

        void SetFills(float blue, float red)
        {
            if (blueFill != null) blueFill.fillAmount = blue;
            if (redFill != null) redFill.fillAmount = red;
        }

        void SetFlash(float alpha)
        {
            if (flash == null) return;
            var color = flash.color;
            color.a = alpha;
            flash.color = color;
        }

        void SetShake(Vector2 offset)
        {
            if (shaker != null) shaker.anchoredPosition = offset;
        }

        // ── 아이템 드롭(연출 전용) ──────────────────────────────

        void SpawnDrop(float delay)
        {
            if (dropLayer == null || dropTemplate == null) return;
            var go = Instantiate(dropTemplate.gameObject, dropLayer);
            go.SetActive(false); // 대기 중에 구름 한가운데 멈춰 보이지 않게, 날아갈 때 켠다.
            var skin = go.GetComponent<SkinImage>();
            var pool = ShopCatalog.TradeMaterials;
            if (skin != null) skin.SetKey(SkinKeys.Icon(pool[Random.Range(0, pool.Count)]));
            drops.Add(go);
            dropsSpawnedTotal++;
            StartCoroutine(DropRoutine(go, (RectTransform)go.transform, delay));
        }

        // 전투 구름 중심을 드롭 층의 anchoredPosition(가운데 앵커 기준)으로 바꾼다.
        // 그림은 CoverImage로 기기마다 다르게 잘리므로, 고정 좌표가 아니라 그림 위의 지점으로 잡아야 구름을 따라간다.
        Vector2 CloudOrigin()
        {
            var art = artFront != null ? artFront.rectTransform : null;
            if (art == null) return Vector2.zero;
            Vector3 world = art.TransformPoint(Rect.NormalizedToPoint(art.rect, cloudUv));
            return (Vector2)dropLayer.InverseTransformPoint(world) - dropLayer.rect.center;
        }

        // 구름 중심 타원 안 무작위 지점에서 포물선으로 튀어 나간다(중력 적용).
        // 무대 아래나 양옆 밖으로 나가면 끝난다. 무대(Band)의 RectMask2D가 가장자리를 잘라 준다.
        IEnumerator DropRoutine(GameObject go, RectTransform rect, float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            var area = dropLayer.rect;
            float w = area.width, h = area.height;

            Vector2 jitter = Random.insideUnitCircle;
            Vector2 origin = CloudOrigin() + new Vector2(jitter.x * cloudRadius.x, jitter.y * cloudRadius.y) * w;
            float g = dropGravity * h;
            float peak = Random.Range(dropPeakRange.x, dropPeakRange.y) * h;
            float vy = Mathf.Sqrt(2f * g * peak);
            float vx = Random.Range(dropSideSpeedRange.x, dropSideSpeedRange.y) * w * (Random.value < 0.5f ? -1f : 1f);
            float spin = Random.Range(-dropSpinMax, dropSpinMax);

            float margin = Mathf.Max(rect.rect.width, rect.rect.height);
            float bottom = -h * 0.5f - margin, side = w * 0.5f + margin;

            rect.anchoredPosition = origin;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.zero;
            go.SetActive(true);

            float t = 0f;
            while (t < 5f) // 안전장치: 설정값이 이상해도 영원히 남지 않게.
            {
                t += Time.unscaledDeltaTime;
                var pos = origin + new Vector2(vx * t, vy * t - 0.5f * g * t * t);
                rect.anchoredPosition = pos;
                rect.localRotation = Quaternion.Euler(0f, 0f, spin * t);
                float pop = dropPopSeconds > 0f ? Mathf.Clamp01(t / dropPopSeconds) : 1f;
                rect.localScale = Vector3.one * UiTween.EaseOutBack(pop);
                if (pos.y < bottom || Mathf.Abs(pos.x) > side) break;
                yield return null;
            }
            drops.Remove(go);
            Destroy(go);
        }

        void ClearDrops()
        {
            foreach (var go in drops)
                if (go != null) Destroy(go);
            drops.Clear();
        }

        // ── 끝내기 ──────────────────────────────────────────────

        /// <summary>[건너뛰기]: 연출을 멈추고 엔딩의 마지막 모습과 안내로 점프한다.</summary>
        public void Skip()
        {
            if (main == null) return; // 이미 안내가 떴거나 연출이 없다.
            var grade = night != null ? night.Grade : OutcomeGrade.Success;
            StopAnimation();
            ShowEndingFinal(grade);
            SetFills(finalBlue, finalRed);
        }

        // 엔딩의 마지막 상태를 한 번에 놓고 안내를 띄운다.
        void ShowEndingFinal(OutcomeGrade grade)
        {
            HideBack();
            SetFlash(0f);
            SetShake(Vector2.zero);
            blueFill.color = Color.white;
            string label;
            SetBannerArt(grade == OutcomeGrade.GreatSuccess || grade == OutcomeGrade.Success);
            SetResultDim(ResultDimAlpha);
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess:
                    SetFront(SkinKeys.CombatWin, Color.white);
                    label = "대성공!";
                    break;
                case OutcomeGrade.Success:
                    SetFront(SkinKeys.CombatStandoff, DawnTint);
                    label = "성공";
                    break;
                default:
                    SetFront(SkinKeys.CombatLose, Color.white);
                    label = "실패…";
                    break;
            }
            bannerText.text = label;
            bannerGroup.alpha = 1f;
            banner.localScale = Vector3.one;
            banner.gameObject.SetActive(true);
            ShowPrompt();
        }

        void OnTap()
        {
            // 다른 이유로 단계가 바뀌었으면(디버그 재생 등) 아무것도 하지 않는다. Continue가 마지막 문장이다.
            if (session == null || session.Phase != GamePhase.Night) return;
            tapButton.interactable = false;
            session.Continue();
        }

        void StopAnimation()
        {
            main = null;
            StopAllCoroutines(); // 걸어 둔 트윈(흔들림·번쩍임·깜빡임·드롭)도 함께 멈춘다.
            ClearDrops();
            if (tapButton != null) tapButton.interactable = true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>검증용: 세션을 건드리지 않고 지정한 등급의 엔딩 부분만 다시 재생한다(화면이 꺼져 있으면 켠다).</summary>
        public void DebugPlayEnding(OutcomeGrade grade)
        {
            gameObject.SetActive(true);
            Wire();
            StopAnimation();
            session = null; // 터치해도 세션에 아무 일도 없다.
            if (dayText != null) dayText.text = "DAY " + (night != null ? night.Day : 1);
            ResetVisuals();
            SetFront(SkinKeys.CombatFight, Color.white);
            SetFills(0.6f, 0.35f);
            if (skipButton != null) skipButton.gameObject.SetActive(false);
            main = StartCoroutine(Ending(grade));
        }
#endif
    }
}
