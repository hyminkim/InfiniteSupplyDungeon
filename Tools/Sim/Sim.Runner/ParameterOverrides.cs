using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using InfiniteSupplyDungeon.Domain;

namespace Sim.Runner
{
    /// <summary>
    /// `--set Name=Value` / `--set Name[ItemId]=Value` 덮어쓰기. <see cref="SimulationParameters"/>의 공개 쓰기 가능 프로퍼티를
    /// 리플렉션으로 채운다(init 전용 setter도 새 인스턴스에는 리플렉션으로 쓸 수 있다). double/int/long/bool과 그 배열(ItemId 인덱스)을 지원한다.
    /// 잘못된 이름·값은 <see cref="OverrideException"/>이고 러너가 유효한 이름 목록과 함께 exit 2로 끝낸다.
    /// </summary>
    public static class ParameterOverrides
    {
        static readonly Regex ArrayForm = new Regex(@"^(?<name>[A-Za-z_][A-Za-z0-9_]*)\[(?<index>[^\]]+)\]$", RegexOptions.Compiled);

        sealed class Entry
        {
            public string Name;
            public string Index; // 배열 원소면 ItemId 이름/번호, 아니면 null
            public string Raw;
            public string Display => Index == null ? $"{Name}={Raw}" : $"{Name}[{Index}]={Raw}";
        }

        public sealed class OverrideException : Exception
        {
            public OverrideException(string message) : base(message) { }
        }

        /// <summary>지원하는 프로퍼티(이름 → 정보). 이름 비교는 대소문자를 무시한다.</summary>
        static Dictionary<string, PropertyInfo> Supported()
        {
            var map = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in typeof(SimulationParameters).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetSetMethod() == null || property.GetIndexParameters().Length != 0) continue;
                if (!IsSupportedType(property.PropertyType)) continue;
                map[property.Name] = property;
            }
            return map;
        }

        static bool IsSupportedType(Type type)
        {
            if (type.IsArray) return IsScalar(type.GetElementType()) && type.GetElementType() != typeof(bool);
            return IsScalar(type);
        }

        static bool IsScalar(Type type) => type == typeof(double) || type == typeof(int) || type == typeof(long) || type == typeof(bool);

        /// <summary>유효한 이름 목록(도움말·오류 메시지용).</summary>
        public static IReadOnlyList<string> ValidNames()
        {
            return Supported().Values
                .OrderBy(p => p.Name, StringComparer.Ordinal)
                .Select(p => p.PropertyType.IsArray
                    ? $"{p.Name}[ItemId] ({Friendly(p.PropertyType.GetElementType())})"
                    : $"{p.Name} ({Friendly(p.PropertyType)})")
                .ToList();
        }

        static string Friendly(Type type) => type == typeof(double) ? "double" : type == typeof(int) ? "int" : type == typeof(long) ? "long" : "bool";

        /// <summary>`Name=Value` 문자열들을 새 인스턴스에 적용해 돌려준다. 적용한 항목의 표시 문자열도 함께.</summary>
        public static SimulationParameters Build(IReadOnlyList<string> sets, out List<string> applied)
        {
            var parameters = new SimulationParameters();
            applied = new List<string>();
            var supported = Supported();

            foreach (string set in sets)
            {
                var entry = Parse(set);
                if (!supported.TryGetValue(entry.Name, out var property))
                    throw new OverrideException($"unknown parameter '{entry.Name}'");

                entry.Name = property.Name; // 표시는 정식 이름으로
                Apply(parameters, property, entry);
                applied.Add(entry.Display);
            }
            return parameters;
        }

        static Entry Parse(string set)
        {
            int eq = set.IndexOf('=');
            if (eq <= 0 || eq == set.Length - 1) throw new OverrideException($"invalid --set '{set}' (expected Name=Value)");

            string left = set.Substring(0, eq).Trim();
            string raw = set.Substring(eq + 1).Trim();
            var match = ArrayForm.Match(left);
            return match.Success
                ? new Entry { Name = match.Groups["name"].Value, Index = match.Groups["index"].Value.Trim(), Raw = raw }
                : new Entry { Name = left, Raw = raw };
        }

        static void Apply(SimulationParameters parameters, PropertyInfo property, Entry entry)
        {
            var type = property.PropertyType;
            if (type.IsArray)
            {
                if (entry.Index == null)
                    throw new OverrideException($"'{property.Name}' is an array; use {property.Name}[ItemId]=Value");
                int slot = ParseItem(entry.Index);
                var array = (Array)property.GetValue(parameters);
                if (array == null || slot >= array.Length)
                    throw new OverrideException($"{property.Name}[{entry.Index}]: index out of range");
                array.SetValue(ParseScalar(type.GetElementType(), entry.Raw, entry.Display), slot);
                return;
            }

            if (entry.Index != null)
                throw new OverrideException($"'{property.Name}' is not an array; use {property.Name}=Value");
            property.SetValue(parameters, ParseScalar(type, entry.Raw, entry.Display));
        }

        static int ParseItem(string text)
        {
            if (Enum.TryParse(text, true, out ItemId id) && Enum.IsDefined(typeof(ItemId), id)) return (int)id;
            throw new OverrideException($"unknown item '{text}' (valid: {string.Join(", ", Enum.GetNames(typeof(ItemId)))})");
        }

        static object ParseScalar(Type type, string raw, string context)
        {
            var inv = CultureInfo.InvariantCulture;
            if (type == typeof(double))
            {
                if (double.TryParse(raw, NumberStyles.Float, inv, out double d)) return d;
            }
            else if (type == typeof(int))
            {
                if (int.TryParse(raw, NumberStyles.Integer, inv, out int i)) return i;
            }
            else if (type == typeof(long))
            {
                if (long.TryParse(raw, NumberStyles.Integer, inv, out long l)) return l;
            }
            else if (type == typeof(bool))
            {
                if (raw == "1" || raw.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
                if (raw == "0" || raw.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
            }
            throw new OverrideException($"invalid value in --set {context} (expected {Friendly(type)})");
        }
    }
}
