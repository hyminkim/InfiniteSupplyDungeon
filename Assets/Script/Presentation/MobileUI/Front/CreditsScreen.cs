using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 크레딧 화면. 스크롤되는 글(<see cref="CreditsContent.Text"/>)과 돌아가기 버튼이 전부다.
    /// 돌아가기는 타이틀 씬을 다시 연다 — 배경음악은 AudioManager(DontDestroyOnLoad)가 이어서 틀고 있다.
    /// </summary>
    public sealed class CreditsScreen : MonoBehaviour
    {
        [SerializeField] TMP_Text bodyText;
        [SerializeField] ScrollRect scroll;
        [SerializeField] Button backButton;
        [Tooltip("타이틀과 같은 레이어 배경(뒤·앞).")]
        [SerializeField] LayeredIllustration layered;

        void Start()
        {
            if (layered != null) layered.TrySetKeys(new[] { SkinKeys.TitleBgBack, SkinKeys.TitleBgFore });
            if (bodyText != null) bodyText.text = CreditsContent.Text;
            if (backButton != null) backButton.onClick.AddListener(Back);
            if (scroll != null)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 1f;
            }
        }

        public void Back() => SceneManager.LoadScene(SceneNames.Title);
    }
}
