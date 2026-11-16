using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>배우의 움직임 방식. Blink = 평소엔 0번 프레임, 가끔 눈 깜빡임처럼 1..n-1 프레임을 갔다 온다. Loop = 모든 프레임을 계속 돈다.</summary>
    public enum LayerActorMode
    {
        Blink,
        Loop,
    }

    /// <summary>
    /// <see cref="LayerAnimator"/>가 돌리는 레이어 한 장의 사양. 탭이 <see cref="ShopTabView.IllustrationActors"/>로 넘긴다.
    /// poses[p]는 p번째 포즈의 프레임 스킨 키들이다(프레임이 1장이면 정지 포즈). 보일 포즈는 날짜로 정한다(<see cref="DailyPick"/>, <see cref="LayerAnimator.SetDay"/>).
    /// frameSeconds는 Loop 모드의 프레임별 시간(없거나 모자라면 0.15초).
    /// </summary>
    public sealed class LayerActor
    {
        public int layer;
        public string[][] poses;
        public LayerActorMode mode;
        public float[] frameSeconds;
    }

    /// <summary>
    /// <see cref="LayeredIllustration"/>와 같은 오브젝트에 붙어, 레이어의 스프라이트 키를 시간에 따라 바꾸는 프레임 애니메이션 구동기.
    /// <see cref="SetActors"/>로 사양을 받고, 키가 실제로 바뀔 때만 <see cref="LayeredIllustration.SetLayerKey"/>를 부른다. 시간은 Time.unscaledDeltaTime을 쓴다.
    /// Blink: 평소 0번 프레임을 보이다가 3~5초(무작위)마다 1..n-1을 거쳐 0으로 돌아온다(3프레임: 0,1,2,1,0 / 2프레임: 0,1,0), 단계당 0.08초.
    /// 프레임이 1장인 포즈는 깜빡이지 않는다. 포즈는 하루 동안 고정이고(탭을 오가도 같다) 날짜가 바뀌면 다시 뽑는다.
    /// </summary>
    [RequireComponent(typeof(LayeredIllustration))]
    public sealed class LayerAnimator : MonoBehaviour
    {
        const float BlinkStep = 0.08f;
        const float DefaultFrameSeconds = 0.15f;

        sealed class State
        {
            public LayerActor actor;
            public int pose;
            public int frame;       // 지금 보이는 프레임
            public int blinkStep;   // 0 = 쉬는 중, 1.. = 깜빡임 진행 단계
            public float timer;     // 다음 변화까지 남은 시간
            public string key;      // 지금 레이어에 넣은 키
        }

        LayeredIllustration layered;
        State[] states = new State[0];
        int day = 1;

        void Awake() => layered = GetComponent<LayeredIllustration>();

        /// <summary>
        /// 오늘 날짜를 정한다. 날짜가 바뀌고 배우가 있으면 포즈를 다시 뽑아 0번 프레임으로 보인다.
        /// 같은 날짜로 다시 불러도 아무 일도 없다.
        /// </summary>
        public void SetDay(int newDay)
        {
            if (newDay == day) return;
            day = newDay;
            for (int i = 0; i < states.Length; i++)
            {
                var s = states[i];
                if (s == null) continue;
                s.pose = PickPose(s.actor, i);
                s.blinkStep = 0;
                Show(s, 0);
                ResetTimer(s);
            }
        }

        /// <summary>배우 사양을 바꾼다. null이면 비운다. 각 배우의 포즈를 오늘 날짜로 뽑아 0번 프레임으로 맞춘다.</summary>
        public void SetActors(LayerActor[] actors)
        {
            if (layered == null) layered = GetComponent<LayeredIllustration>();
            if (actors == null) { states = new State[0]; return; }
            states = new State[actors.Length];
            for (int i = 0; i < actors.Length; i++)
            {
                var a = actors[i];
                if (a == null || a.poses == null || a.poses.Length == 0) continue;
                var s = new State { actor = a, pose = PickPose(a, i) };
                states[i] = s;
                Show(s, 0);
                ResetTimer(s);
            }
        }

        // 레이어 번호와 배우 순번을 salt로 써서 배우마다 따로 뽑는다.
        int PickPose(LayerActor a, int actorIndex) => DailyPick.Index(day, a.layer * 7919 + actorIndex, a.poses.Length);

        /// <summary>테스트·디버그용: 배우 하나가 지금 레이어에 보여 주는 키. 배우가 없으면 null.</summary>
        public string CurrentKey(int actorIndex) =>
            actorIndex >= 0 && actorIndex < states.Length && states[actorIndex] != null ? states[actorIndex].key : null;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var s in states)
            {
                if (s == null) continue;
                var frames = s.actor.poses[s.pose];
                if (frames == null || frames.Length < 2) continue; // 1프레임 포즈는 움직이지 않는다
                s.timer -= dt;
                while (s.timer <= 0f)
                {
                    if (s.actor.mode == LayerActorMode.Loop) StepLoop(s, frames.Length);
                    else StepBlink(s, frames.Length);
                }
            }
        }

        void StepLoop(State s, int count)
        {
            Show(s, (s.frame + 1) % count);
            s.timer += FrameTime(s.actor, s.frame);
        }

        void StepBlink(State s, int count)
        {
            if (s.blinkStep == 0)
            {
                // 쉬는 시간이 끝났다: 깜빡임 시작.
                s.blinkStep = 1;
            }
            else
            {
                s.blinkStep++;
            }
            // 단계 1..n-1 = 프레임 1..n-1, 그 뒤 단계는 n-2..0으로 내려온다. 총 2(n-1)단계.
            int total = 2 * (count - 1);
            if (s.blinkStep > total)
            {
                s.blinkStep = 0;
                Show(s, 0);
                ResetTimer(s);
                return;
            }
            int frame = s.blinkStep <= count - 1 ? s.blinkStep : total - s.blinkStep;
            Show(s, frame);
            s.timer += BlinkStep;
        }

        static float FrameTime(LayerActor a, int frame)
        {
            if (a.frameSeconds != null && frame >= 0 && frame < a.frameSeconds.Length && a.frameSeconds[frame] > 0f) return a.frameSeconds[frame];
            return DefaultFrameSeconds;
        }

        static void ResetTimer(State s)
        {
            if (s.actor.mode == LayerActorMode.Loop) s.timer = FrameTime(s.actor, s.frame);
            else s.timer = Random.Range(3f, 5f);
        }

        void Show(State s, int frame)
        {
            var frames = s.actor.poses[s.pose];
            if (frames == null || frames.Length == 0) return;
            s.frame = Mathf.Clamp(frame, 0, frames.Length - 1);
            string key = frames[s.frame];
            if (key == s.key) return; // 바뀔 때만 레이어를 다시 배치한다
            s.key = key;
            if (layered != null) layered.SetLayerKey(s.actor.layer, key);
        }
    }
}
