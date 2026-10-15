using System;
using System.Collections.Generic;
using InfiniteSupplyDungeon.Domain;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>
    /// 품목 1개의 표시용 정적 데이터. 가격은 여기 없다 — 매일 바뀌는 값은 시세(Domain)의 몫이다(기획서 §5.2).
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
    /// 취급 품목(원재료 5종 — 마석 포함 — + 완제품 4종)의 표시용 데이터 테이블. 기본 내용은 9품목 전부의 한국어 이름과 한 줄 설명이다.
    ///
    /// Data 계층 — Presentation이 표시 텍스트(이름·아이콘)를 읽으러 직접 참조해도 되지만, Domain에는 이 SO 자체를 넘기지 않는다.
    /// Domain은 ItemId enum과 ItemIds 헬퍼(재료/완제품 구조)만으로 이미 충분하다.
    /// </summary>
    [CreateAssetMenu(fileName = "ItemTable", menuName = "InfiniteSupplyDungeon/Item Table")]
    public class ItemTable : ScriptableObject
    {
        [SerializeField] List<ItemDefinition> items = new()
        {
            new ItemDefinition { id = ItemId.IronOre, displayName = "철광석", description = "던전 광맥에서 캐 오는 원자재. 철검의 재료." },
            new ItemDefinition { id = ItemId.Leather, displayName = "가죽", description = "사냥터에서 얻는 원자재. 가죽 갑옷의 재료." },
            new ItemDefinition { id = ItemId.Herb, displayName = "약초", description = "던전 곳곳에 자라는 원자재. 포션의 재료." },
            new ItemDefinition { id = ItemId.Foodstuff, displayName = "식재료", description = "모험가를 먹일 원자재. 보급 식량의 재료." },
            new ItemDefinition { id = ItemId.IronSword, displayName = "철검", description = "모험가의 공격력을 높이는 무기." },
            new ItemDefinition { id = ItemId.LeatherArmor, displayName = "가죽 갑옷", description = "모험가의 방어력을 높이는 방어구." },
            new ItemDefinition { id = ItemId.Potion, displayName = "체력 포션", description = "전투 중 체력을 회복시키는 소모품." },
            new ItemDefinition { id = ItemId.Rations, displayName = "보급 식량", description = "굶주림으로 약해지는 전투력을 막아 주는 식량." },
            new ItemDefinition { id = ItemId.ManaStone, displayName = "마석", description = "던전 깊은 곳에서 나오는 마력의 결정. 왕국이 고정가로 사들인다." },
        };

        public ItemDefinition Get(ItemId id)
        {
            foreach (var item in items)
            {
                if (item != null && item.id == id) return item;
            }
            throw new KeyNotFoundException($"ItemTable에 {id} 정의가 없다.");
        }

        /// <summary>표시 이름. 정의가 없거나 이름이 비어 있으면 enum 이름을 돌려준다(예외 없음).</summary>
        public string DisplayNameOf(ItemId id)
        {
            foreach (var item in items)
            {
                if (item != null && item.id == id && !string.IsNullOrEmpty(item.displayName)) return item.displayName;
            }
            return id.ToString();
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
