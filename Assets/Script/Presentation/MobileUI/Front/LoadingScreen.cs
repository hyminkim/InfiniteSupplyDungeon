using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 로딩 화면. 점 아홉 개가 물결치는 동안 Game 씬을 뒤에서 불러 둔다.
    /// 최소 표시 시간(minSeconds)이 지나고 로드가 끝나면 Game 씬으로 넘어간다.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        [SerializeField] RectTransform[] dots;
        [SerializeField] float minSeconds = 1.5f;
        [Tooltip("레이어 배경(뒤·중·앞). 스킨에 레이어 스프라이트가 없으면 검은 바탕만 보인다.")]
        [SerializeField] LayeredIllustration layered;

        Image[] dotImages;

        void Start()
        {
            if (layered != null) layered.TrySetKeys(new[] { SkinKeys.LoadingBgBack, SkinKeys.LoadingBgMid, SkinKeys.LoadingBgFore });

            dotImages = new Image[dots.Length];
            for (int i = 0; i < dots.Length; i++) dotImages[i] = dots[i].GetComponent<Image>();

            StartCoroutine(Dots());
            StartCoroutine(LoadGame());
        }

        IEnumerator Dots()
        {
            while (true)
            {
                float time = Time.unscaledTime;
                for (int i = 0; i < dots.Length; i++)
                {
                    float s = Mathf.Max(0f, Mathf.Sin(time * 6f - i * 0.7f));
                    dots[i].localScale = Vector3.one * (0.55f + 0.85f * s);
                    var color = dotImages[i].color;
                    color.a = 0.35f + 0.65f * s;
                    dotImages[i].color = color;
                }
                yield return null;
            }
        }

        IEnumerator LoadGame()
        {
            var op = SceneManager.LoadSceneAsync(SceneNames.Game);
            op.allowSceneActivation = false;
            float elapsed = 0f;
            while (!(op.progress >= 0.9f && elapsed >= minSeconds))
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            op.allowSceneActivation = true;
        }
    }
}
