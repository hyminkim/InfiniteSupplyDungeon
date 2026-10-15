using System;
using System.Collections.Generic;
using System.Globalization;

namespace InfiniteSupplyDungeon.Domain
{
    public enum ConditionVariable { Day, Danger, Text }
    public enum ConditionOp { Equal, AtLeast, AtMost }

    /// <summary>
    /// 사건 등장 조건 1개. 표의 '등장 조건' 칸을 파싱한 결과다.
    /// 해석하지 못한 문구는 <see cref="ConditionVariable.Text"/>로 남기고 절대 만족되지 않는다 —
    /// 표에 새 문법이 생겨도 조용히 통과하지 않고(= 사건이 뽑히지 않고) 터지지도 않는다.
    /// </summary>
    public readonly struct EventCondition
    {
        public ConditionVariable Variable { get; }
        public ConditionOp Op { get; }
        public int Value { get; }
        /// <summary>원문(해석 실패 시 진단용).</summary>
        public string Source { get; }

        public EventCondition(ConditionVariable variable, ConditionOp op, int value, string source)
        {
            Variable = variable;
            Op = op;
            Value = value;
            Source = source ?? "";
        }

        public static EventCondition Unparsed(string source) =>
            new EventCondition(ConditionVariable.Text, ConditionOp.Equal, 0, source);

        public bool IsSatisfied(int day, long danger)
        {
            long actual;
            switch (Variable)
            {
                case ConditionVariable.Day: actual = day; break;
                case ConditionVariable.Danger: actual = danger; break;
                default: return false;
            }
            switch (Op)
            {
                case ConditionOp.Equal: return actual == Value;
                case ConditionOp.AtLeast: return actual >= Value;
                case ConditionOp.AtMost: return actual <= Value;
                default: return false;
            }
        }
    }

    /// <summary>
    /// 등장 조건 문자열 -> <see cref="EventCondition"/> 목록. 쉼표로 이은 조건은 모두 만족해야 한다.
    /// 지원: '일차 = n', '일차 ≥ n', '일차 ≤ n', 'D ≥ n', 'D ≤ n'(및 'D = n', ASCII '&gt;=' '&lt;=').
    /// 빈 칸이면 조건 없음. 그 밖의 문구는 만족되지 않는 Text 조건이 된다(예외 없음).
    /// </summary>
    public static class EventConditionParser
    {
        public static IReadOnlyList<EventCondition> Parse(string text)
        {
            var result = new List<EventCondition>();
            if (string.IsNullOrWhiteSpace(text)) return result;

            foreach (var raw in text.Split(','))
            {
                var part = raw.Trim();
                if (part.Length == 0) continue;
                result.Add(ParseOne(part));
            }
            return result;
        }

        static EventCondition ParseOne(string part)
        {
            // [변수][공백][연산자][공백][정수] — 정규식 없이 한 칸씩 읽는다.
            int i;
            ConditionVariable variable;
            if (part.StartsWith("일차", StringComparison.Ordinal)) { variable = ConditionVariable.Day; i = 2; }
            else if (part[0] == 'D' || part[0] == 'd') { variable = ConditionVariable.Danger; i = 1; }
            else return EventCondition.Unparsed(part);

            while (i < part.Length && char.IsWhiteSpace(part[i])) i++;

            ConditionOp op;
            if (i < part.Length && part[i] == '≥') { op = ConditionOp.AtLeast; i++; }
            else if (i < part.Length && part[i] == '≤') { op = ConditionOp.AtMost; i++; }
            else if (i + 1 < part.Length && part[i] == '>' && part[i + 1] == '=') { op = ConditionOp.AtLeast; i += 2; }
            else if (i + 1 < part.Length && part[i] == '<' && part[i + 1] == '=') { op = ConditionOp.AtMost; i += 2; }
            else if (i < part.Length && part[i] == '=') { op = ConditionOp.Equal; i++; }
            else return EventCondition.Unparsed(part);

            while (i < part.Length && char.IsWhiteSpace(part[i])) i++;

            if (!int.TryParse(part.Substring(i), NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                return EventCondition.Unparsed(part);

            return new EventCondition(variable, op, value, part);
        }
    }
}
