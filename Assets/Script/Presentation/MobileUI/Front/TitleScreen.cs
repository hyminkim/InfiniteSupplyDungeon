using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 타이틀 화면. 안내 글자가 깜빡이고, 화면을 터치하면 검게 페이드한 뒤 로딩 씬으로 넘어간다.
    /// "저장된 게임 불러오기" 버튼은 여기서 다루지 않는다(저장 기능은 보류).
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        [SerializeField] TMP_Text promptText;
        [SerializeField] Button tapButton;
        [SerializeField] Image fade;

        bool tapped;

        void Start()
        {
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
