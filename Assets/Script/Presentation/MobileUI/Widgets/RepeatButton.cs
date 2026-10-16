using InfiniteSupplyDungeon.Presentation.Audio;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 누르고 있으면 반복해서 불리는 버튼(±용). 누르는 즉시 <see cref="onRepeat"/>를 한 번 올리고,
    /// 0.4초 뒤부터 0.12초 간격으로 반복하다가 점점 빨라져 0.03초 간격에 이른다. 손을 떼거나 버튼 밖으로 나가거나 꺼지면 멈춘다.
    /// 같은 오브젝트의 <see cref="Button"/>은 시각 효과(눌림 색)와 interactable 판정에만 쓴다 — onClick에는 아무것도 걸지 않는다.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class RepeatButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        const float FirstDelay = 0.4f;
        const float StartInterval = 0.12f;
        const float MinInterval = 0.03f;
        const float Acceleration = 0.85f; // 한 번 반복할 때마다 간격에 곱한다.

        /// <summary>눌렀을 때 한 번, 그 뒤 반복마다 올라간다. 검증 코드는 <c>onRepeat.Invoke()</c>로 한 번 누른 것과 같게 만들 수 있다.</summary>
        public UnityEvent onRepeat = new UnityEvent();

        Button button;
        bool held;
        float timer;
        float interval;

        Button Btn => button != null ? button : (button = GetComponent<Button>());

        public bool IsInteractable => Btn != null && Btn.IsInteractable();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (!IsInteractable) return;
            held = true;
            timer = FirstDelay;
            interval = StartInterval;
            Step();
        }

        public void OnPointerUp(PointerEventData eventData) => Stop();

        public void OnPointerExit(PointerEventData eventData) => Stop();

        void OnDisable() => Stop();

        void Stop() => held = false;

        // 한 번 반복할 때마다 틱 소리를 낸다(연속 반복은 0.05초 이상 간격으로 솎는다).
        void Step()
        {
            AudioManager.SfxThrottled(SoundKeys.SfxTick, UiSoundHook.SliderTickInterval);
            onRepeat.Invoke();
        }

        void Update()
        {
            if (!held) return;
            if (!IsInteractable)
            {
                Stop();
                return;
            }

            timer -= Time.unscaledDeltaTime;
            while (held && timer <= 0f)
            {
                Step();
                timer += interval;
                interval = Mathf.Max(MinInterval, interval * Acceleration);
            }
        }
    }
}
