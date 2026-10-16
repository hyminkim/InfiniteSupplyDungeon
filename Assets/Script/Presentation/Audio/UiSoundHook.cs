using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.Audio
{
    /// <summary>눌렀을 때 낼 소리 종류. <see cref="None"/>은 이 버튼이 직접 소리를 책임질 때(확인 창의 확인 버튼 등).</summary>
    public enum UiSoundKind { Click, Switch, Tick, None }

    /// <summary>
    /// 같은 오브젝트의 Button(→ onClick에서 종류별 소리)이나 Slider(→ 사용자가 끌 때만 틱, 0.05초 이상 간격)에 소리를 붙인다.
    /// 슬라이더는 코드가 범위를 바꾸며 값이 붙잡혀 생기는 onValueChanged를 무시해야 하므로 눌려 있는 동안만 낸다.
    /// 빌더가 붙인다 — 씬이나 프리팹을 손으로 고치지 않는다.
    /// </summary>
    public sealed class UiSoundHook : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public const float SliderTickInterval = 0.05f;

        [SerializeField] UiSoundKind kind = UiSoundKind.Click;

        bool wired;
        bool dragging;

        public UiSoundKind Kind => kind;

        void Awake()
        {
            if (wired) return;
            wired = true;
            var button = GetComponent<Button>();
            if (button != null) button.onClick.AddListener(PlayButton);
            var slider = GetComponent<Slider>();
            if (slider != null) slider.onValueChanged.AddListener(_ => { if (dragging) AudioManager.SfxThrottled(SoundKeys.SfxTick, SliderTickInterval); });
        }

        void OnDisable() => dragging = false;

        public void OnPointerDown(PointerEventData eventData) => dragging = true;
        public void OnPointerUp(PointerEventData eventData) => dragging = false;

        void PlayButton()
        {
            switch (kind)
            {
                case UiSoundKind.Click: AudioManager.Sfx(SoundKeys.SfxClick); break;
                case UiSoundKind.Switch: AudioManager.Sfx(SoundKeys.SfxSwitch); break;
                case UiSoundKind.Tick: AudioManager.Sfx(SoundKeys.SfxTick); break;
            }
        }
    }
}
