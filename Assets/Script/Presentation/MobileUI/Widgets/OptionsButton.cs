using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// [옵션] 버튼. 누르면 <see cref="OptionsPopup"/>을 연다. 튜토리얼 진행 중에는 숨는다(<see cref="HelpButton"/>과 같은 이유·방식:
    /// CanvasGroup으로만 숨긴다).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class OptionsButton : MonoBehaviour
    {
        Button button;
        CanvasGroup group;

        void Awake()
        {
            button = GetComponent<Button>();
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            button.onClick.AddListener(OnClick);
            Apply();
        }

        void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(OnClick);
        }

        void LateUpdate() => Apply();

        void Apply()
        {
            bool visible = !TutorialDirector.Running;
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }

        static void OnClick() => OptionsPopup.Instance?.Show();
    }
}
