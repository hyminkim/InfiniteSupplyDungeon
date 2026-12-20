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
    /// 밤 전투 화면(Night 단계). 해 질 녘 대치 → 턴별 줄다리기(게이지·흔들림, 크리티컬 턴엔 컷인) → 등급별 엔딩 → "터치하여 계속" 순으로 연출한다.
    /// 크리티컬은 연출 전용이다: <see cref="CombatCritPlan"/>이 턴별 감소량만 다시 나누고 전체 감소량·마지막 값·등급은 그대로 둔다.
    /// 전투는 시각으로만 보여 준다: 게이지에 숫자·퍼센트를 두지 않는다. 습격 여부도 여기서 밝히지 않는다(다음 날 아침 결과).
    /// 연출은 Night에 들어올 때 한 번 시작하고(<see cref="Begin"/>), 마지막의 터치가 <c>session.Continue()</c>를 부른다.
    /// 그림은 앞(artFront)·뒤(artBack) 두 장으로 크로스페이드한다.
    /// 그 위에 <see cref="BattleStage"/>(진형 캐릭터·구름)를 얹는다: 전투 중엔 캐릭터가 뛰고, 결과가 나오면 이긴 쪽이 돌진하고 진 쪽이 도망간 뒤 배너가 뜬다.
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

        [Header("모험가 보급률 카드(UX-018)")]
        [SerializeField] RectTransform supplyCard;
        [SerializeField] CanvasGroup supplyCardGroup;
        [SerializeField] AdventurerSupplyCard supplyCardView;

        [Header("던전 공략 연출(UX-018): 배너 어둠 위에 그리는 대량 분출 층")]
        [SerializeField] RectTransform celebrationLayer;
        [SerializeField] int clearDropCount = 40;
        [SerializeField] float clearDropSeconds = 3f;

        [Header("버튼")]
        [SerializeField] Button skipButton;
        [SerializeField] Button tapButton;

        [Header("다음 던전 소개(UX-020): 던전을 공략한 밤의 결과 화면을 터치하면 한 번 더 뜬다")]
        [SerializeField] GameObject introRoot;
        [SerializeField] TMP_Text introTitle;
        [SerializeField] TMP_Text introLine;
        [SerializeField] Button introButton;
        [Tooltip("오른쪽 위 [?]. 늘 보인다.")]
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

        [Header("크리티컬 컷인(연출 전용, 결과는 그대로). 컷인 UI는 처음 쓸 때 무대 위에 만든다.")]
        [Tooltip("컷인이 미끄러져 들어오는 시간(초)")]
        [SerializeField] float cutinInSeconds = 0.25f;
        [Tooltip("컷인이 화면에 머무는 시간(초)")]
        [SerializeField] float cutinHoldSeconds = 1.1f;
        [Tooltip("컷인이 빠져나가는 시간(초)")]
        [SerializeField] float cutinOutSeconds = 0.25f;
        [Tooltip("컷인이 끝나고 다음 컷인까지 최소 간격(초)")]
        [SerializeField] float cutinGapSeconds = 0.8f;
        [Tooltip("컷인 띠 위아래 흰 보더 두께(띠 높이 비율)")]
        [SerializeField] float cutinBorderRatio = 0.07f;
        [Tooltip("컷인 띠 높이(무대 높이 비율)")]
        [SerializeField] float cutinStripRatio = 0.5f;
        [Tooltip("크리티컬 턴 게이지가 줄어드는 시간(초)")]
        [SerializeField] float critHitSeconds = 0.6f;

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
        bool clearedNight; // 지금 연출 중인 밤이 던전을 공략한 밤인가(배너 '던전 공략!' + 대량 분출)
        AdventurerSupplyView supplyShown;
        Coroutine main;
        string frontKey = SkinKeys.CombatMain;
        float finalBlue = 1f;
        float finalRed = 1f;
        readonly List<GameObject> drops = new List<GameObject>();
        int dropsSpawnedTotal;
        CombatCritPlan critPlan;
        RectTransform cutinRoot;
        RectTransform cutinBand;   // 띠 + 위아래 보더. 열고 닫는 스케일 단위다.
        RectTransform cutinStrip;  // 배경색 + 그림을 자르는 마스크
        Image cutinStripImage;
        Image cutinArt;
        Image cutinBorderTop;
        Image cutinBorderBottom;
        bool cutinBusy;
        BattleStage stage;
        float lastCutinEnd = float.NegativeInfinity;
        int cutinsShownTotal;

        /// <summary>진형 캐릭터·구름 무대(검증용).</summary>
        public BattleStage Stage => stage;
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
        /// <summary>보급률 카드가 보이는지(검증용).</summary>
        public bool IsSupplyCardShowing => supplyCard != null && supplyCard.gameObject.activeSelf;
        public string BannerLabel => banner != null && banner.gameObject.activeSelf ? bannerText.text : "";
        public string FrontKey => frontKey;
        /// <summary>화면에 남아 있는 드롭 수(검증용).</summary>
        public int ActiveDropCount => drops.Count;
        /// <summary>이번 밤 연출에서 만든 드롭 누적 수(검증용).</summary>
        public int DropsSpawnedTotal => dropsSpawnedTotal;
        /// <summary>이번 밤의 크리티컬 배치와 보여 줄 게이지 값(검증용).</summary>
        public CombatCritPlan CritPlan => critPlan;
        /// <summary>컷인이 화면에 떠 있는지(검증용).</summary>
        public bool IsCutinShowing => cutinRoot != null && cutinRoot.gameObject.activeSelf;
        /// <summary>이번 밤 연출에서 띄운 컷인 누적 수(검증용).</summary>
        public int CutinsShownTotal => cutinsShownTotal;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (skipButton != null) skipButton.onClick.AddListener(Skip);
            if (tapButton != null) tapButton.onClick.AddListener(OnTap);
            if (introButton != null) introButton.onClick.AddListener(OnIntroTap);
            if (helpButton != null) helpButton.VisibleWhen = () => true; // UI-039: [?]는 전투 중에도 늘 보인다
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
            clearedNight = night != null && night.Cleared;
            supplyShown = night != null ? night.Supply : null;
            if (dayText != null) dayText.text = "DAY " + (night != null ? night.Day : s.Day);
            ComputeFinals();
            // 같은 밤이면 같은 배치가 나오도록 날짜로 시드를 정한다. 시뮬레이션 난수와는 무관하다.
            // 게이지는 컷인 중에도 멈추지 않으므로, 컷인(+간격)이 끝나기 전에 다음 크리티컬 턴이 오지 않게 턴 간격을 잡는다.
            critPlan = night != null
                ? CombatCritPlan.Build(night.StartBlue, night.Turns, night.Day * 7919 + 17, CritTurnGap(night.Turns.Count), night.StartRed)
                : CombatCritPlan.Plain(null);
            cutinsShownTotal = 0;
            lastCutinEnd = float.NegativeInfinity;
            ResetVisuals();
            int id = ++beginId;
            if (BeforeStart != null && BeforeStart(() => { if (id == beginId && isActiveAndEnabled) StartRun(); }))
            {
                // 보류: 게이지가 보이는 첫 모습으로 멈춰 둔다(안내 중에 게이지가 비어 보이지 않게).
                SetFills(night != null ? night.StartBlue : 1f, night != null ? night.StartRed : 1f);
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
            EnsureStage();
            stage?.ResetStage(night != null ? night.Day * 7919 + 3 : 1);
            SetFront(SkinKeys.CombatMain, DuskTint);
            HideBack();
            SetFills(0f, 0f);
            ClearDrops();
            if (blueFill != null) blueFill.color = Color.white;
            if (redFill != null) redFill.color = Color.white;
            if (banner != null) banner.gameObject.SetActive(false);
            if (resultDim != null) resultDim.gameObject.SetActive(false);
            if (supplyCard != null) supplyCard.gameObject.SetActive(false);
            if (bannerText != null) bannerText.color = UiColors.Bright;
            if (promptRoot != null) promptRoot.SetActive(false);
            if (tapButton != null) tapButton.gameObject.SetActive(false);
            if (introRoot != null) introRoot.SetActive(false);
            SetFlash(0f);
            SetShake(Vector2.zero);
            HideCutin();
        }

        float RoundSeconds(int turnCount) => Mathf.Clamp(roundsTotalSeconds / Mathf.Max(1, turnCount), roundMin, roundMax);

        // 컷인 한 번(들어옴·머무름·나감) + 다음 컷인까지 간격이 몇 턴에 걸치는지.
        int CritTurnGap(int turnCount)
        {
            float span = cutinInSeconds + cutinHoldSeconds + cutinOutSeconds + cutinGapSeconds;
            return Mathf.Max(CombatCritPlan.MinTurnGap, Mathf.CeilToInt(span / RoundSeconds(turnCount)));
        }

        // 턴 기록 마지막 값으로 게이지의 최종 높이를 구한다(건너뛰기용). 턴이 없으면 파랑·빨강 모두 시작값(빨강은 밤이 오기 전 던전 체력).
        void ComputeFinals()
        {
            finalBlue = night != null ? night.StartBlue : 1f;
            finalRed = night != null ? night.StartRed : 1f;
            if (night == null || night.Turns.Count == 0) return;
            var last = night.Turns[night.Turns.Count - 1];
            finalBlue = last.Blue;
            finalRed = last.Red;
        }

        // ── 연출 ────────────────────────────────────────────────

        IEnumerator Run()
        {
            // 1) 해 질 녘 → 밤: 대치 그림의 색이 따뜻한 노을빛에서 흰색으로, 파랑은 0에서 시작 기력까지, 빨강은 0에서 남은 던전 체력까지.
            float startBlue = night != null ? night.StartBlue : 1f;
            float startRed = night != null ? night.StartRed : 1f;
            yield return UiTween.Run(duskSeconds, t =>
            {
                artFront.color = Color.Lerp(DuskTint, Color.white, t);
                SetFills(t * startBlue, t * startRed);
            }, UiTween.EaseOutCubic);

            // 2) 격돌: 턴마다 두 게이지가 줄다리기(파랑 = 기력, 빨강 = 남은 던전). 진행도 5%마다 산출물이 튀어 나간다(한 턴 최대 3개).
            if (night != null && night.Turns.Count > 0)
            {
                yield return Crossfade(SkinKeys.CombatMain, Color.white);
                float seconds = RoundSeconds(night.Turns.Count);
                int dropsDone = 0;
                // 게이지는 크리티컬 재배분 값(critPlan)을 따른다. 마지막 턴 값과 등급은 턴 기록 그대로다.
                for (int index = 0; index < night.Turns.Count; index++)
                {
                    var turn = night.Turns[index];
                    var crit = critPlan != null && index < critPlan.Count ? critPlan.Crits[index] : CombatCrit.None;
                    float toBlue = critPlan != null && index < critPlan.Count ? critPlan.Blue[index] : turn.Blue;
                    float toRed = critPlan != null && index < critPlan.Count ? critPlan.Red[index] : turn.Red;
                    bool isCrit = crit != CombatCrit.None;

                    if (isCrit) StartCoroutine(PlayCutin(crit)); // 게이지는 멈추지 않고 컷인과 함께 진행한다.

                    StartCoroutine(Shake(isCrit ? 2.5f : 1f));
                    if (isCrit) StartCoroutine(CritFlash(crit));
                    if (turn.PotionUsed) StartCoroutine(PotionFlash());
                    int reached = Mathf.Min(20, Mathf.FloorToInt(turn.Advance * 20f + 1e-4f)); // 산출물은 이 밤의 진격률(Advance)을 따른다 — 빨강은 던전 체력이라 밤마다 시작이 다르다.
                    int count = Mathf.Min(isCrit ? 5 : 3, reached - dropsDone);
                    for (int i = 0; i < count; i++) SpawnDrop(i * dropStagger);
                    dropsDone = Mathf.Max(dropsDone, reached);
                    float fromBlue = blueFill.fillAmount, fromRed = redFill.fillAmount;
                    yield return UiTween.Run(isCrit ? Mathf.Max(seconds, critHitSeconds) : seconds,
                        t => SetFills(Mathf.Lerp(fromBlue, toBlue, t), Mathf.Lerp(fromRed, toRed, t)), UiTween.EaseOutCubic);
                }
            }

            // 3) 엔딩 → 4) 안내. 마지막 컷인이 아직 떠 있으면 끝난 뒤에 결과를 띄운다(게이지는 이미 다 움직였다).
            while (cutinBusy) yield return null;
            yield return Ending(night != null ? night.Grade : OutcomeGrade.Success, clearedNight);
        }

        // 던전을 공략한 밤(등급과 무관)은 '던전 공략!'(금색) + 대량 분출, 아니면 등급별 배너. 어느 쪽이든 배너 → 보급률 카드 → 안내 순이다.
        IEnumerator Ending(OutcomeGrade grade, bool cleared)
        {
            // 배너 전에 승자 돌진·패자 도주를 먼저 보여 준다.
            bool alliesWin = cleared || grade != OutcomeGrade.Fail;
            if (stage != null) yield return stage.PlayOutcome(alliesWin);
            if (cleared)
            {
                StartCoroutine(ClearDropShower());
                yield return PopBanner(ClearedLabel, true);
            }
            else
            {
                switch (grade)
                {
                    case OutcomeGrade.GreatSuccess:
                        // 결과가 나와도 기본 그림(CombatMain)은 그대로 둔다.
                        yield return PopBanner("대성공!", true);
                        break;
                    case OutcomeGrade.Success:
                        StartCoroutine(PopBanner("성공", true));
                        yield return UiTween.Run(dawnSeconds, t => artFront.color = Color.Lerp(Color.white, DawnTint, t));
                        break;
                    default:
                        StartCoroutine(RedFlash());
                        yield return PopBanner("실패…", false);
                        break;
                }
            }
            yield return PopSupplyCard();
            yield return new WaitForSecondsRealtime(0.3f);
            main = null;
            ShowPrompt();
        }

        const string ClearedLabel = "던전 공략!";

        // 배너 아래 보급률 카드: 살짝 올라오며 나타난다.
        IEnumerator PopSupplyCard()
        {
            if (supplyCard == null) yield break;
            if (supplyCardView != null) supplyCardView.SetData(supplyShown ?? AdventurerSupplyView.Uniform(1f));
            supplyCardGroup.alpha = 0f;
            supplyCard.gameObject.SetActive(true);
            var rest = supplyCard.anchoredPosition;
            yield return UiTween.Run(0.3f, t =>
            {
                supplyCardGroup.alpha = t;
                supplyCard.anchoredPosition = rest + new Vector2(0f, Mathf.Lerp(-40f, 0f, UiTween.EaseOutCubic(t)));
            });
            supplyCard.anchoredPosition = rest;
            supplyCardGroup.alpha = 1f;
        }

        // 던전 공략: 수십 개의 산출물을 몇 초에 걸쳐 쏟아 낸다(연출 전용 — 개수·품목은 실제 생산량과 무관, 수량 문구 없음).
        IEnumerator ClearDropShower()
        {
            var layer = celebrationLayer != null ? celebrationLayer : dropLayer;
            for (int i = 0; i < clearDropCount; i++)
            {
                SpawnDrop(0f, layer, 1.7f);
                yield return new WaitForSecondsRealtime(clearDropSeconds / Mathf.Max(1, clearDropCount));
            }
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
            bannerText.color = label == ClearedLabel ? UiColors.Gold : UiColors.Bright;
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

        IEnumerator Shake(float strength = 1f)
        {
            yield return UiTween.Run(shakeSeconds * Mathf.Max(1f, strength * 0.8f), t =>
            {
                float fall = 1f - t;
                SetShake(new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * (shakeAmount * strength * fall));
            });
            SetShake(Vector2.zero);
        }

        // 크리티컬로 깎인 쪽 게이지를 잠깐 하얗게 번쩍인다.
        IEnumerator CritFlash(CombatCrit crit)
        {
            var fill = crit == CombatCrit.Monster ? blueFill : redFill;
            if (fill == null) yield break;
            yield return UiTween.Run(0.45f, t => fill.color = Color.Lerp(new Color(1f, 0.45f, 0.4f, 1f), Color.white, t));
            fill.color = Color.white;
        }

        // ── 크리티컬 컷인 ───────────────────────────────────────

        // 모험가 크리티컬 = 왼쪽에서 모험가(Cutin_01), 몬스터 크리티컬 = 오른쪽에서 몬스터(Cutin_02).
        // 들어옴 → 머무름(천천히 흐름) → 나감. 게이지와 따로 돈다. 크리티컬 턴 간격은 겹치지 않게 잡혀 있지만,
        // 그래도 앞 컷인이 떠 있거나 간격(cutinGapSeconds)이 덜 지났으면 이번 컷인은 건너뛴다(게이지 크리티컬은 그대로).
        IEnumerator PlayCutin(CombatCrit crit)
        {
            if (cutinBusy || Time.unscaledTime < lastCutinEnd + cutinGapSeconds) yield break;
            if (!EnsureCutin()) yield break;
            cutinBusy = true;

            bool adventurer = crit == CombatCrit.Adventurer;
            var provider = SkinProvider.Current;
            var sprite = provider != null ? provider.Get(adventurer ? SkinKeys.CutinAdventurer : SkinKeys.CutinMonster) : null;
            cutinArt.sprite = sprite;
            cutinArt.enabled = sprite != null;

            var stage = (RectTransform)cutinRoot.parent;
            float w = stage.rect.width, h = stage.rect.height;
            float stripH = h * cutinStripRatio;
            cutinBand.sizeDelta = new Vector2(0f, stripH);
            float border = Mathf.Max(12f, stripH * cutinBorderRatio);
            SetBorder(cutinBorderTop, border, provider);
            SetBorder(cutinBorderBottom, border, provider);
            float artH = stripH * 1.35f;
            float aspect = sprite != null && sprite.rect.height > 0f ? sprite.rect.width / sprite.rect.height : 1.33f;
            float artW = artH * aspect;
            cutinArt.rectTransform.sizeDelta = new Vector2(artW, artH);

            float side = adventurer ? -1f : 1f; // 들어오는 쪽
            float enterX = side * (w + artW) * 0.5f;
            float holdFrom = side * w * 0.06f;
            float holdTo = -side * w * 0.02f;
            float exitX = -side * (w + artW) * 0.5f;

            cutinStripImage.color = adventurer ? new Color(0.08f, 0.16f, 0.4f, 0.82f) : new Color(0.4f, 0.06f, 0.06f, 0.82f);

            cutinsShownTotal++;
            cutinRoot.gameObject.SetActive(true);
            SetCutinArtX(enterX);
            cutinBand.localScale = new Vector3(1f, 0f, 1f);

            yield return UiTween.Run(cutinInSeconds, t =>
            {
                cutinBand.localScale = new Vector3(1f, Mathf.Clamp01(t * 1.6f), 1f);
                SetCutinArtX(Mathf.Lerp(enterX, holdFrom, UiTween.EaseOutCubic(t)));
            });
            yield return UiTween.Run(cutinHoldSeconds, t => SetCutinArtX(Mathf.Lerp(holdFrom, holdTo, t)));
            yield return UiTween.Run(cutinOutSeconds, t =>
            {
                SetCutinArtX(Mathf.Lerp(holdTo, exitX, t * t));
                cutinBand.localScale = new Vector3(1f, 1f - Mathf.Clamp01((t - 0.4f) / 0.6f), 1f);
            });
            HideCutin();
            lastCutinEnd = Time.unscaledTime;
        }

        // 보더: 흰 거친 질감 스프라이트(ui_cutin_border)를 가로로 타일링한다. 한 장 높이 = 보더 두께.
        static void SetBorder(Image image, float thickness, SkinProvider provider)
        {
            if (image == null) return;
            var rect = image.rectTransform;
            rect.sizeDelta = new Vector2(0f, thickness);
            var sprite = provider != null ? provider.Get(SkinKeys.CutinBorder) : null;
            image.sprite = sprite;
            if (sprite != null && sprite.rect.height > 0f)
            {
                image.type = Image.Type.Tiled;
                // 타일 크기 = 스프라이트 px / (스프라이트 PPU / 캔버스 기준 PPU × 배수). 한 장 높이가 두께와 같도록 배수를 잡는다.
                var canvas = image.canvas;
                float reference = canvas != null ? canvas.referencePixelsPerUnit : 100f;
                image.pixelsPerUnitMultiplier = sprite.rect.height * reference / (sprite.pixelsPerUnit * thickness);
                image.color = Color.white;
            }
            else
            {
                image.type = Image.Type.Simple; // 스프라이트가 없으면 흰 띠로 대신한다.
                image.color = new Color(0.95f, 0.93f, 0.89f, 1f);
            }
        }

        void SetCutinArtX(float x)
        {
            if (cutinArt != null) cutinArt.rectTransform.anchoredPosition = new Vector2(x, 0f);
        }

        void HideCutin()
        {
            cutinBusy = false;
            if (cutinRoot != null) cutinRoot.gameObject.SetActive(false);
        }

        // 컷인 UI를 무대(Band: 흔들림 래퍼의 부모, RectMask2D로 잘린다) 맨 위에 만든다. 씬을 다시 빌드하지 않아도 된다.
        // 구조: Cutin(전체) → CutinBand(가운데 띠, 스케일로 열고 닫음) → Strip(배경색·마스크 → Art) · BorderTop · BorderBottom.
        // 진형 무대를 그림(LayerA/B) 위, 드롭 아래에 만든다.
        void EnsureStage()
        {
            if (stage != null || shaker == null) return;
            int index = dropLayer != null && dropLayer.parent == shaker ? dropLayer.GetSiblingIndex() : shaker.childCount;
            stage = BattleStage.Create(shaker, artFront, index);
        }

        bool EnsureCutin()
        {
            if (cutinRoot != null) return true;
            var stage = shaker != null ? shaker.parent as RectTransform : transform as RectTransform;
            if (stage == null) return false;

            cutinRoot = NewUiRect("Cutin", stage);
            cutinRoot.anchorMin = Vector2.zero;
            cutinRoot.anchorMax = Vector2.one;
            cutinRoot.offsetMin = cutinRoot.offsetMax = Vector2.zero;
            cutinRoot.SetAsLastSibling();

            cutinBand = NewUiRect("CutinBand", cutinRoot);
            cutinBand.anchorMin = new Vector2(0f, 0.5f);
            cutinBand.anchorMax = new Vector2(1f, 0.5f);
            cutinBand.pivot = new Vector2(0.5f, 0.5f);
            cutinBand.anchoredPosition = Vector2.zero;

            cutinStrip = NewUiRect("Strip", cutinBand);
            cutinStrip.anchorMin = Vector2.zero;
            cutinStrip.anchorMax = Vector2.one;
            cutinStrip.offsetMin = cutinStrip.offsetMax = Vector2.zero;
            cutinStripImage = cutinStrip.gameObject.AddComponent<Image>();
            cutinStripImage.raycastTarget = false;
            cutinStrip.gameObject.AddComponent<RectMask2D>(); // 그림을 띠 안으로 잘라 컷인처럼 보이게 한다.

            var art = NewUiRect("Art", cutinStrip);
            art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
            art.pivot = new Vector2(0.5f, 0.5f);
            cutinArt = art.gameObject.AddComponent<Image>();
            cutinArt.preserveAspect = true;
            cutinArt.raycastTarget = false;

            cutinBorderTop = NewBorder("BorderTop", cutinBand, 1f);
            cutinBorderBottom = NewBorder("BorderBottom", cutinBand, 0f);
            cutinBorderBottom.rectTransform.localScale = new Vector3(1f, -1f, 1f); // 아래 보더는 뒤집어 거친 쪽이 바깥을 보게 한다.

            cutinRoot.gameObject.SetActive(false);
            return true;
        }

        // 띠 가장자리(edgeY: 1 = 위, 0 = 아래)에 걸친 가로 보더. 두께는 PlayCutin이 정한다.
        static Image NewBorder(string name, RectTransform band, float edgeY)
        {
            var rect = NewUiRect(name, band);
            rect.anchorMin = new Vector2(0f, edgeY);
            rect.anchorMax = new Vector2(1f, edgeY);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        static RectTransform NewUiRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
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

        void SpawnDrop(float delay, RectTransform layer = null, float peakScale = 1f)
        {
            layer = layer != null ? layer : dropLayer;
            if (layer == null || dropTemplate == null) return;
            var go = Instantiate(dropTemplate.gameObject, layer);
            go.SetActive(false); // 대기 중에 구름 한가운데 멈춰 보이지 않게, 날아갈 때 켠다.
            var skin = go.GetComponent<SkinImage>();
            var pool = ShopCatalog.TradeMaterials;
            if (skin != null) skin.SetKey(SkinKeys.Icon(pool[Random.Range(0, pool.Count)]));
            drops.Add(go);
            dropsSpawnedTotal++;
            StartCoroutine(DropRoutine(go, (RectTransform)go.transform, delay, layer, peakScale));
        }

        // 전투 구름 중심을 드롭 층의 anchoredPosition(가운데 앵커 기준)으로 바꾼다.
        // 그림은 CoverImage로 기기마다 다르게 잘리므로, 고정 좌표가 아니라 그림 위의 지점으로 잡아야 구름을 따라간다.
        Vector2 CloudOrigin(RectTransform layer)
        {
            var art = artFront != null ? artFront.rectTransform : null;
            if (art == null) return Vector2.zero;
            Vector3 world = art.TransformPoint(Rect.NormalizedToPoint(art.rect, cloudUv));
            return (Vector2)layer.InverseTransformPoint(world) - layer.rect.center;
        }

        // 구름 중심 타원 안 무작위 지점에서 포물선으로 튀어 나간다(중력 적용).
        // 무대 아래나 양옆 밖으로 나가면 끝난다. 무대(Band)의 RectMask2D가 가장자리를 잘라 준다.
        IEnumerator DropRoutine(GameObject go, RectTransform rect, float delay, RectTransform layer, float peakScale)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            var area = layer.rect;
            float w = area.width, h = area.height;

            Vector2 jitter = Random.insideUnitCircle;
            Vector2 origin = CloudOrigin(layer) + new Vector2(jitter.x * cloudRadius.x, jitter.y * cloudRadius.y) * w;
            float g = dropGravity * h;
            float peak = Random.Range(dropPeakRange.x, dropPeakRange.y) * h * peakScale;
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
            ShowEndingFinal(grade, clearedNight);
            SetFills(finalBlue, finalRed);
        }

        // 엔딩의 마지막 상태를 한 번에 놓고 안내를 띄운다.
        void ShowEndingFinal(OutcomeGrade grade, bool cleared)
        {
            stage?.ShowOutcomeFinal(cleared || grade != OutcomeGrade.Fail);
            HideBack();
            SetFlash(0f);
            SetShake(Vector2.zero);
            blueFill.color = Color.white;
            if (redFill != null) redFill.color = Color.white;
            string label;
            SetBannerArt(cleared || grade == OutcomeGrade.GreatSuccess || grade == OutcomeGrade.Success);
            SetResultDim(ResultDimAlpha);
            switch (cleared ? OutcomeGrade.GreatSuccess : grade)
            {
                case OutcomeGrade.GreatSuccess:
                    SetFront(SkinKeys.CombatMain, Color.white);
                    label = cleared ? ClearedLabel : "대성공!";
                    break;
                case OutcomeGrade.Success:
                    SetFront(SkinKeys.CombatMain, DawnTint);
                    label = "성공";
                    break;
                default:
                    SetFront(SkinKeys.CombatMain, Color.white);
                    label = "실패…";
                    break;
            }
            bannerText.text = label;
            bannerText.color = cleared ? UiColors.Gold : UiColors.Bright;
            bannerGroup.alpha = 1f;
            banner.localScale = Vector3.one;
            banner.gameObject.SetActive(true);
            if (supplyCard != null)
            {
                if (supplyCardView != null) supplyCardView.SetData(supplyShown ?? AdventurerSupplyView.Uniform(1f));
                supplyCardGroup.alpha = 1f;
                supplyCard.gameObject.SetActive(true);
            }
            ShowPrompt();
        }

        /// <summary>다음 던전 소개 카드가 떠 있는지.</summary>
        public bool IsIntroShowing => introRoot != null && introRoot.activeSelf;
        public string IntroTitle => introTitle != null ? introTitle.text : "";
        public string IntroLine => introLine != null ? introLine.text : "";

        void OnTap()
        {
            // 다른 이유로 단계가 바뀌었으면 아무것도 하지 않는다. 세션이 없으면(디버그 재생) 소개 카드만 보여 준다.
            if (session != null && session.Phase != GamePhase.Night) return;
            if (clearedNight && introRoot != null && !introRoot.activeSelf)
            {
                ShowIntro();
                return;
            }
            Proceed();
        }

        void OnIntroTap() => Proceed();

        // 공략한 밤: 결과 화면 터치 → 다음 던전 소개 카드 → 터치 → 아침. 그 밖의 밤은 결과 화면 터치 한 번으로 아침.
        void Proceed()
        {
            if (introRoot != null) introRoot.SetActive(false);
            if (session == null || session.Phase != GamePhase.Night) return;
            if (tapButton != null) tapButton.interactable = false;
            session.Continue();
        }

        void ShowIntro()
        {
            int next = (night != null ? night.DungeonNumber : 1) + 1;
            int deadline = session != null && session.Dungeon != null && session.Dungeon.DeadlineDays > 0 ? session.Dungeon.DeadlineDays : 7;
            if (introTitle != null) introTitle.text = MorningNotice.DungeonLabel(next);
            if (introLine != null) introLine.text = "폭주까지 " + deadline + "일";
            introRoot.SetActive(true);
        }

        void StopAnimation()
        {
            main = null;
            StopAllCoroutines(); // 걸어 둔 트윈(흔들림·번쩍임·깜빡임·드롭·컷인)도 함께 멈춘다.
            ClearDrops();
            HideCutin();
            if (redFill != null) redFill.color = Color.white;
            if (tapButton != null) tapButton.interactable = true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>검증용: 세션을 건드리지 않고 지정한 등급의 엔딩 부분만 다시 재생한다(화면이 꺼져 있으면 켠다).</summary>
        public void DebugPlayEnding(OutcomeGrade grade, bool cleared = false)
        {
            gameObject.SetActive(true);
            Wire();
            StopAnimation();
            session = null; // 터치해도 세션에 아무 일도 없다.
            if (dayText != null) dayText.text = "DAY " + (night != null ? night.Day : 1);
            ResetVisuals();
            SetFront(SkinKeys.CombatMain, Color.white);
            SetFills(0.6f, 0.35f);
            if (skipButton != null) skipButton.gameObject.SetActive(false);
            clearedNight = cleared;
            supplyShown = night != null ? night.Supply : AdventurerSupplyView.Uniform(0.6f); // 밤 기록이 없으면 가짜 보급률
            main = StartCoroutine(Ending(grade, cleared));
        }
#endif
    }
}
