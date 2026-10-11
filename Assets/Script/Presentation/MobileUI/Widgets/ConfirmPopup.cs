using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 되돌릴 수 없는 결정(매입·가공·영업 개시) 앞에 띄우는 모달 확인 창. 씬에 하나만 두고 <see cref="Instance"/>로 부른다.
    /// 이 컴포넌트가 붙은 루트는 항상 켜져 있고(Awake에서 Instance 등록), 실제 모달 오브젝트(<c>modal</c>)만 켜고 끈다.
    /// 바깥 어두운 막(dim)이 레이캐스트를 막아 뒤쪽 UI가 눌리지 않는다. 취소는 아무 일도 하지 않고 닫는다.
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

        Action onConfirm;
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
            if (cancelButton != null) cancelButton.onClick.AddListener(Close);
        }

        /// <summary>창을 연다. 확인을 누르면 먼저 닫고 <paramref name="onConfirmAction"/>을 부른다.</summary>
        public void Show(string title, string body, Action onConfirmAction, string confirmText = "확인", bool showCancel = true)
        {
            Wire();
            onConfirm = onConfirmAction;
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
            if (modal != null) modal.SetActive(false);
        }

        void OnConfirm()
        {
            var action = onConfirm;
            Close();
            action?.Invoke();
        }
    }
}
