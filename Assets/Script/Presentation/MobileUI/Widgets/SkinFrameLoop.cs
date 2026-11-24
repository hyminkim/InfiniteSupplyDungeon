using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 같은 오브젝트의 <see cref="SkinImage"/> 키를 프레임 목록대로 계속 돌리는 작은 반복 애니메이터(레이어 일러스트 밖의 위젯용).
    /// 프레임별 시간은 <c>frameSeconds</c>(없거나 모자라면 0.15초)이고, 시간은 unscaled라 일시정지와 무관하다.
    /// 켜질 때마다 0번 프레임부터 시작한다.
    /// </summary>
    [RequireComponent(typeof(SkinImage))]
    public sealed class SkinFrameLoop : MonoBehaviour
    {
        const float DefaultFrameSeconds = 0.15f;

        SkinImage image;
        string[] keys;
        float[] seconds;
        int frame;
        float timer;

        /// <summary>프레임 키와 프레임별 시간을 정한다(탭이 호출). 0번 프레임으로 되돌린다.</summary>
        public void Setup(string[] frameKeys, float[] frameSeconds)
        {
            keys = frameKeys;
            seconds = frameSeconds;
            Restart();
        }

        void OnEnable() => Restart();

        void Restart()
        {
            frame = 0;
            if (image == null) image = GetComponent<SkinImage>();
            if (keys == null || keys.Length == 0) return;
            image.SetKey(keys[0]);
            timer = TimeOf(0);
        }

        float TimeOf(int f) => seconds != null && f < seconds.Length && seconds[f] > 0f ? seconds[f] : DefaultFrameSeconds;

        void Update()
        {
            if (keys == null || keys.Length < 2) return;
            timer -= Time.unscaledDeltaTime;
            while (timer <= 0f)
            {
                frame = (frame + 1) % keys.Length;
                image.SetKey(keys[frame]);
                timer += TimeOf(frame);
            }
        }
    }
}
