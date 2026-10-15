using System.Collections;
using InfiniteSupplyDungeon.Domain;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 로딩 화면. 대장장이가 망치질하며 제품이 바뀌고, 점 아홉 개가 물결치는 동안 Game 씬을 뒤에서 불러 둔다.
    /// 최소 표시 시간(minSeconds)이 지나고 로드가 끝나면 Game 씬으로 넘어간다.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        [SerializeField] RectTransform smith;
        [SerializeField] SkinImage product;
        [SerializeField] RectTransform productRect;
        [SerializeField] RectTransform[] dots;
        [SerializeField] float minSeconds = 1.5f;
        [Tooltip("레이어 배경(뒤·중·앞). 스킨에 레이어 스프라이트가 없으면 검은 바탕만 보인다.")]
        [SerializeField] LayeredIllustration layered;

        static readonly ItemId[] Products = { ItemId.IronSword, ItemId.LeatherArmor, ItemId.Potion, ItemId.Rations };

        Vector2 smithBase;
        ItemId current;
        Image[] dotImages;

        void Start()
        {
            if (layered != null) layered.TrySetKeys(new[] { SkinKeys.LoadingBgBack, SkinKeys.LoadingBgMid, SkinKeys.LoadingBgFore });
            smithBase = smith.anchoredPosition;
            current = Products[Random.Range(0, Products.Length)];
            product.SetKey(SkinKeys.Icon(current));

            dotImages = new Image[dots.Length];
            for (int i = 0; i < dots.Length; i++) dotImages[i] = dots[i].GetComponent<Image>();

            StartCoroutine(Hammer());
            StartCoroutine(Dots());
            StartCoroutine(LoadGame());
        }

        IEnumerator Hammer()
        {
            int impacts = 0;
            while (true)
            {
                // 치켜들기
                yield return UiTween.Run(0.32f, t =>
                {
                    smith.anchoredPosition = new Vector2(smithBase.x, smithBase.y + 12f * t);
                    smith.localEulerAngles = new Vector3(0f, 0f, 4f * t);
                }, UiTween.EaseOutCubic);

                // 내려치기
                yield return UiTween.Run(0.07f, t =>
                {
                    smith.anchoredPosition = new Vector2(smithBase.x, smithBase.y + 12f * (1f - t));
                    smith.localEulerAngles = new Vector3(0f, 0f, 4f * (1f - t));
                });

                // 충격: 납작했다가 돌아온다.
                impacts++;
                if (impacts % 2 == 0) SwapProduct();
                yield return UiTween.Run(0.16f, t =>
                {
                    smith.localScale = new Vector3(Mathf.Lerp(1.06f, 1f, t), Mathf.Lerp(0.94f, 1f, t), 1f);
                });
            }
        }

        void SwapProduct()
        {
            ItemId next;
            do next = Products[Random.Range(0, Products.Length)];
            while (next == current);
            current = next;
            product.SetKey(SkinKeys.Icon(current));
            StartCoroutine(UiTween.Run(0.22f, t => productRect.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, t), UiTween.EaseOutBack));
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
