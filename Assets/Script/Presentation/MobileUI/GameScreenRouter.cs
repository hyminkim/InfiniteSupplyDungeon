using System;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Presentation.Audio;
using InfiniteSupplyDungeon.Session;
using UnityEngine;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 모바일 UI의 유일한 <see cref="ISessionView"/>. <c>Changed</c>를 구독해 단계별 화면을 보여 주고 활성 화면의 <c>Refresh</c>를 부른다:
    /// ShopOps → ShopOps 화면, Business → 영업 화면(들어올 때 한 번만 연출 시작), Settlement → 영업 화면(마지막 모습) + 결산 창,
    /// Night → 밤 전투 화면(들어올 때 한 번만 연출 시작). 창고 정리 창은 어느 단계에서든 열려 있으면 같이 갱신한다.
    /// 표시 텍스트용 ItemTable을 들고 있다가 아래 화면들에 넘긴다.
    /// "새 하루 시작"(ShopOps로 돌아왔는데 Day가 다르거나 첫 바인딩)을 감지해 <see cref="DayStarted"/>를 올린다.
    /// </summary>
    public sealed class GameScreenRouter : MonoBehaviour, ISessionView
    {
        [SerializeField] ItemTable items;
        [SerializeField] ShopOpsScreen shopOps;
        [SerializeField] BusinessScreen business;
        [SerializeField] SettlementPopup settlement;
        [SerializeField] CleanupPopup cleanup;
        [SerializeField] NightScreen night;

        GameSession session;
        int lastShopOpsDay = -1;
        GamePhase? lastPhase;

        /// <summary>ShopOps가 새 하루로 시작될 때(Day가 바뀌었거나 첫 바인딩) 올라간다.</summary>
        public event Action DayStarted;

        public ItemTable Items => items;

        /// <summary>지금 바인딩된 세션(없으면 null). 튜토리얼이 읽는다.</summary>
        public GameSession Session => session;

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
            lastPhase = null;
            if (shopOps != null) shopOps.Detach();
        }

        void OnDestroy()
        {
            Unbind();
            AudioManager.Duck(false);
        }

        // 배경음악: ShopOps/Business/Settlement는 영업 준비 곡(홀수 날 = 0번, 짝수 날 = 1번), Night는 전투 곡.
        // 결산 창이 떠 있는 동안만 음량을 낮춘다. PlayBgm은 같은 곡이면 아무 일도 하지 않으므로 매번 불러도 된다.
        void UpdateAudio(GamePhase phase, bool entered)
        {
            if (phase == GamePhase.Night) AudioManager.Bgm(SoundKeys.BgmNight);
            else AudioManager.Bgm(SoundKeys.BgmShop, session.Day - 1);
            AudioManager.Duck(phase == GamePhase.Settlement);
            if (phase == GamePhase.Settlement && entered) AudioManager.Sfx(SoundKeys.SfxReceipt);
        }

        void Refresh()
        {
            if (session == null) return;

            var phase = session.Phase;
            bool isShopOps = phase == GamePhase.ShopOps;
            bool isBusiness = phase == GamePhase.Business;
            bool isSettlement = phase == GamePhase.Settlement;
            bool isNight = phase == GamePhase.Night;
            bool entered = lastPhase != phase;
            lastPhase = phase;

            UpdateAudio(phase, entered);

            if (shopOps != null) shopOps.gameObject.SetActive(isShopOps);
            if (business != null) business.gameObject.SetActive(isBusiness || isSettlement);
            if (settlement != null) settlement.gameObject.SetActive(isSettlement);
            if (night != null) night.gameObject.SetActive(isNight);

            if (isShopOps)
            {
                int day = session.Day;
                if (day != lastShopOpsDay)
                {
                    lastShopOpsDay = day;
                    DayStarted?.Invoke();
                }
                if (shopOps != null) shopOps.Refresh(session, items);
            }
            else if (isBusiness)
            {
                // 연출은 Business에 들어올 때만 시작한다(그 사이의 Changed로 다시 시작하지 않는다).
                if (entered && business != null) business.Begin(session, items);
            }
            else if (isSettlement)
            {
                if (business != null) business.ShowFinal(session, items);
                if (settlement != null)
                {
                    if (entered) settlement.Open();
                    settlement.Refresh(session, items);
                }
            }
            else if (isNight)
            {
                // 연출은 Night에 들어올 때만 시작한다.
                if (entered && night != null) night.Begin(session);
            }

            if (cleanup != null) cleanup.Refresh(session, items);
        }
    }
}
