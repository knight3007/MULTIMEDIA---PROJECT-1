using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MP1.Pipeline
{
    public static class JsonText
    {
        public static string Write(object value, bool indent = true)
        {
            var b = new StringBuilder();
            Append(b, value, indent, 0);
            return b.ToString();
        }
        static void Pad(StringBuilder b, int depth) => b.Append(' ', depth * 2);
        static void Append(StringBuilder b, object value, bool indent, int depth)
        {
            if (value == null) { b.Append("null"); return; }
            if (value is string s)
            {
                b.Append('"');
                foreach (char c in s)
                    switch (c)
                    {
                        case '"': b.Append("\\\""); break;
                        case '\\': b.Append("\\\\"); break;
                        case '\n': b.Append("\\n"); break;
                        case '\r': b.Append("\\r"); break;
                        case '\t': b.Append("\\t"); break;
                        default:
                            if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4"));
                            else b.Append(c);
                            break;
                    }
                b.Append('"'); return;
            }
            if (value is bool flag) { b.Append(flag ? "true" : "false"); return; }
            if (value is Dictionary<string, object> o)
            {
                b.Append('{'); int n = 0;
                foreach (var pair in o)
                {
                    if (n++ > 0) b.Append(',');
                    if (indent) { b.Append('\n'); Pad(b, depth + 1); }
                    Append(b, pair.Key, indent, depth + 1); b.Append(indent ? ": " : ":");
                    Append(b, pair.Value, indent, depth + 1);
                }
                if (n > 0 && indent) { b.Append('\n'); Pad(b, depth); }
                b.Append('}'); return;
            }
            if (value is List<object> a)
            {
                b.Append('[');
                for (int i = 0; i < a.Count; i++)
                {
                    if (i > 0) b.Append(',');
                    if (indent) { b.Append('\n'); Pad(b, depth + 1); }
                    Append(b, a[i], indent, depth + 1);
                }
                if (a.Count > 0 && indent) { b.Append('\n'); Pad(b, depth); }
                b.Append(']'); return;
            }
            if (value is long || value is int || value is double)
            {
                if (value is double d && (double.IsNaN(d) || double.IsInfinity(d))) throw new ArgumentException("JSON không hỗ trợ số vô hạn.");
                b.Append(Convert.ToString(value, CultureInfo.InvariantCulture)); return;
            }
            throw new ArgumentException("Kiểu JSON không hỗ trợ: " + value.GetType().Name);
        }
    }
}
