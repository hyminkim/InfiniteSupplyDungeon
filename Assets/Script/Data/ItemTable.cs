using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>
    /// 품목 1개의 표시용 정적 데이터. 가격은 여기 없다 — 매일 바뀌는 값은 MarketModel의 몫이다(기획서 §5.2).
    /// </summary>
    [Serializable]
    public class ItemDefinition
    {
        public ItemId id;
        public string displayName;
        [TextArea] public string description;
        public Sprite icon;
    }

    /// <summary>
    /// 취급 품목(재료 3종 + 완제품 3종)의 표시용 데이터 테이블.
    ///
    /// Data 계층 — Presentation(BuyPanel 등)이 직접 참조해도 되지만, Domain에는 이 SO 자체를 넘기지 않는다.
    /// Domain은 이 SO 대신 ItemId enum과 ItemIds 헬퍼(재료/완제품 구조)만으로 이미 충분하다.
    /// </summary>
    [CreateAssetMenu(fileName = "ItemTable", menuName = "InfiniteSupplyDungeon/Item Table")]
    public class ItemTable : ScriptableObject
    {
        [SerializeField] List<ItemDefinition> items = new();

        public ItemDefinition Get(ItemId id)
        {
            foreach (var item in items)
            {
                if (item != null && item.id == id) return item;
            }
            throw new KeyNotFoundException($"ItemTable에 {id} 정의가 없다.");
        }

        public IReadOnlyList<ItemDefinition> Items => items;

#if UNITY_EDITOR
        void OnValidate()
        {
            var seen = new HashSet<ItemId>();
            foreach (var item in items)
            {
                if (item == null) continue;
                if (!seen.Add(item.id))
                    Debug.LogWarning($"[ItemTable] {item.id}가 중복 등록됐다.", this);
            }

            foreach (ItemId id in Enum.GetValues(typeof(ItemId)))
            {
                if (!seen.Contains(id))
                    Debug.LogWarning($"[ItemTable] {id} 정의가 빠졌다. ({ItemIds.Count}종 전부 있어야 함)", this);
            }
        }
#endif
    }
}
