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
    /// 타이틀 화면. 레이어 배경(<c>title_bg_back/fore</c>) 위에 로고가 놓이고, 안내 글자가 깜빡이며, 화면을 터치하면 검게 페이드한 뒤 로딩 씬으로 넘어간다.
    /// 철인 모드 단일 슬롯 저장: 저장 파일이 있을 때만 "저장된 게임 불러오기" 버튼이 켜지고(누르면 이어하기를 요청하고 로딩으로 간다),
    /// 저장이 있는 채로 화면을 터치하면 "새로 시작하면 저장이 지워진다"는 확인 팝업이 먼저 뜬다. 저장이 없으면 바로 새 게임이다.
    /// 이어하기 여부는 <see cref="SaveSlot.ContinueRequested"/>로 게임 씬에 넘긴다. "크레딧" 버튼은 크레딧 씬을 연다.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        [SerializeField] TMP_Text promptText;
        [SerializeField] Button tapButton;
        [SerializeField] Button creditsButton;
        [SerializeField] Button loadButton;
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
            while (true)
            {
                var color = promptText.color;
                color.a = 0.6f + 0.4f * Mathf.Cos(Time.unscaledTime * 4f);
                promptText.color = color;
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

        // 저장이 없으면 불러오기 버튼을 끈다(버튼의 기본 비활성 색조로 흐려진다).
        void SetupSave()
        {
            if (loadButton != null)
            {
                loadButton.interactable = SaveExists();
                loadButton.onClick.AddListener(OnLoad);
            }
            if (newGameConfirm != null) newGameConfirm.onClick.AddListener(OnNewGameConfirm);
            if (newGameCancel != null) newGameCancel.onClick.AddListener(OnNewGameCancel);
            if (newGamePanel != null) newGamePanel.SetActive(false);
        }

        bool Blocked => (consentPanel != null && consentPanel.activeSelf) || (newGamePanel != null && newGamePanel.activeSelf);

        void OnTap()
        {
            if (Blocked) return;
            if (tapped) return;
            if (newGamePanel != null && SaveExists())
            {
                newGamePanel.SetActive(true);
                return;
            }
            Go(false);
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
