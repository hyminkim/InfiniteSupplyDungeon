using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using InfiniteSupplyDungeon.Domain;

namespace InfiniteSupplyDungeon.Session
{
    /// <summary>플레이 기록 첫 줄(header)에 들어가는 값. 개인정보는 없다 — installId는 무작위 GUID다.</summary>
    public sealed class PlayLogHeader
    {
        public string InstallId { get; set; }
        public string SessionId { get; set; }
        public string Build { get; set; }
        public string Platform { get; set; }
        public int Seed { get; set; }
        public string ParamsHash { get; set; }
        /// <summary>ISO-8601 UTC 문자열.</summary>
        public string StartedUtc { get; set; }

        /// <summary>
        /// 시뮬레이션 매개변수의 지문. 공개 인스턴스 속성을 이름순으로 훑어 값을 InvariantCulture로 이어 붙이고 FNV-1a 64비트 해시(16자리 16진수)를 낸다.
        /// 같은 값이면 실행·기계가 달라도 같다. 밸런스를 바꾼 빌드의 기록을 가려내는 용도다.
        /// </summary>
        public static string ComputeParamsHash(SimulationParameters p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            var sb = new StringBuilder();
            var props = p.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(x => x.GetIndexParameters().Length == 0)
                .OrderBy(x => x.Name, StringComparer.Ordinal);
            foreach (var prop in props)
                sb.Append(prop.Name).Append('=').Append(Format(prop.GetValue(p))).Append(';');

            ulong hash = 14695981039346656037UL;
            foreach (byte b in Encoding.UTF8.GetBytes(sb.ToString()))
            {
                hash ^= b;
                hash *= 1099511628211UL;
            }
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        static string Format(object value)
        {
            if (value == null) return "null";
            if (value is string s) return s;
            if (value is IEnumerable seq)
            {
                var parts = new StringBuilder("[");
                bool first = true;
                foreach (object e in seq)
                {
                    if (!first) parts.Append(',');
                    first = false;
                    parts.Append(Format(e));
                }
                return parts.Append(']').ToString();
            }
            if (value is double d) return d.ToString("R", CultureInfo.InvariantCulture);
            if (value is float f) return f.ToString("R", CultureInfo.InvariantCulture);
            if (value is IFormattable fmt) return fmt.ToString(null, CultureInfo.InvariantCulture);
            return value.ToString();
        }
    }
}
