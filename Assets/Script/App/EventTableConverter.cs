using InfiniteSupplyDungeon.Data;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.App
{
    /// <summary>
    /// EventTable(Data, SO)의 문구 풀을 Domain이 받는 순수 struct 배열로 바꾼다.
    ///
    /// App 계층 — Data와 Domain을 둘 다 참조할 수 있는 유일한 지점(스크립트 구조 §④ 규칙).
    /// </summary>
    public static class EventTableConverter
    {
        public static NewsPhraseEntry[] ToNewsPhrases(this EventTable table)
        {
            if (table == null) return System.Array.Empty<NewsPhraseEntry>();

            var phrases = table.Phrases;
            var result = new NewsPhraseEntry[phrases.Count];
            for (int i = 0; i < phrases.Count; i++)
            {
                var phrase = phrases[i];
                // null 항목은 건너뛰되 인덱스는 유지한다 — 리스트 인덱스가 곧 PhraseId이므로,
                // 자리를 그대로 두지 않고 건너뛰면 뒤 항목의 id가 밀려서 Presentation이 엉뚱한
                // 문구를 그리게 된다. null이면 절대 선택되지 않는 NewsTopic.None으로 채워
                // 자리만 채운다.
                result[i] = phrase == null
                    ? new NewsPhraseEntry(i, NewsTopic.None)
                    : new NewsPhraseEntry(i, phrase.topics);
            }
            return result;
        }
    }
}
