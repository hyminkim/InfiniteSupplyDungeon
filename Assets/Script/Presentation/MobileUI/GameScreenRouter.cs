using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 모바일 UI의 유일한 <see cref="ISessionView"/>. <c>Changed</c>를 구독해 ShopOps 단계에는 ShopOps 화면을,
    /// 그 밖의 단계에는 임시 화면을 보여 주고 활성 화면의 <c>Refresh</c>를 부른다.
    /// 표시 텍스트용 ItemTable·EventTable을 들고 있다가 아래 화면들에 넘긴다.
    /// "새 하루 시작"(ShopOps로 돌아왔는데 Day가 다르거나 첫 바인딩)을 감지해 <see cref="DayStarted"/>를 올린다.
    /// </summary>
    public sealed class GameScreenRouter : MonoBehaviour, ISessionView
    {
        [SerializeField] ItemTable items;
        [SerializeField] EventTable events;
        [SerializeField] ShopOpsScreen shopOps;
        [SerializeField] PhasePlaceholder placeholder;

        GameSession session;
        int lastShopOpsDay = -1;

        /// <summary>ShopOps가 새 하루로 시작될 때(Day가 바뀌었거나 첫 바인딩) 올라간다.</summary>
        public event Action DayStarted;

        public ItemTable Items => items;
        public EventTable Events => events;

        public void Bind(GameSession s)
        {
            Unbind();
            session = s;
            if (session == null) return;

            if (shopOps != null) shopOps.Attach(this);
            session.Changed += Refresh;
            Refresh();
        }

        public void Unbind()
        {
            if (session != null) session.Changed -= Refresh;
            session = null;
            lastShopOpsDay = -1;
            if (shopOps != null) shopOps.Detach();
        }

        void OnDestroy() => Unbind();

        void Refresh()
        {
            if (session == null) return;

            bool isShopOps = session.Phase == GamePhase.ShopOps;
            if (shopOps != null) shopOps.gameObject.SetActive(isShopOps);
            if (placeholder != null) placeholder.gameObject.SetActive(!isShopOps);

            if (isShopOps)
            {
                int day = session.Day;
                if (day != lastShopOpsDay)
                {
                    lastShopOpsDay = day;
                    DayStarted?.Invoke();
                }
                if (shopOps != null) shopOps.Refresh(session, items, events);
            }
            else if (placeholder != null)
            {
                placeholder.Refresh(session, items, events);
            }
        }
    }
}
