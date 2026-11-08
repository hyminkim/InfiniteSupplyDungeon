using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 일러스트 영역을 눌렀다는 신호만 올리는 얇은 컴포넌트. 자식 Image(raycastTarget)에서 올라온 클릭도 받는다.
    /// ShopOpsScreen이 <see cref="Tapped"/>를 받아 <see cref="LayerAnimator.NextPose"/>를 부른다.
    /// </summary>
    public sealed class IllustrationTap : MonoBehaviour, IPointerClickHandler
    {
        public event Action Tapped;

        public void OnPointerClick(PointerEventData eventData) => Tapped?.Invoke();
    }
}
