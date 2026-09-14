using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation
{
    /// <summary>
    /// ③영업 안에서 매입/진열 패널을 드롭다운으로 갈아 끼운다. 드롭다운 옵션 순서와
    /// <see cref="panels"/> 순서가 1:1로 대응한다(0번 옵션 → 0번 패널).
    ///
    /// Presentation 계층 — 화면에 무엇을 띄울지만 정한다. `ShopState`도 `PlayerOrder`도 모른다.
    /// 두 패널의 초기화·갱신은 `TradingPhase`가 활성 상태와 무관하게 계속 맡는다.
    ///
    /// ⚠️ `UIManager`의 배타적 활성화와는 층이 다르다 — `UIManager`는 페이즈 루트(TradingRoot 등)를
    /// 켜고 끄고, 이 클래스는 그 루트 **안에서** 형제 패널을 바꾼다. 서로 건드리는 오브젝트가 겹치지 않는다.
    /// </summary>
    public class TradePanelSwitcher : MonoBehaviour
    {
        [Header("전환")]
        [SerializeField] TMP_Dropdown dropdown;

        [Tooltip("드롭다운 옵션과 같은 순서로 넣는다. 0번 옵션이 켜지면 0번만 켜지고 나머지는 꺼진다.")]
        [SerializeField] GameObject[] panels;

        /// <summary>어느 패널로 바뀌었는지 드라이버(App)에게만 알린다 — 이 클래스는 계속 도메인을 모른다.</summary>
        public event Action<int> Switched;

        void Awake()
        {
            if (dropdown == null)
                Debug.LogWarning($"[{name}] dropdown이 연결되지 않았다 — 패널 전환이 동작하지 않는다.", this);
            else if (panels != null && dropdown.options.Count != panels.Length)
                Debug.LogWarning($"[{name}] 드롭다운 옵션 {dropdown.options.Count}개와 패널 {panels.Length}개의 수가 다르다 "
                    + "— 옵션 순서와 패널 순서가 어긋난다.", this);
        }

        // ⚠️ 구독은 OnEnable/OnDisable 쌍으로 건다. Awake에서 한 번 걸어 두면 TradingRoot가 매일
        // 꺼졌다 켜질 때는 문제없지만, 씬을 다시 로드할 때 구독이 겹쳐 한 번 고른 값이 두 번 처리된다.
        void OnEnable()
        {
            if (dropdown == null) return;
            dropdown.onValueChanged.AddListener(Show);
            Show(dropdown.value); // 루트가 켜질 때마다 마지막 선택을 다시 적용한다
        }

        void OnDisable()
        {
            if (dropdown != null) dropdown.onValueChanged.RemoveListener(Show);
        }

        /// <summary>index번 패널만 켜고 나머지는 끈다.</summary>
        public void Show(int index)
        {
            if (panels == null) return;

            for (int i = 0; i < panels.Length; i++)
            {
                if (panels[i] == null) continue;

                bool on = i == index;
                panels[i].SetActive(on);

                // ★ 꺼져 있는 동안 TradingPhase가 만들어 둔 품목 행은 레이아웃 계산을 건너뛴 상태다.
                // 켜는 순간 한 번 강제로 다시 계산하지 않으면 행이 서로 겹쳐 그려질 수 있다
                // (로드맵 Stage 5의 "리스트 안의 리스트" 함정과 같은 원인).
                if (on)
                {
                    var rect = panels[i].transform as RectTransform;
                    if (rect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                }
            }

            Switched?.Invoke(index);
        }
    }
}
