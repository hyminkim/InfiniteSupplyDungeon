using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// ShopOps 탭 내용물의 공통 바탕. ShopOpsScreen이 활성 탭에만 <see cref="Refresh"/>를 부른다(세션의 Changed마다).
    /// 탭은 다른 탭으로 보내 달라고 <see cref="TabRequested"/>로 요청하고, 일러스트가 바뀌면 <see cref="IllustrationChanged"/>를 올린다.
    /// </summary>
    public abstract class ShopTabView : MonoBehaviour
    {
        /// <summary>이 탭을 보여 줄 때 위쪽에 깔 일러스트 스킨 키. 정보 탭은 하위 탭을 따라 바뀐다.</summary>
        public abstract string IllustrationKey { get; }

        /// <summary>겹쳐 쌓는 일러스트 레이어 키(뒤→앞 순서). null이면 <see cref="IllustrationKey"/> 단일 일러스트를 쓴다.</summary>
        public virtual string[] IllustrationLayerKeys => null;

        /// <summary>프레임 애니메이션을 돌릴 레이어 배우(눈 깜빡임·루프·포즈 전환). null이면 정지 일러스트. <see cref="LayerAnimator"/>가 쓴다.</summary>
        public virtual LayerActor[] IllustrationActors => null;

        /// <summary>키가 큰 레이어 일러스트를 낮은 일러스트 창에 넣을 때 남겨 둘 부분. 0 = 아래쪽, 1 = 위쪽.</summary>
        public virtual float IllustrationFocusY => 0f;

        [Tooltip("레이어별 조정(뒤→앞 = 0,1,2). scale = 배율, offset = 일러스트 영역 크기에 대한 비율. 플레이 모드에서 만져 보고 마음에 드는 값을 DefaultLayerAdjust에 옮긴다.")]
        [SerializeField] LayerAdjust[] layerAdjust;

        /// <summary>탭별 코드 기본값. 직렬화 필드에 초기값을 두면 프리팹에 옛 숫자가 굳으므로 비었을 때만 여기서 채운다.</summary>
        protected virtual LayerAdjust[] DefaultLayerAdjust() => new[] { new LayerAdjust(), new LayerAdjust(), new LayerAdjust() };

        /// <summary>레이어별 조정. 탭마다 따로라 탭을 바꾸면 LayeredIllustration이 이 값으로 갈아 끼운다.</summary>
        public virtual LayerAdjust[] IllustrationLayerAdjust
        {
            get
            {
                if (layerAdjust == null || layerAdjust.Length == 0) layerAdjust = DefaultLayerAdjust();
                return layerAdjust;
            }
        }

        /// <summary>다른 탭으로 보내 달라는 요청(예: 매입 확정 뒤 공방 탭).</summary>
        public event Action<ShopTab> TabRequested;

        /// <summary>일러스트 키가 바뀌었다(정보 하위 탭 전환).</summary>
        public event Action IllustrationChanged;

        public abstract void Refresh(GameSession session, ItemTable items);

        protected void RequestTab(ShopTab tab) => TabRequested?.Invoke(tab);

        protected void RaiseIllustrationChanged() => IllustrationChanged?.Invoke();

        protected static string NameOf(ItemTable items, Domain.ItemId id) => items != null ? items.DisplayNameOf(id) : id.ToString();

        protected static string DescriptionOf(ItemTable items, Domain.ItemId id)
        {
            if (items == null) return "";
            try { return items.Get(id).description ?? ""; }
            catch (System.Collections.Generic.KeyNotFoundException) { return ""; }
        }
    }
}
