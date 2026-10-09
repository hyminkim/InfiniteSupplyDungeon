using System.Collections;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 밤 전투 화면(Night 단계). 해 질 녘 대치 → 라운드별 줄다리기(게이지·흔들림) → 등급별 엔딩 → "터치하여 계속" 순으로 연출한다.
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
        [SerializeField] GameObject promptRoot; // 어두운 받침 + 안내 글자. 켜고 끄는 단위다.
        [SerializeField] TMP_Text promptText;
        [SerializeField] Image flash;

        [Header("버튼")]
        [SerializeField] Button skipButton;
        [SerializeField] Button tapButton;

        [Header("연출 값")]
        [SerializeField] float duskSeconds = 1.5f;
        [SerializeField] float fadeSeconds = 0.3f;
        [SerializeField] float roundsTotalSeconds = 4.5f;
        [SerializeField] float roundMin = 0.25f;
        [SerializeField] float roundMax = 0.8f;
        [SerializeField] float shakeAmount = 8f;
        [SerializeField] float shakeSeconds = 0.15f;
        [SerializeField] float dawnSeconds = 1.5f;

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

        /// <summary>연출이 돌고 있는지(엔딩 포함, 안내가 뜨기 전까지). 검증 코드가 읽는다.</summary>
        public bool IsPlaying => main != null;
        /// <summary>"화면을 터치하여 계속"이 떠서 터치를 기다리는 중인지.</summary>
        public bool IsWaitingForTap => tapButton != null && tapButton.gameObject.activeSelf;
        public Button SkipButton => skipButton;
        public Button TapButton => tapButton;
        public float BlueFill => blueFill != null ? blueFill.fillAmount : 0f;
        public float RedFill => redFill != null ? redFill.fillAmount : 0f;
        public string BannerLabel => banner != null && banner.gameObject.activeSelf ? bannerText.text : "";
        public string FrontKey => frontKey;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (skipButton != null) skipButton.onClick.AddListener(Skip);
            if (tapButton != null) tapButton.onClick.AddListener(OnTap);
        }

        void OnDisable() => StopAnimation();

        // ── 진입 ────────────────────────────────────────────────

        /// <summary>Night 단계에 들어올 때 한 번. 연출을 처음부터 시작한다.</summary>
        public void Begin(GameSession s)
        {
            Wire();
            StopAnimation();
            session = s;
            night = s.Night;
            if (dayText != null) dayText.text = "DAY " + (night != null ? night.Day : s.Day);
            ComputeFinals();
            ResetVisuals();
            if (skipButton != null) skipButton.gameObject.SetActive(true);
            main = StartCoroutine(Run());
        }

        void ResetVisuals()
        {
            SetFront(SkinKeys.CombatStandoff, DuskTint);
            HideBack();
            SetFills(0f, 0f);
            if (blueFill != null) blueFill.color = Color.white;
            if (banner != null) banner.gameObject.SetActive(false);
            if (promptRoot != null) promptRoot.SetActive(false);
            if (tapButton != null) tapButton.gameObject.SetActive(false);
            SetFlash(0f);
            SetShake(Vector2.zero);
        }

        // 라운드 로그 마지막 값으로 게이지의 최종 높이를 구한다(건너뛰기용).
        void ComputeFinals()
        {
            finalBlue = finalRed = 1f;
            if (night == null || night.Rounds.Count == 0) return;
            GetMaxes(out float maxA, out float maxM);
            var last = night.Rounds[night.Rounds.Count - 1];
            finalBlue = Ratio(last.AdventurerHp, maxA);
            finalRed = Ratio(last.MonsterHp, maxM);
        }

        // 최대 HP = 1라운드 전의 값 = 첫 라운드 후 HP + 그 라운드에 입은 피해. 0이면 1로 막는다.
        void GetMaxes(out float maxAdventurer, out float maxMonster)
        {
            var first = night.Rounds[0];
            maxAdventurer = Mathf.Max(1, first.AdventurerHp + first.MonsterDamage);
            maxMonster = Mathf.Max(1, first.MonsterHp + first.AdventurerDamage);
        }

        static float Ratio(int hp, float max) => Mathf.Clamp01(hp / max);

        // ── 연출 ────────────────────────────────────────────────

        IEnumerator Run()
        {
            // 1) 해 질 녘 → 밤: 대치 그림의 색이 따뜻한 노을빛에서 흰색으로, 게이지는 0에서 가득.
            yield return UiTween.Run(duskSeconds, t =>
            {
                artFront.color = Color.Lerp(DuskTint, Color.white, t);
                SetFills(t, t);
            }, UiTween.EaseOutCubic);

            // 2) 격돌: 라운드마다 두 게이지가 줄다리기.
            if (night != null && night.Rounds.Count > 0)
            {
                yield return Crossfade(SkinKeys.CombatFight, Color.white);
                GetMaxes(out float maxA, out float maxM);
                float seconds = Mathf.Clamp(roundsTotalSeconds / night.Rounds.Count, roundMin, roundMax);
                foreach (var round in night.Rounds)
                {
                    StartCoroutine(Shake());
                    if (round.PotionUsed) StartCoroutine(PotionFlash());
                    float fromBlue = blueFill.fillAmount, fromRed = redFill.fillAmount;
                    float toBlue = Ratio(round.AdventurerHp, maxA), toRed = Ratio(round.MonsterHp, maxM);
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
                    yield return PopBanner("대성공!");
                    break;
                case OutcomeGrade.Success:
                    yield return Crossfade(SkinKeys.CombatStandoff, Color.white);
                    StartCoroutine(PopBanner("성공 — 날이 밝았다"));
                    yield return UiTween.Run(dawnSeconds, t => artFront.color = Color.Lerp(Color.white, DawnTint, t));
                    break;
                default:
                    yield return Crossfade(SkinKeys.CombatLose, Color.white);
                    StartCoroutine(RedFlash());
                    yield return PopBanner("실패…");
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

        IEnumerator PopBanner(string label)
        {
            bannerText.text = label;
            bannerGroup.alpha = 0f;
            banner.localScale = Vector3.one * 0.4f;
            banner.gameObject.SetActive(true);
            yield return UiTween.Run(0.4f, t =>
            {
                float scale = Mathf.Lerp(0.4f, 1f, UiTween.EaseOutBack(t));
                banner.localScale = new Vector3(scale, scale, 1f);
                bannerGroup.alpha = Mathf.Clamp01(t * 3f);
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
            switch (grade)
            {
                case OutcomeGrade.GreatSuccess:
                    SetFront(SkinKeys.CombatWin, Color.white);
                    label = "대성공!";
                    break;
                case OutcomeGrade.Success:
                    SetFront(SkinKeys.CombatStandoff, DawnTint);
                    label = "성공 — 날이 밝았다";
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
            StopAllCoroutines(); // 걸어 둔 트윈(흔들림·번쩍임·깜빡임)도 함께 멈춘다.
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
