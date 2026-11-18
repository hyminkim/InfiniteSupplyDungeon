using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 도움말 모달. ConfirmPopup과 별개라 확인 창(소문 팝업) 위에도 겹쳐 뜬다. 씬에 하나, <see cref="Instance"/>로 부른다.
    /// 루트는 항상 켜져 있고 모달 오브젝트만 켜고 끈다. [확인]으로만 닫힌다(바깥 막은 뒤쪽 UI를 막는다).
    /// </summary>
    public sealed class HelpPopup : MonoBehaviour
    {
        [SerializeField] GameObject modal;
        [Tooltip("모달 틀. 본문 길이에 맞춰 높이를 줄이고 늘린다(없으면 고정).")]
        [SerializeField] RectTransform frame;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text bodyText;
        [SerializeField] ScrollRect bodyScroll;
        [SerializeField] Button confirmButton;

        // 빌더의 BodyScroll 위·아래 여백(110 / 190)과 같아야 한다.
        const float FrameChrome = 110f + 190f;
        const float MinBodyHeight = 100f;
        const float MaxBodyHeight = 400f;

        bool wired;

        public static HelpPopup Instance { get; private set; }

        public bool IsOpen => modal != null && modal.activeSelf;
        public string Body => bodyText != null ? bodyText.text : "";
        public string Title => titleText != null ? titleText.text : "";
        public RectTransform Frame => frame;
        public Button ConfirmButton => confirmButton;

        void Awake()
        {
            Instance = this;
            Wire();
            if (modal != null) modal.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (confirmButton != null) confirmButton.onClick.AddListener(Hide);
        }

        public void Show(string title, string body)
        {
            Wire();
            if (titleText != null) titleText.text = title;
            if (bodyText != null) bodyText.text = body;
            if (modal != null) modal.SetActive(true);
            FitFrame();
            if (bodyScroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)bodyScroll.content);
                bodyScroll.verticalNormalizedPosition = 1f;
            }
        }

        public void Hide()
        {
            if (modal != null) modal.SetActive(false);
        }

        void FitFrame()
        {
            if (frame == null || bodyText == null) return;
            bodyText.ForceMeshUpdate();
            float body = Mathf.Clamp(bodyText.preferredHeight, MinBodyHeight, MaxBodyHeight);
            frame.sizeDelta = new Vector2(frame.sizeDelta.x, FrameChrome + body);
        }
    }
}
