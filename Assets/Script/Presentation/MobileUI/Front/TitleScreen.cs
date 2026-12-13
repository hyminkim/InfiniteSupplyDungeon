using System.Collections;
using System.IO;
using InfiniteSupplyDungeon.Presentation.Audio;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 타이틀 화면. 레이어 배경(<c>title_bg_back/fore</c>) 위에 로고가 놓인다.
    /// 철인 모드 단일 슬롯 저장(UX-021): 저장이 없으면 "화면을 터치하여 시작하세요" 안내가 깜빡이고 화면을 터치하면 검게 페이드한 뒤 로딩 씬으로 넘어간다(새 게임).
    /// 저장이 있으면 안내를 숨기고 빈 곳 터치는 무시하며, [이어하기](맨 위)와 [새 게임](그 아래) 버튼만 시작시킨다.
    /// [새 게임]은 "새로 시작하면 저장이 지워진다"는 확인 팝업을 먼저 띄운다.
    /// 이어하기 여부는 <see cref="SaveSlot.ContinueRequested"/>로 게임 씬에 넘긴다. "크레딧" 버튼은 크레딧 씬을 연다.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        [SerializeField] TMP_Text promptText;
        [SerializeField] Button tapButton;
        [SerializeField] Button creditsButton;
        [Tooltip("[이어하기] — 저장이 있을 때만 보인다.")]
        [SerializeField] Button loadButton;
        [Tooltip("[새 게임] — 저장이 있을 때만 보인다.")]
        [SerializeField] Button newGameButton;
        [Tooltip("안내 글자 판(저장이 있으면 숨긴다).")]
        [SerializeField] GameObject promptRoot;
        [SerializeField] Image fade;
        [Tooltip("레이어 배경(뒤·앞). 스킨에 레이어 스프라이트가 없으면 검은 바탕만 보인다.")]
        [SerializeField] LayeredIllustration layered;

        [Header("플레이 기록 동의(첫 실행에만 보인다)")]
        [SerializeField] GameObject consentPanel;
        [SerializeField] Button consentAgree;
        [SerializeField] Button consentDecline;

        [Header("새 게임 확인(저장이 있을 때 터치하면 뜬다)")]
        [SerializeField] GameObject newGamePanel;
        [SerializeField] Button newGameConfirm;
        [SerializeField] Button newGameCancel;

        bool tapped;

        void Start()
        {
            if (layered != null) layered.TrySetKeys(new[] { SkinKeys.TitleBgBack, SkinKeys.TitleBgFore });
            tapButton.onClick.AddListener(OnTap);
            if (creditsButton != null) creditsButton.onClick.AddListener(OnCredits);
            SetupConsent();
            SetupSave();
            AudioManager.Bgm(SoundKeys.BgmTitle); // 로딩 씬까지 끊기지 않고 이어진다(같은 곡이면 아무 일도 하지 않는다).
            StartCoroutine(Blink());
        }

        IEnumerator Blink()
        {
            var group = promptText.GetComponentInParent<CanvasGroup>();
            while (true)
            {
                float alpha = 0.65f + 0.35f * Mathf.Cos(Time.unscaledTime * 2.2f); // 천천히 깜빡임(주기 약 2.9초)
                if (group != null) group.alpha = alpha;
                else
                {
                    var color = promptText.color;
                    color.a = alpha;
                    promptText.color = color;
                }
                yield return null;
            }
        }

        // 응답이 없으면 동의 팝업을 띄운다. 팝업이 떠 있는 동안에는 화면 터치로 게임을 시작하지 않는다.
        void SetupConsent()
        {
            if (consentAgree != null) consentAgree.onClick.AddListener(() => AnswerConsent(PlayLogKeys.ConsentGranted));
            if (consentDecline != null) consentDecline.onClick.AddListener(() => AnswerConsent(PlayLogKeys.ConsentDenied));
            if (consentPanel == null) return;
            bool unknown = PlayerPrefs.GetInt(PlayLogKeys.Consent, PlayLogKeys.ConsentUnknown) == PlayLogKeys.ConsentUnknown;
            consentPanel.SetActive(unknown);
        }

        void AnswerConsent(int answer)
        {
            PlayerPrefs.SetInt(PlayLogKeys.Consent, answer);
            PlayerPrefs.Save();
            if (consentPanel != null) consentPanel.SetActive(false);
        }

        static bool SaveExists() => File.Exists(Path.Combine(Application.persistentDataPath, SaveSlot.FileName));

        bool hasSave;

        // 저장이 있으면 [이어하기]·[새 게임]을 보이고 안내를 숨긴다. 없으면 두 버튼을 숨기고 안내를 보인다(화면 터치 = 새 게임).
        void SetupSave()
        {
            hasSave = SaveExists();
            if (loadButton != null)
            {
                loadButton.gameObject.SetActive(hasSave);
                loadButton.onClick.AddListener(OnLoad);
            }
            if (newGameButton != null)
            {
                newGameButton.gameObject.SetActive(hasSave);
                newGameButton.onClick.AddListener(OnNewGame);
            }
            if (promptRoot != null) promptRoot.SetActive(!hasSave);
            if (newGameConfirm != null) newGameConfirm.onClick.AddListener(OnNewGameConfirm);
            if (newGameCancel != null) newGameCancel.onClick.AddListener(OnNewGameCancel);
            if (newGamePanel != null) newGamePanel.SetActive(false);
        }

        bool Blocked => (consentPanel != null && consentPanel.activeSelf) || (newGamePanel != null && newGamePanel.activeSelf);

        // 저장이 없을 때만 화면 아무 데나 터치하면 새 게임이다. 저장이 있으면 빈 곳 터치는 무시한다.
        void OnTap()
        {
            if (Blocked) return;
            if (tapped) return;
            if (hasSave) return;
            Go(false);
        }

        void OnNewGame()
        {
            if (Blocked) return;
            if (tapped) return;
            if (newGamePanel != null) newGamePanel.SetActive(true);
            else Go(false);
        }

        void OnLoad()
        {
            if (Blocked) return;
            if (tapped) return;
            Go(true);
        }

        void OnNewGameConfirm()
        {
            if (newGamePanel != null) newGamePanel.SetActive(false);
            if (tapped) return;
            Go(false);
        }

        void OnNewGameCancel()
        {
            if (newGamePanel != null) newGamePanel.SetActive(false);
        }

        void Go(bool continueGame)
        {
            tapped = true;
            SaveSlot.ContinueRequested = continueGame;
            tapButton.interactable = false;
            if (loadButton != null) loadButton.interactable = false;
            if (newGameButton != null) newGameButton.interactable = false;
            StartCoroutine(GoToLoading());
        }

        void OnCredits()
        {
            if (Blocked) return;
            if (tapped) return;
            SceneManager.LoadScene(SceneNames.Credits);
        }

        IEnumerator GoToLoading()
        {
            fade.raycastTarget = true;
            yield return UiTween.Run(0.3f, t =>
            {
                var color = fade.color;
                color.a = t;
                fade.color = color;
            });
            SceneManager.LoadScene(SceneNames.Loading);
        }
    }
}
