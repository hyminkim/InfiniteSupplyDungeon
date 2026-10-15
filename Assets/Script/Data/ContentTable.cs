using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteSupplyDungeon.Data
{
    /// <summary>사건 1행(사건.xlsx). 문자열은 표 원문 그대로다 — 해석은 App의 ContentTableConverter가 한다.</summary>
    [Serializable]
    public class ContentEventRow
    {
        public string id;
        public string name;
        public string category;
        public string condition;
        public string priority;
        public string note;
    }

    /// <summary>사건 효과 1행(사건 효과.xlsx). durationDays: 0 = 즉시, -1 = 해당 없음. value는 부호 있는 비율.</summary>
    [Serializable]
    public class ContentEffectRow
    {
        public string eventId;
        public string kind;
        public string target;
        public string direction;
        public int durationDays;
        public float value;
        public string special;
    }

    /// <summary>소문 1행(소문.xlsx). linkedEventIds는 'EVT-001~005' 같은 범위가 이미 펼쳐진 목록이다.</summary>
    [Serializable]
    public class ContentRumourRow
    {
        public string id;
        public string title;
        public string text;
        public string kind;
        public List<string> linkedEventIds = new();
    }

    /// <summary>
    /// v1.1 콘텐츠 표(사건 281 · 효과 281 · 소문 49)를 담는 ScriptableObject.
    /// 손으로 편집하지 않는다 — xlsx -> Tools/ContentImport/xlsx_to_json.py -> content.json ->
    /// 메뉴 'ISD/Content/Import content.json'이 이 에셋을 덮어쓴다. 낮음 우선순위 행도 전부 들어 있고,
    /// 어느 우선순위를 게임에 통과시킬지는 App의 <c>ContentTableConverter</c>가 정한다.
    ///
    /// Data 계층 — 옛 EventTable(뉴스 문구 방식)은 v1.1 컷오버(단계 2c)에서 삭제됐다. 사건·소문 데이터는 이 SO가 유일한 원본이다.
    /// </summary>
    [CreateAssetMenu(fileName = "ContentTable", menuName = "InfiniteSupplyDungeon/Content Table")]
    public class ContentTable : ScriptableObject
    {
        [SerializeField] List<ContentEventRow> events = new();
        [SerializeField] List<ContentEffectRow> effects = new();
        [SerializeField] List<ContentRumourRow> rumours = new();

        public IReadOnlyList<ContentEventRow> Events => events;
        public IReadOnlyList<ContentEffectRow> Effects => effects;
        public IReadOnlyList<ContentRumourRow> Rumours => rumours;

        /// <summary>임포터/테스트가 목록을 통째로 채울 때 쓴다.</summary>
        public void SetRows(List<ContentEventRow> eventRows, List<ContentEffectRow> effectRows, List<ContentRumourRow> rumourRows)
        {
            events = eventRows ?? throw new ArgumentNullException(nameof(eventRows));
            effects = effectRows ?? throw new ArgumentNullException(nameof(effectRows));
            rumours = rumourRows ?? throw new ArgumentNullException(nameof(rumourRows));
        }
    }
}
