using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>
    /// 손으로 쓰는 최소 JSON 객체 작성기(Unity에는 System.Text.Json이 없다). 줄 하나 = 객체 하나, 개행 없음.
    /// 사용: <c>new PlayLogJson().Str("t","act").Int("day",3).Obj("items", o =&gt; o.Int("IronOre",10)).ToString()</c>.
    /// 숫자는 InvariantCulture, 문자열은 따옴표·역슬래시·제어문자를 이스케이프한다.
    /// </summary>
    public sealed class PlayLogJson
    {
        readonly StringBuilder sb = new StringBuilder();
        bool first = true;

        public PlayLogJson() { sb.Append('{'); }

        public PlayLogJson Str(string key, string value) { Key(key); WriteString(sb, value); return this; }
        public PlayLogJson Int(string key, long value) { Key(key); sb.Append(value.ToString(CultureInfo.InvariantCulture)); return this; }
        public PlayLogJson Num(string key, double value) { Key(key); sb.Append(value.ToString("R", CultureInfo.InvariantCulture)); return this; }
        public PlayLogJson Bool(string key, bool value) { Key(key); sb.Append(value ? "true" : "false"); return this; }

        /// <summary>중첩 객체.</summary>
        public PlayLogJson Obj(string key, System.Action<PlayLogJson> fill)
        {
            var inner = new PlayLogJson();
            fill(inner);
            Key(key);
            sb.Append(inner.ToString());
            return this;
        }

        /// <summary>정수 배열.</summary>
        public PlayLogJson IntArray(string key, IEnumerable<long> values)
        {
            Key(key);
            sb.Append('[');
            bool firstValue = true;
            foreach (long v in values)
            {
                if (!firstValue) sb.Append(',');
                firstValue = false;
                sb.Append(v.ToString(CultureInfo.InvariantCulture));
            }
            sb.Append(']');
            return this;
        }

        /// <summary>이미 JSON인 조각(숫자·배열 등)을 그대로 넣는다.</summary>
        public PlayLogJson Raw(string key, string json) { Key(key); sb.Append(json); return this; }

        /// <summary>닫는 중괄호까지 붙인 한 줄. 여러 번 불러도 같은 결과다.</summary>
        public override string ToString() => sb.ToString() + "}";

        void Key(string key)
        {
            if (!first) sb.Append(',');
            first = false;
            WriteString(sb, key);
            sb.Append(':');
        }

        /// <summary>JSON 문자열 리터럴(따옴표 포함)을 만든다.</summary>
        public static string Quote(string value)
        {
            var b = new StringBuilder();
            WriteString(b, value);
            return b.ToString();
        }

        static void WriteString(StringBuilder b, string value)
        {
            if (value == null) { b.Append("null"); return; }
            b.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else b.Append(c);
                        break;
                }
            }
            b.Append('"');
        }
    }
}
