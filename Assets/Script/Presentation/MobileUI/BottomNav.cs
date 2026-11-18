using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>ShopOps 화면의 하단 탭. 순서가 내비 칸 순서와 같다.</summary>
    public enum ShopTab
    {
        Info,
        Trade,
        Workshop,
        Counter,
        Warehouse,
        Lab,
    }

    /// <summary>
    /// 하단 내비게이션(정보·거래·공방·매대·창고·연구소). 칸을 누르면 <see cref="TabSelected"/>를 올린다.
    /// 선택 상태는 이 컴포넌트가 정하지 않는다 — 소유자(ShopOpsScreen)가 <see cref="SetSelected"/>로 알려 준다.
    /// </summary>
    public sealed class BottomNav : MonoBehaviour
    {
        [Serializable]
        public class Cell
        {
            public ShopTab tab;
            public Button button;
            public GameObject highlight;
            public TMP_Text label;
        }

        static readonly Color SelectedLabel = new Color32(0xFF, 0xE2, 0x9A, 0xFF);
        static readonly Color NormalLabel = new Color32(0xE6, 0xD6, 0xB4, 0xFF);

        [SerializeField] Cell[] cells;

        public event Action<ShopTab> TabSelected;

        bool wired;

        void Awake() => Wire();

        void Wire()
        {
            if (wired || cells == null) return;
            wired = true;
            foreach (var cell in cells)
            {
                var tab = cell.tab;
                if (cell.button != null) cell.button.onClick.AddListener(() => TabSelected?.Invoke(tab));
            }
        }

        /// <summary>선택 표시만 바꾼다(이벤트 없음).</summary>
        public void SetSelected(ShopTab selected)
        {
            if (cells == null) return;
            foreach (var cell in cells)
            {
                bool on = cell.tab == selected;
                if (cell.highlight != null) cell.highlight.SetActive(on);
                if (cell.label != null) cell.label.color = on ? SelectedLabel : NormalLabel;
            }
        }

        /// <summary>칸의 RectTransform(튜토리얼 하이라이트용). 없으면 null.</summary>
        public RectTransform CellRect(ShopTab tab)
        {
            if (cells == null) return null;
            foreach (var cell in cells)
                if (cell.tab == tab && cell.button != null) return (RectTransform)cell.button.transform;
            return null;
        }

        /// <summary>칸을 누른 것과 같다(검증·자동화용).</summary>
        public void Select(ShopTab tab) => TabSelected?.Invoke(tab);
    }
}
