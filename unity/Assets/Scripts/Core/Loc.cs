using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Keepers.Core
{
    /// <summary>
    /// Тексты игры на нескольких языках. Источник — таблица Resources/Localization/strings.csv
    /// (открывается в Excel): первый столбец key, дальше по столбцу на язык (en, ru, uk, …), последний — note.
    /// Новый язык = новый столбец, код его менять не нужно. Пустая ячейка берётся из en.
    /// Ключи данных (data.*) — путь в game-data.json, например data.heroes.ranger.name.
    /// </summary>
    public static class Loc
    {
        public const string Default = "en";
        static readonly Dictionary<string, Dictionary<string, string>> table = new Dictionary<string, Dictionary<string, string>>();
        public static readonly List<string> Langs = new List<string>();
        public static string Lang { get; private set; } = Default;
        public static bool Loaded => table.Count > 0;

        /// <summary>Название языка для настроек: строка lang.name таблицы, каждый язык на самом себе.</summary>
        public static string LangName(string code) => table.TryGetValue("lang.name", out var d) && d.TryGetValue(code, out var s) ? s : code;

        public static void Load(string csv)
        {
            table.Clear(); Langs.Clear();
            var rows = ParseCsv(csv);
            if (rows.Count == 0) return;
            var head = rows[0];
            for (int c = 1; c < head.Count; c++) if (head[c].Trim() != "note" && head[c].Trim() != "") Langs.Add(head[c].Trim());
            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r]; if (row.Count == 0 || string.IsNullOrWhiteSpace(row[0])) continue;
                var d = new Dictionary<string, string>();
                // Excel превращает «+5…» в формулу, поэтому такие ячейки пишутся с апострофом: '+5. Апостроф срезаем.
                for (int c = 1; c < head.Count && c < row.Count; c++) if (row[c] != "") d[head[c].Trim()] = row[c].StartsWith("'") ? row[c].Substring(1) : row[c];
                table[row[0].Trim()] = d;
            }
            if (!Langs.Contains(Lang)) Lang = Langs.Contains(Default) ? Default : Langs.Count > 0 ? Langs[0] : Default;
        }

        public static void SetLang(string code) { if (Langs.Contains(code)) Lang = code; }

        public static bool Has(string key) => table.ContainsKey(key);

        /// <summary>Текст по ключу на текущем языке. Аргументы подставляются в {0}, {1}…</summary>
        public static string T(string key, params object[] args)
        {
            string s = Raw(key) ?? key;
            if (args == null || args.Length == 0) return s;
            try { return string.Format(CultureInfo.InvariantCulture, s, args); } catch (FormatException) { return s; }
        }

        static string Raw(string key)
        {
            if (!table.TryGetValue(key, out var d)) return null;
            if (d.TryGetValue(Lang, out var s)) return s;
            if (d.TryGetValue(Default, out s)) return s;
            foreach (var v in d.Values) return v;
            return null;
        }

        /// <summary>Подменяет тексты в game-data.json на текущий язык (ключ data.путь, элементы массивов с id — по id).</summary>
        public static void Localize(JToken t, string path = "data")
        {
            if (!Loaded) return;
            if (t is JObject o)
                foreach (var p in o.Properties()) { if (p.Value.Type == JTokenType.String) Swap(p, path + "." + p.Name); else Localize(p.Value, path + "." + p.Name); }
            else if (t is JArray a)
                for (int i = 0; i < a.Count; i++)
                {
                    var seg = a[i] is JObject e && e["id"]?.Type == JTokenType.String ? (string)e["id"] : i.ToString(CultureInfo.InvariantCulture);
                    if (a[i].Type == JTokenType.String) { var s = Raw(path + "." + seg); if (s != null) a[i] = s; }
                    else Localize(a[i], path + "." + seg);
                }
        }

        static void Swap(JProperty p, string key) { var s = Raw(key); if (s != null) p.Value = s; }

        /// <summary>CSV по RFC 4180: кавычки, переносы строк внутри ячеек, BOM от Excel.</summary>
        public static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>(); var row = new List<string>(); var cell = new StringBuilder();
            bool q = false; int i = 0;
            if (text.Length > 0 && text[0] == '\uFEFF') i = 1;
            char sep = DetectSep(text);
            for (; i < text.Length; i++)
            {
                char ch = text[i];
                if (q)
                {
                    if (ch == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } else q = false; }
                    else cell.Append(ch);
                }
                else if (ch == '"') q = true;
                else if (ch == sep) { row.Add(cell.ToString()); cell.Clear(); }
                else if (ch == '\r') { }
                else if (ch == '\n') { row.Add(cell.ToString()); cell.Clear(); rows.Add(row); row = new List<string>(); }
                else cell.Append(ch);
            }
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }

        // Excel с русской или украинской локалью сохраняет CSV через «;», а копия из таблицы — через Tab: понимаем все три.
        static char DetectSep(string text)
        {
            int nl = text.IndexOf('\n'); var head = nl > 0 ? text.Substring(0, nl) : text;
            int sc = head.Split(';').Length, cc = head.Split(',').Length, tc = head.Split('\t').Length;
            return tc > sc && tc > cc ? '\t' : sc > cc ? ';' : ',';
        }
    }
}
