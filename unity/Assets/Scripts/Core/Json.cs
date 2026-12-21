using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Keepers.Core
{
    /// <summary>
    /// Маленький JSON для таблиц баланса и сохранения. Имена как в Newtonsoft (JObject, JArray, JToken), но без него:
    /// та библиотека тянула в браузерную сборку System.Xml, System.Data и ещё несколько мегабайт кода.
    /// null из JSON — это обычный null.
    /// </summary>
    public enum JTokenType { Object, Array, String, Number, Boolean }

    public sealed class JsonException : Exception { public JsonException(string m) : base(m) { } }

    public abstract class JToken
    {
        public abstract JTokenType Type { get; }
        public virtual JToken this[string key] { get => null; set => throw new JsonException("не объект"); }
        public virtual JToken this[int i] { get => null; set => throw new JsonException("не список"); }

        public static JToken Parse(string s) { var r = new JsonReader(s); return r.Root(); }
        public T ToObject<T>() => (T)Json.To(this, typeof(T));
        public override string ToString() { var sb = new StringBuilder(); Json.Write(sb, this); return sb.ToString(); }

        public static implicit operator JToken(string s) => s == null ? null : new JValue(s);
        static JValue V(JToken t) => t as JValue ?? throw new JsonException("не значение");
        public static explicit operator string(JToken t) => t == null ? null : V(t).Text;
        public static explicit operator double(JToken t) => V(t).Num;
        public static explicit operator float(JToken t) => (float)V(t).Num;
        public static explicit operator int(JToken t) => (int)V(t).Int;
        public static explicit operator long(JToken t) => V(t).Int;
        public static explicit operator bool(JToken t) => V(t).Bool;
        public static explicit operator int?(JToken t) => t == null ? (int?)null : (int)t;
        public static explicit operator bool?(JToken t) => t == null ? (bool?)null : (bool)t;
    }

    public sealed class JValue : JToken
    {
        readonly string text; readonly bool flag; readonly JTokenType type;
        public JValue(string s) { text = s; type = JTokenType.String; }
        public JValue(bool b) { flag = b; type = JTokenType.Boolean; }
        JValue(string num, bool _) { text = num; type = JTokenType.Number; }
        public static JValue Number(string raw) => new JValue(raw, true);

        public override JTokenType Type => type;
        public string Text => type == JTokenType.Boolean ? (flag ? "True" : "False") : text;
        public bool Bool => type == JTokenType.Boolean ? flag : throw new JsonException("не да/нет: " + text);
        public double Num => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : throw new JsonException("не число: " + Text);
        public long Int => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : (long)Math.Round(Num);
    }

    public sealed class JProperty
    {
        readonly JObject owner; public string Name { get; }
        public JProperty(JObject o, string name) { owner = o; Name = name; }
        public JToken Value { get => owner[Name]; set => owner[Name] = value; }
    }

    public sealed class JObject : JToken
    {
        readonly List<string> keys = new List<string>(); readonly Dictionary<string, JToken> map = new Dictionary<string, JToken>();
        public override JTokenType Type => JTokenType.Object;
        public override JToken this[string key] { get => map.TryGetValue(key, out var v) ? v : null; set { if (!map.ContainsKey(key)) keys.Add(key); map[key] = value; } }
        public List<JProperty> Properties() { var l = new List<JProperty>(keys.Count); foreach (var k in keys) l.Add(new JProperty(this, k)); return l; }
        public new static JObject Parse(string s) => JToken.Parse(s) as JObject ?? throw new JsonException("ждали объект");
    }

    public sealed class JArray : JToken, IEnumerable<JToken>
    {
        readonly List<JToken> items = new List<JToken>();
        public JArray(params JToken[] a) { items.AddRange(a); }
        public override JTokenType Type => JTokenType.Array;
        public int Count => items.Count;
        public override JToken this[int i] { get => items[i]; set => items[i] = value; }
        public void Add(JToken t) => items.Add(t);
        public IEnumerator<JToken> GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => items.GetEnumerator();
        public new static JArray Parse(string s) => JToken.Parse(s) as JArray ?? throw new JsonException("ждали список");
    }

    sealed class JsonReader
    {
        readonly string s; int i;
        public JsonReader(string text) { s = text ?? ""; if (s.Length > 0 && s[0] == '\uFEFF') i = 1; }

        public JToken Root() { var t = Value(0); Space(); if (i < s.Length) throw Bad(); return t; }
        JsonException Bad() => new JsonException("ошибка JSON в позиции " + i);
        void Space() { while (i < s.Length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t')) i++; }
        char Peek() { Space(); return i < s.Length ? s[i] : throw Bad(); }
        void Eat(char c) { if (Peek() != c) throw Bad(); i++; }
        void Word(string w) { if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) throw Bad(); i += w.Length; }

        JToken Value(int depth)
        {
            if (depth > 100) throw Bad();
            char c = Peek();
            if (c == '{')
            {
                var o = new JObject(); i++; if (Peek() == '}') { i++; return o; }
                for (; ; ) { if (Peek() != '"') throw Bad(); var k = Str(); Eat(':'); o[k] = Value(depth + 1); if (Peek() == ',') { i++; continue; } Eat('}'); return o; }
            }
            if (c == '[')
            {
                var a = new JArray(); i++; if (Peek() == ']') { i++; return a; }
                for (; ; ) { a.Add(Value(depth + 1)); if (Peek() == ',') { i++; continue; } Eat(']'); return a; }
            }
            if (c == '"') return new JValue(Str());
            if (c == 't') { Word("true"); return new JValue(true); }
            if (c == 'f') { Word("false"); return new JValue(false); }
            if (c == 'n') { Word("null"); return null; }
            int from = i; while (i < s.Length && (s[i] >= '0' && s[i] <= '9' || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) i++;
            var raw = s.Substring(from, i - from);
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? JValue.Number(raw) : throw Bad();
        }

        string Str()
        {
            var sb = new StringBuilder(); i++;
            for (; ; )
            {
                if (i >= s.Length) throw Bad();
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw Bad();
                switch (c = s[i++])
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int u)) throw Bad();
                        sb.Append((char)u); i += 4; break;
                    case '"': case '\\': case '/': sb.Append(c); break;
                    default: throw Bad();
                }
            }
        }
    }

    /// <summary>JSON ↔ классы с публичными полями (строки, числа, bool, списки, массивы, словари со строковым ключом, вложенные классы).</summary>
    public static class Json
    {
        public static T Parse<T>(string s) => (T)To(JToken.Parse(s), typeof(T));
        public static string Save(object o) { var sb = new StringBuilder(); Write(sb, o); return sb.ToString(); }

        /// <summary>Пишет в готовый объект только те поля, что есть в JSON.</summary>
        public static void Populate(JObject o, object target)
        {
            foreach (var p in o.Properties())
            {
                var f = target.GetType().GetField(p.Name, BindingFlags.Public | BindingFlags.Instance); if (f == null || Skip(f)) continue;
                var v = p.Value; if (v == null && f.FieldType.IsValueType && Nullable.GetUnderlyingType(f.FieldType) == null) continue;
                f.SetValue(target, To(v, f.FieldType));
            }
        }

        static bool Skip(FieldInfo f) => typeof(Delegate).IsAssignableFrom(f.FieldType);

        public static object To(JToken t, Type type)
        {
            if (t == null) return null;
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (typeof(JToken).IsAssignableFrom(type)) return type.IsInstanceOfType(t) ? t : throw new JsonException("ждали " + type.Name);
            if (type == typeof(string)) return (string)t;
            if (type == typeof(int)) return (int)t;
            if (type == typeof(long)) return (long)t;
            if (type == typeof(double)) return (double)t;
            if (type == typeof(float)) return (float)t;
            if (type == typeof(bool)) return (bool)t;
            if (type.IsArray)
            {
                var a = Arr(t); var e = type.GetElementType(); var r = Array.CreateInstance(e, a.Count);
                for (int i = 0; i < a.Count; i++) r.SetValue(To(a[i], e), i);
                return r;
            }
            var made = Activator.CreateInstance(type);
            if (made is IList list) { var e = type.GetGenericArguments()[0]; foreach (var x in Arr(t)) list.Add(To(x, e)); return made; }
            var o = t as JObject ?? throw new JsonException("ждали объект для " + type.Name);
            if (made is IDictionary dict) { var e = type.GetGenericArguments()[1]; foreach (var p in o.Properties()) dict[p.Name] = To(p.Value, e); return made; }
            Populate(o, made); return made;
        }
        static JArray Arr(JToken t) => t as JArray ?? throw new JsonException("ждали список");

        internal static void Write(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); return;
                case string s: Quote(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case int n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); return;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); return;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); return;
                case float f: sb.Append(f.ToString("R", CultureInfo.InvariantCulture)); return;
                case JValue j: if (j.Type == JTokenType.String) Quote(sb, j.Text); else sb.Append(j.Type == JTokenType.Boolean ? (j.Bool ? "true" : "false") : j.Text); return;
                case JObject o: { sb.Append('{'); bool any = false; foreach (var p in o.Properties()) Pair(sb, ref any, p.Name, p.Value); sb.Append('}'); return; }
                case IDictionary dict: { sb.Append('{'); bool any = false; foreach (DictionaryEntry e in dict) Pair(sb, ref any, (string)e.Key, e.Value); sb.Append('}'); return; }
                case IEnumerable list: { sb.Append('['); bool any = false; foreach (var x in list) { if (any) sb.Append(','); any = true; Write(sb, x); } sb.Append(']'); return; }
            }
            sb.Append('{'); bool some = false;
            foreach (var f in v.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)) { if (Skip(f)) continue; var x = f.GetValue(v); if (x != null) Pair(sb, ref some, f.Name, x); }
            sb.Append('}');
        }
        static void Pair(StringBuilder sb, ref bool any, string k, object v) { if (any) sb.Append(','); any = true; Quote(sb, k); sb.Append(':'); Write(sb, v); }

        static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            sb.Append('"');
        }
    }
}
