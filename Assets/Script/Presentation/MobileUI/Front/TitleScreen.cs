using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 타이틀 화면. 레이어 배경(<c>title_bg_back/fore</c>) 위에 로고가 놓이고, 안내 글자가 깜빡이며, 화면을 터치하면 검게 페이드한 뒤 로딩 씬으로 넘어간다.
    /// "저장된 게임 불러오기" 버튼은 여기서 다루지 않는다(저장 기능은 보류).
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        [SerializeField] TMP_Text promptText;
        [SerializeField] Button tapButton;
        [SerializeField] Image fade;
        [Tooltip("레이어 배경(뒤·앞). 스킨에 레이어 스프라이트가 없으면 검은 바탕만 보인다.")]
        [SerializeField] LayeredIllustration layered;

        bool tapped;

        void Start()
        {
            if (layered != null) layered.TrySetKeys(new[] { SkinKeys.TitleBgBack, SkinKeys.TitleBgFore });
            tapButton.onClick.AddListener(OnTap);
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

        void OnTap()
        {
            if (tapped) return;
            tapped = true;
            tapButton.interactable = false;
            StartCoroutine(GoToLoading());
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
