using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LumaPresence
{
    /// <summary>
    /// A tiny dependency-free JSON reader/writer.
    /// Objects become Dictionary&lt;string, object&gt;, arrays become List&lt;object&gt;,
    /// numbers become double, and everything else maps to string / bool / null.
    /// </summary>
    internal static class Json
    {
        public static object Parse(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;

            int index = 0;
            object value = ParseValue(text, ref index);
            return value;
        }

        public static Dictionary<string, object> ParseObject(string text)
        {
            return Parse(text) as Dictionary<string, object>;
        }

        public static string Serialize(object value)
        {
            StringBuilder sb = new StringBuilder();
            Write(sb, value);
            return sb.ToString();
        }

        public static string SerializePretty(object value)
        {
            StringBuilder sb = new StringBuilder();
            WritePretty(sb, value, 0);
            return sb.ToString();
        }

        // ---------- reading ----------

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i]))
                i++;
        }

        private static object ParseValue(string s, ref int i)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length)
                return null;

            char c = s[i];

            if (c == '{')
                return ParseObjectInternal(s, ref i);
            if (c == '[')
                return ParseArray(s, ref i);
            if (c == '"')
                return ParseString(s, ref i);

            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0)
            {
                i += 4;
                return true;
            }

            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0)
            {
                i += 5;
                return false;
            }

            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0)
            {
                i += 4;
                return null;
            }

            return ParseNumber(s, ref i);
        }

        private static Dictionary<string, object> ParseObjectInternal(string s, ref int i)
        {
            Dictionary<string, object> result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            i++; // {

            while (i < s.Length)
            {
                SkipWhitespace(s, ref i);
                if (i >= s.Length)
                    break;

                if (s[i] == '}')
                {
                    i++;
                    break;
                }

                if (s[i] == ',')
                {
                    i++;
                    continue;
                }

                if (s[i] != '"')
                {
                    i++;
                    continue;
                }

                string key = ParseString(s, ref i);
                SkipWhitespace(s, ref i);

                if (i < s.Length && s[i] == ':')
                    i++;

                object value = ParseValue(s, ref i);
                result[key] = value;
            }

            return result;
        }

        private static List<object> ParseArray(string s, ref int i)
        {
            List<object> list = new List<object>();
            i++; // [

            while (i < s.Length)
            {
                SkipWhitespace(s, ref i);
                if (i >= s.Length)
                    break;

                if (s[i] == ']')
                {
                    i++;
                    break;
                }

                if (s[i] == ',')
                {
                    i++;
                    continue;
                }

                list.Add(ParseValue(s, ref i));
            }

            return list;
        }

        private static string ParseString(string s, ref int i)
        {
            StringBuilder sb = new StringBuilder();
            i++; // opening quote

            while (i < s.Length)
            {
                char c = s[i++];

                if (c == '"')
                    break;

                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }

                if (i >= s.Length)
                    break;

                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 <= s.Length)
                        {
                            string hex = s.Substring(i, 4);
                            int code;
                            if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                sb.Append((char)code);
                            i += 4;
                        }
                        break;
                    default:
                        sb.Append(e);
                        break;
                }
            }

            return sb.ToString();
        }

        private static object ParseNumber(string s, ref int i)
        {
            int start = i;

            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E'))
                i++;

            string raw = s.Substring(start, i - start);
            double parsed;

            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                return parsed;

            return null;
        }

        // ---------- writing ----------

        private static void Write(StringBuilder sb, object value)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            if (value is string)
            {
                WriteString(sb, (string)value);
                return;
            }

            if (value is bool)
            {
                sb.Append(((bool)value) ? "true" : "false");
                return;
            }

            if (value is int || value is long || value is double || value is float || value is decimal)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }

            Dictionary<string, object> obj = value as Dictionary<string, object>;
            if (obj != null)
            {
                sb.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> pair in obj)
                {
                    if (!first)
                        sb.Append(',');
                    first = false;
                    WriteString(sb, pair.Key);
                    sb.Append(':');
                    Write(sb, pair.Value);
                }
                sb.Append('}');
                return;
            }

            System.Collections.IEnumerable list = value as System.Collections.IEnumerable;
            if (list != null)
            {
                sb.Append('[');
                bool first = true;
                foreach (object item in list)
                {
                    if (!first)
                        sb.Append(',');
                    first = false;
                    Write(sb, item);
                }
                sb.Append(']');
                return;
            }

            WriteString(sb, value.ToString());
        }

        private static void WritePretty(StringBuilder sb, object value, int depth)
        {
            string pad = new string(' ', (depth + 1) * 2);
            string padEnd = new string(' ', depth * 2);

            Dictionary<string, object> obj = value as Dictionary<string, object>;
            if (obj != null)
            {
                if (obj.Count == 0)
                {
                    sb.Append("{}");
                    return;
                }

                sb.Append("{\n");
                bool first = true;
                foreach (KeyValuePair<string, object> pair in obj)
                {
                    if (!first)
                        sb.Append(",\n");
                    first = false;
                    sb.Append(pad);
                    WriteString(sb, pair.Key);
                    sb.Append(": ");
                    WritePretty(sb, pair.Value, depth + 1);
                }
                sb.Append('\n').Append(padEnd).Append('}');
                return;
            }

            List<object> list = value as List<object>;
            if (list != null)
            {
                if (list.Count == 0)
                {
                    sb.Append("[]");
                    return;
                }

                sb.Append("[\n");
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0)
                        sb.Append(",\n");
                    sb.Append(pad);
                    WritePretty(sb, list[i], depth + 1);
                }
                sb.Append('\n').Append(padEnd).Append(']');
                return;
            }

            Write(sb, value);
        }

        private static void WriteString(StringBuilder sb, string text)
        {
            sb.Append('"');

            foreach (char c in text)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32 || c > 126)
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
                }

            sb.Append('"');
        }

        // ---------- convenience readers ----------

        public static Dictionary<string, object> Obj(object value)
        {
            return value as Dictionary<string, object>;
        }

        public static List<object> Arr(object value)
        {
            return value as List<object>;
        }

        public static object Get(Dictionary<string, object> obj, string key)
        {
            object value;
            if (obj != null && obj.TryGetValue(key, out value))
                return value;
            return null;
        }

        public static string Str(Dictionary<string, object> obj, string key, string fallback = "")
        {
            object value = Get(obj, key);
            if (value == null)
                return fallback;
            if (value is string)
                return (string)value;
            if (value is double)
                return ((double)value).ToString("0.##", CultureInfo.InvariantCulture);
            if (value is bool)
                return ((bool)value) ? "true" : "false";
            return value.ToString();
        }

        public static double Num(Dictionary<string, object> obj, string key, double fallback = 0)
        {
            object value = Get(obj, key);
            if (value is double)
                return (double)value;

            double parsed;
            if (value is string && double.TryParse((string)value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                return parsed;

            return fallback;
        }

        public static int Int(Dictionary<string, object> obj, string key, int fallback = 0)
        {
            return (int)Math.Round(Num(obj, key, fallback));
        }

        public static bool Bool(Dictionary<string, object> obj, string key, bool fallback = false)
        {
            object value = Get(obj, key);
            if (value is bool)
                return (bool)value;
            if (value is double)
                return Math.Abs((double)value) > 0.0001;

            bool parsed;
            if (value is string && bool.TryParse((string)value, out parsed))
                return parsed;

            return fallback;
        }

        /// <summary>Reads a nested value, e.g. Path(root, "image", "url").</summary>
        public static object Path(Dictionary<string, object> obj, params string[] keys)
        {
            object current = obj;

            foreach (string key in keys)
            {
                Dictionary<string, object> dict = current as Dictionary<string, object>;
                if (dict == null)
                    return null;
                current = Get(dict, key);
            }

            return current;
        }

        public static string PathStr(Dictionary<string, object> obj, params string[] keys)
        {
            object value = Path(obj, keys);
            return value == null ? "" : (value is string ? (string)value : value.ToString());
        }
    }
}
