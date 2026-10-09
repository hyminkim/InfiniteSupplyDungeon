using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>개발용. 버튼을 누를 때마다 지정한 컴포넌트(DebugSessionView)를 켜고 끈다.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class DebugViewToggle : MonoBehaviour
    {
        [SerializeField] Behaviour target;

        void Awake() => GetComponent<Button>().onClick.AddListener(Toggle);

        public void Toggle()
        {
            if (target != null) target.enabled = !target.enabled;
        }
    }
}
