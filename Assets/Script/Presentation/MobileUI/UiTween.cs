using System;
using System.Collections;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 코루틴 기반의 아주 작은 트윈 도우미(외부 패키지 없음). <c>yield return UiTween.Run(...)</c> 또는
    /// <c>StartCoroutine(UiTween.Run(...))</c>로 쓴다. 시간은 timeScale을 따르지 않는다(unscaled).
    /// </summary>
    public static class UiTween
    {
        /// <summary>0..1을 <paramref name="duration"/>초 동안 훑으며 <paramref name="step"/>에 알린다. 마지막에는 정확히 1을 한 번 준다.</summary>
        public static IEnumerator Run(float duration, Action<float> step, Func<float, float> ease = null)
        {
            if (duration <= 0f)
            {
                step(1f);
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                step(ease != null ? ease(t) : t);
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            step(1f);
        }

        /// <summary>부드럽게 나가 부드럽게 멈춘다.</summary>
        public static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

        /// <summary>살짝 넘쳤다 돌아오는 "팝" — 0에서 시작해 중간에 1.15쯤까지 갔다가 1에 닿는다.</summary>
        public static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
