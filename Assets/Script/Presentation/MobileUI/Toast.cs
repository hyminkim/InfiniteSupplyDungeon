using TMPro;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 패널 아래쪽에 잠깐 떴다 사라지는 짧은 메시지. <see cref="Show"/>는 정적이라 어디서든 부를 수 있다.
    /// 2초 유지 후 0.4초 동안 페이드 아웃한다. 화면이 꺼져 있으면(인스턴스 없음) 아무 일도 하지 않는다.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class Toast : MonoBehaviour
    {
        [SerializeField] TMP_Text label;
        [SerializeField] float holdSeconds = 2f;
        [SerializeField] float fadeSeconds = 0.4f;

        static Toast instance;
        CanvasGroup group;
        float timer;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        void OnEnable() => instance = this;

        void OnDisable()
        {
            if (instance == this) instance = null;
        }

        public static void Show(string message)
        {
            if (instance == null || string.IsNullOrEmpty(message)) return;
            instance.Display(message);
        }

        void Display(string message)
        {
            if (label != null) label.text = message;
            timer = holdSeconds + fadeSeconds;
            group.alpha = 1f;
        }

        void Update()
        {
            if (timer <= 0f) return;
            timer -= Time.unscaledDeltaTime;
            group.alpha = timer <= 0f ? 0f : Mathf.Clamp01(timer / fadeSeconds);
        }
    }
}
