using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TreasureRun.Recording
{
    /// <summary>
    /// A small JSON writer for run recordings (docs/run-recording.md): one object per line (JSON Lines), invariant
    /// culture, no dependencies. Pure, offline-tested (RecordingTests).
    /// <code>new Json().Str("event", "wave_end").Num("wave", 12).Arr("towers", list, (j, t) => j.Str("type", t.Name)).Line()</code>
    /// </summary>
    public sealed class Json
    {
        private readonly StringBuilder sb = new StringBuilder("{");
        private bool first = true;

        private Json Key(string key)
        {
            if (!first) sb.Append(',');
            first = false;
            Quote(sb, key);
            sb.Append(':');
            return this;
        }

        public Json Str(string key, string value)
        {
            Key(key);
            if (value == null) sb.Append("null"); else Quote(sb, value);
            return this;
        }

        public Json Num(string key, double value)
        {
            Key(key);
            sb.Append(Number(value));
            return this;
        }

        public Json Num(string key, long value)
        {
            Key(key);
            sb.Append(value.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public Json Bool(string key, bool value)
        {
            Key(key);
            sb.Append(value ? "true" : "false");
            return this;
        }

        /// <summary>A nested object.</summary>
        public Json Obj(string key, Action<Json> fill)
        {
            var inner = new Json();
            fill(inner);
            Key(key);
            sb.Append(inner.ToString());
            return this;
        }

        /// <summary>An array of objects.</summary>
        public Json Arr<T>(string key, IEnumerable<T> items, Action<Json, T> fill)
        {
            Key(key);
            sb.Append('[');
            bool f = true;
            foreach (T item in items)
            {
                if (!f) sb.Append(',');
                f = false;
                var inner = new Json();
                fill(inner, item);
                sb.Append(inner.ToString());
            }
            sb.Append(']');
            return this;
        }

        /// <summary>An array of strings.</summary>
        public Json Strs(string key, IEnumerable<string> items)
        {
            Key(key);
            sb.Append('[');
            bool f = true;
            foreach (string s in items)
            {
                if (!f) sb.Append(',');
                f = false;
                if (s == null) sb.Append("null"); else Quote(sb, s);
            }
            sb.Append(']');
            return this;
        }

        /// <summary>An array of numbers (a route's flat coordinates, say).</summary>
        public Json Nums(string key, IEnumerable<double> items)
        {
            Key(key);
            sb.Append('[');
            bool f = true;
            foreach (double v in items)
            {
                if (!f) sb.Append(',');
                f = false;
                sb.Append(Number(v));
            }
            sb.Append(']');
            return this;
        }

        public override string ToString() => sb.ToString() + "}";

        /// <summary>The object as one line of a JSON Lines file.</summary>
        public string Line() => ToString();

        /// <summary>Numbers with up to 3 decimals, invariant; NaN and infinities as null (JSON has none).</summary>
        public static string Number(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture);
        }

        public static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
