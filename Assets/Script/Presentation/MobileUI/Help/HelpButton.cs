using System;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// [?] 버튼. 누르면 <see cref="HelpPopup"/>에 설명을 띄운다. 내용은 고정 주제(<c>useFixed</c>)이거나 소유자가 런타임에 넣는 <see cref="Resolve"/>.
    /// 튜토리얼 진행 중에는 숨는다(튜토리얼 막 아래에서 도움말이 열려 닫을 수 없게 되는 것을 막는다). 숨김은 CanvasGroup으로만 한다 —
    /// 오브젝트를 끄면 LateUpdate가 멈춰 다시 보일 수 없다.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class HelpButton : MonoBehaviour
    {
        [SerializeField] bool useFixed;
        [SerializeField] HelpTopic fixedTopic;

        /// <summary>제목·본문을 돌려주는 함수(설정되면 고정 주제보다 먼저 쓴다).</summary>
        public Func<(string title, string body)> Resolve;

        /// <summary>null이면 항상 보임(튜토리얼 중만 제외).</summary>
        public Func<bool> VisibleWhen;

        Button button;
        CanvasGroup group;

        public bool IsVisible => group != null && group.alpha > 0f;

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
            bool visible = !TutorialDirector.Running && (VisibleWhen == null || VisibleWhen());
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }

        void OnClick()
        {
            var popup = HelpPopup.Instance;
            if (popup == null) return;
            if (Resolve != null)
            {
                var (title, body) = Resolve();
                popup.Show(title, body);
            }
            else if (useFixed)
            {
                popup.Show(HelpText.Title(fixedTopic), HelpText.Body(fixedTopic));
            }
        }
    }
}
