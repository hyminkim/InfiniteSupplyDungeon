using System.Collections.Generic;
using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 정보 메뉴 "계약" 탭: 진행 중인 선물 계약을 만기가 빠른 순으로 세로로 나열한다(순서는 세션이 정한다). 카드는 풀로 재사용하고,
    /// 계약이 없으면 "진행 중인 계약이 없습니다"를 보인다.
    /// </summary>
    public sealed class ContractPanel : InfoPanel
    {
        [SerializeField] ScrollRect scroll;
        [SerializeField] RectTransform content;
        [SerializeField] ContractCard cardPrefab;
        [SerializeField] TMP_Text emptyText;

        readonly List<ContractCard> pool = new List<ContractCard>();

        public ScrollRect Scroll => scroll;
        public IReadOnlyList<ContractCard> Cards => pool;

        public override void Refresh(GameSession session, ItemTable items)
        {
            if (session == null) return;
            var board = session.FuturesContracts;
            int count = board.Entries.Count;

            if (emptyText != null)
            {
                emptyText.text = FuturesText.EmptyContracts;
                emptyText.gameObject.SetActive(count == 0);
            }

            while (pool.Count < count) pool.Add(Instantiate(cardPrefab, content));
            for (int i = 0; i < pool.Count; i++)
            {
                bool used = i < count;
                pool[i].gameObject.SetActive(used);
                if (!used) continue;
                var entry = board.Entries[i];
                string name = items != null ? items.DisplayNameOf(entry.Item) : entry.Item.ToString();
                pool[i].Set(entry, name);
            }
        }
    }
}
