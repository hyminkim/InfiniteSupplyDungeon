using System;
using InfiniteSupplyDungeon.Presentation.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 되돌릴 수 없는 결정(매입·가공·영업 개시) 앞에 띄우는 모달 확인 창. 씬에 하나만 두고 <see cref="Instance"/>로 부른다.
    /// 이 컴포넌트가 붙은 루트는 항상 켜져 있고(Awake에서 Instance 등록), 실제 모달 오브젝트(<c>modal</c>)만 켜고 끈다.
    /// 바깥 어두운 막(dim)이 레이캐스트를 막아 뒤쪽 UI가 눌리지 않는다(막을 눌러도 닫히지 않는다). 취소는 기본으로 아무 일도 하지 않고 닫고, 선택지 모드에서는 onCancelAction을 부른다.
    /// </summary>
    public sealed class ConfirmPopup : MonoBehaviour
    {
        [SerializeField] GameObject modal;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text bodyText;
        [SerializeField] ScrollRect bodyScroll;
        [SerializeField] Button confirmButton;
        [SerializeField] TMP_Text confirmLabel;
        [SerializeField] Button cancelButton;
        [SerializeField] TMP_Text cancelLabel;

        const string DefaultCancelText = "취소";

        Action onConfirm;
        Action onCancel;
        string confirmSfx = SoundKeys.SfxClick;
        bool wired;

        public static ConfirmPopup Instance { get; private set; }

        public bool IsOpen => modal != null && modal.activeSelf;

        public Button ConfirmButton => confirmButton;
        public Button CancelButton => cancelButton;
        public string Body => bodyText != null ? bodyText.text : "";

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
            if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirm);
            if (cancelButton != null) cancelButton.onClick.AddListener(OnCancel);
        }

        /// <summary>
        /// 창을 연다. 확인을 누르면 먼저 닫고 <paramref name="onConfirmAction"/>을 부른다.
        /// 확인 버튼의 소리는 이 창이 직접 낸다: 기본은 클릭음, <paramref name="confirmSound"/>가 null이면 무음
        /// (호출자가 결과에 맞는 소리를 직접 내는 경우 — 영업 개시).
        /// </summary>
        public void Show(string title, string body, Action onConfirmAction, string confirmText = "확인", bool showCancel = true,
            string confirmSound = SoundKeys.SfxClick, string cancelText = null, Action onCancelAction = null)
        {
            Wire();
            onConfirm = onConfirmAction;
            onCancel = onCancelAction;
            if (cancelLabel != null) cancelLabel.text = string.IsNullOrEmpty(cancelText) ? DefaultCancelText : cancelText;
            confirmSfx = confirmSound;
            if (titleText != null) titleText.text = title;
            if (bodyText != null) bodyText.text = body;
            if (confirmLabel != null) confirmLabel.text = confirmText;
            if (cancelButton != null) cancelButton.gameObject.SetActive(showCancel);
            if (modal != null) modal.SetActive(true);
            if (bodyScroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)bodyScroll.content);
                bodyScroll.verticalNormalizedPosition = 1f;
            }
        }

        public void Close()
        {
            onConfirm = null;
            onCancel = null;
            if (modal != null) modal.SetActive(false);
        }

        // 취소(두 번째 선택지): 먼저 닫고 onCancelAction을 부른다. 바깥 막(dim)은 눌러도 닫히지 않으므로, 두 버튼 모두 콜백을 가진 창은 반드시 둘 중 하나를 골라야 한다.
        void OnCancel()
        {
            var action = onCancel; // 취소 버튼 소리는 빌더가 붙인 UiSoundHook이 낸다.
            Close();
            action?.Invoke();
        }

        void OnConfirm()
        {
            var action = onConfirm;
            if (confirmSfx != null) AudioManager.Sfx(confirmSfx);
            Close();
            action?.Invoke();
        }
    }
}
