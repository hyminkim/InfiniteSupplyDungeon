using InfiniteSupplyDungeon.Presentation.Audio;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 옵션 모달(갈색 팝업 틀). 배경음·효과음 음량 슬라이더(값은 PlayerPrefs에 남는다)와 [저장하고 종료], [닫기].
    /// 씬에 하나, <see cref="Instance"/>로 부른다. 루트는 항상 켜져 있고 모달 오브젝트만 켜고 끈다. 바깥 막은 뒤쪽 UI를 막는다.
    /// [저장하고 종료]는 옵션 창을 닫고 확인 창(<see cref="ConfirmPopup"/>)을 띄운 뒤, 확인하면 <see cref="SaveSlot.SaveNow"/>로 저장하고 끝낸다.
    /// 문구·단계 수·종료 방식은 인스펙터에서 바꾼다.
    /// </summary>
    public sealed class OptionsPopup : MonoBehaviour
    {
        public enum QuitMode
        {
            /// <summary>앱을 끈다(에디터에서는 플레이 모드를 멈춘다). iOS는 앱을 스스로 끌 수 없어 늘 타이틀로 간다.</summary>
            QuitApp,
            /// <summary>타이틀 화면으로 돌아간다(거기서 "저장된 게임 불러오기"로 이어 한다).</summary>
            ToTitle,
        }

        [SerializeField] GameObject modal;
        [SerializeField] TMP_Text titleText;
        [SerializeField] Slider bgmSlider;
        [SerializeField] TMP_Text bgmValueText;
        [SerializeField] Slider sfxSlider;
        [SerializeField] TMP_Text sfxValueText;
        [SerializeField] Button saveQuitButton;
        [SerializeField] Button closeButton;

        [Header("음량")]
        [Tooltip("슬라이더 단계 수. 20이면 5%씩 움직인다.")]
        [Min(1)] [SerializeField] int volumeSteps = 20;

        [Header("저장하고 타이틀로")]
        [Tooltip("끄면 [저장하고 종료] 버튼을 숨긴다.")]
        [SerializeField] bool showSaveQuit = true;
        [SerializeField] QuitMode quitMode = QuitMode.ToTitle;
        [SerializeField] string confirmTitle = "저장하고 타이틀로";
        [TextArea(2, 5)]
        [SerializeField] string confirmBody = "지금까지 진행한 내용을 저장하고 타이틀 화면으로 돌아갑니다.\n오늘 영업을 이미 열었다면 영업 직전 상태로 저장됩니다.";
        [SerializeField] string confirmButtonText = "타이틀로";
        [Tooltip("저장에 실패했을 때 띄우는 문구. 이때는 종료하지 않는다.")]
        [SerializeField] string saveFailedText = "저장하지 못했습니다. 잠시 후 다시 시도해 주세요.";

        bool wired;
        bool syncing;

        public static OptionsPopup Instance { get; private set; }

        public bool IsOpen => modal != null && modal.activeSelf;

        void Awake()
        {
            Instance = this;
            Wire();
            if (modal != null) modal.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Wire()
        {
            if (wired) return;
            wired = true;
            SetupSlider(bgmSlider, v => { AudioManager.BgmVolume = v; ShowPercent(bgmValueText, v); });
            SetupSlider(sfxSlider, v => { AudioManager.SfxVolume = v; ShowPercent(sfxValueText, v); });
            if (saveQuitButton != null) saveQuitButton.onClick.AddListener(OnSaveQuit);
            if (closeButton != null) closeButton.onClick.AddListener(Hide);
        }

        void SetupSlider(Slider slider, System.Action<float> apply)
        {
            if (slider == null) return;
            slider.minValue = 0;
            slider.maxValue = Mathf.Max(1, volumeSteps);
            slider.wholeNumbers = true;
            slider.onValueChanged.AddListener(step =>
            {
                if (syncing) return;
                apply(step / slider.maxValue);
            });
        }

        public void Show()
        {
            Wire();
            syncing = true;
            Sync(bgmSlider, bgmValueText, AudioManager.BgmVolume);
            Sync(sfxSlider, sfxValueText, AudioManager.SfxVolume);
            syncing = false;
            if (saveQuitButton != null) saveQuitButton.gameObject.SetActive(showSaveQuit && SaveSlot.SaveNow != null);
            if (modal != null) modal.SetActive(true);
        }

        public void Hide()
        {
            AudioManager.SaveVolumes();
            if (modal != null) modal.SetActive(false);
        }

        static void Sync(Slider slider, TMP_Text label, float volume)
        {
            if (slider != null) slider.value = Mathf.Round(volume * slider.maxValue);
            ShowPercent(label, volume);
        }

        static void ShowPercent(TMP_Text label, float volume)
        {
            if (label != null) label.text = Mathf.RoundToInt(volume * 100f) + "%";
        }

        void OnSaveQuit()
        {
            Hide();
            var confirm = ConfirmPopup.Instance;
            if (confirm == null) { SaveAndQuit(); return; }
            confirm.Show(confirmTitle, confirmBody, SaveAndQuit, confirmButtonText);
        }

        void SaveAndQuit()
        {
            var save = SaveSlot.SaveNow;
            if (save == null || !save())
            {
                ConfirmPopup.Instance?.Show(confirmTitle, saveFailedText, null, "확인", showCancel: false);
                return;
            }
            AudioManager.SaveVolumes();

            bool toTitle = quitMode == QuitMode.ToTitle || Application.platform == RuntimePlatform.IPhonePlayer;
            if (toTitle)
            {
                SceneManager.LoadScene(SceneNames.Title);
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
