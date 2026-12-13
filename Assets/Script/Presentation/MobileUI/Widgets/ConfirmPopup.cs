using System;
using InfiniteSupplyDungeon.Presentation.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>확인 창 본문의 한 줄: 아이템 아이콘(스킨 키; 비면 아이콘 없음) + 글자(UI-029·030).</summary>
    public readonly struct ConfirmLine
    {
        public readonly string IconKey;
        public readonly string Text;
        public ConfirmLine(string iconKey, string text) { IconKey = iconKey; Text = text; }
    }

    /// <summary>
    /// 되돌릴 수 없는 결정(매입·가공·영업 개시) 앞에 띄우는 모달 확인 창. 씬에 하나만 두고 <see cref="Instance"/>로 부른다.
    /// 이 컴포넌트가 붙은 루트는 항상 켜져 있고(Awake에서 Instance 등록), 실제 모달 오브젝트(<c>modal</c>)만 켜고 끈다.
    /// 바깥 어두운 막(dim)이 레이캐스트를 막아 뒤쪽 UI가 눌리지 않는다(막을 눌러도 닫히지 않는다). 취소는 기본으로 아무 일도 하지 않고 닫고, 선택지 모드에서는 onCancelAction을 부른다.
    /// </summary>
    public sealed class ConfirmPopup : MonoBehaviour
    {
        [SerializeField] GameObject modal;
        [Tooltip("모달 틀. 본문 길이에 맞춰 높이를 줄이고 늘린다(없으면 고정).")]
        [SerializeField] RectTransform frame;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text bodyText;
        [Tooltip("본문 아래 아이콘 줄 목록의 부모(세로 배치)와 복제용 줄(꺼 둔다; 자식 Icon·Text).")]
        [SerializeField] RectTransform linesRoot;
        [SerializeField] RectTransform lineTemplate;
        [Tooltip("아이콘 줄 목록 아래 마무리 글(경고 등).")]
        [SerializeField] TMP_Text tailText;
        [SerializeField] ScrollRect bodyScroll;
        [SerializeField] Button confirmButton;
        [SerializeField] TMP_Text confirmLabel;
        [SerializeField] Button cancelButton;
        [SerializeField] TMP_Text cancelLabel;
        [Tooltip("틀 오른쪽 위 [?]. 기본 꺼짐 — SetHelp로 주제를 정하면 보인다.")]
        [SerializeField] HelpButton helpButton;

        const string DefaultCancelText = "취소";

        // 틀 높이 = 제목 영역 + 본문 + 버튼 영역. 본문은 [최소, 최대] 사이에서 내용에 맞춘다(넘치면 스크롤).
        // 빌더의 BodyScroll 위·아래 여백(110 / 190)과 같아야 한다.
        const float FrameChrome = 110f + 190f;
        const float MinBodyHeight = 100f;
        const float MaxBodyHeight = 560f; // 매입 품목이 많아도 마지막 줄("되돌릴 수 없습니다")이 잘리지 않게
        // 버튼 폭(빌더와 같다)과 둘 사이 간격. 한 쌍으로 가운데 정렬하는 데 쓴다.
        const float CancelWidth = 320f;
        const float ConfirmWidth = 380f;
        const float ButtonGap = 24f;

        Action onConfirm;
        Action onCancel;
        string confirmSfx = SoundKeys.SfxClick;
        bool wired;
        readonly List<RectTransform> linePool = new List<RectTransform>();

        public static ConfirmPopup Instance { get; private set; }

        public bool IsOpen => modal != null && modal.activeSelf;

        public RectTransform Frame => frame;
        public Button ConfirmButton => confirmButton;
        public Button CancelButton => cancelButton;
        public string Body => bodyText != null ? bodyText.text : "";
        public int LineCount { get { int n = 0; foreach (var l in linePool) if (l.gameObject.activeSelf) n++; return n; } }
        public string TailText => tailText != null && tailText.gameObject.activeSelf ? tailText.text : "";

        void Awake()
        {
            Instance = this;
            Wire();
            SetHelp(null);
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
            string confirmSound = SoundKeys.SfxClick, string cancelText = null, Action onCancelAction = null,
            IReadOnlyList<ConfirmLine> lines = null, string tail = null)
        {
            Wire();
            SetHelp(null);
            onConfirm = onConfirmAction;
            onCancel = onCancelAction;
            if (cancelLabel != null) cancelLabel.text = string.IsNullOrEmpty(cancelText) ? DefaultCancelText : cancelText;
            confirmSfx = confirmSound;
            if (titleText != null) titleText.text = title;
            if (bodyText != null)
            {
                bodyText.text = body ?? "";
                bodyText.gameObject.SetActive(!string.IsNullOrEmpty(body));
            }
            SetLines(lines);
            if (tailText != null)
            {
                tailText.text = tail ?? "";
                tailText.gameObject.SetActive(!string.IsNullOrEmpty(tail));
            }
            if (confirmLabel != null) confirmLabel.text = confirmText;
            if (cancelButton != null) cancelButton.gameObject.SetActive(showCancel);
            PlaceButtons(showCancel);
            if (modal != null) modal.SetActive(true);
            FitFrame();
            if (bodyScroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)bodyScroll.content);
                FitFrame();
                bodyScroll.verticalNormalizedPosition = 1f;
            }
        }

        /// <summary>이 창의 [?]를 켜고 주제를 정한다. null이면 숨긴다. <see cref="Show"/>마다 숨김으로 돌아가므로 Show 직후에 부른다.</summary>
        public void SetHelp(HelpTopic? topic)
        {
            if (helpButton == null) return;
            if (topic.HasValue)
            {
                var t = topic.Value;
                helpButton.Resolve = () => HelpText.For(t);
                helpButton.VisibleWhen = () => true;
            }
            else
            {
                helpButton.Resolve = null;
                helpButton.VisibleWhen = () => false;
            }
        }

        // 줄 목록을 채운다(풀링). 아이콘 키가 있으면 스킨에서 스프라이트를 가져온다.
        void SetLines(IReadOnlyList<ConfirmLine> lines)
        {
            int count = lines != null && lineTemplate != null && linesRoot != null ? lines.Count : 0;
            for (int i = 0; i < count; i++)
            {
                while (linePool.Count <= i)
                {
                    var row = Instantiate(lineTemplate, linesRoot);
                    row.name = "Line_" + linePool.Count;
                    linePool.Add(row);
                }
                var rect = linePool[i];
                rect.gameObject.SetActive(true);
                var icon = rect.Find("Icon");
                var text = rect.Find("Text").GetComponent<TMP_Text>();
                text.text = lines[i].Text;
                if (icon != null)
                {
                    bool hasIcon = !string.IsNullOrEmpty(lines[i].IconKey);
                    icon.gameObject.SetActive(hasIcon);
                    if (hasIcon) icon.GetComponent<SkinImage>().SetKey(lines[i].IconKey);
                }
            }
            for (int i = count; i < linePool.Count; i++) linePool[i].gameObject.SetActive(false);
            if (linesRoot != null) linesRoot.gameObject.SetActive(count > 0);
        }

        // 취소가 숨겨지면 확인을 가운데에, 둘 다 보이면 한 쌍을 가운데에 놓는다(두 버튼 모두 pivot (0.5, 0)).
        void PlaceButtons(bool showCancel)
        {
            if (confirmButton == null) return;
            var confirmRect = (RectTransform)confirmButton.transform;
            float y = confirmRect.anchoredPosition.y;
            if (!showCancel || cancelButton == null)
            {
                confirmRect.anchoredPosition = new Vector2(0f, y);
                return;
            }
            float total = CancelWidth + ButtonGap + ConfirmWidth;
            var cancelRect = (RectTransform)cancelButton.transform;
            // UI-007: 긍정(확인) 버튼이 왼쪽, 취소가 오른쪽.
            confirmRect.anchoredPosition = new Vector2(-total / 2f + ConfirmWidth / 2f, y);
            cancelRect.anchoredPosition = new Vector2(total / 2f - CancelWidth / 2f, y);
        }

        // 본문 높이에 맞춰 틀 높이를 정한다.
        void FitFrame()
        {
            if (frame == null || bodyScroll == null) return;
            var content = (RectTransform)bodyScroll.content;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float body = Mathf.Clamp(LayoutUtility.GetPreferredHeight(content), MinBodyHeight, MaxBodyHeight);
            frame.sizeDelta = new Vector2(frame.sizeDelta.x, FrameChrome + body);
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
