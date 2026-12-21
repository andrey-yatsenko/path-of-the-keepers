using System.Linq;
using System.Text.RegularExpressions;
using Keepers.Core;
using NUnit.Framework;
using UnityEngine;

namespace Keepers.Tests
{
    /// <summary>Таблица текстов (Resources/Localization/strings.csv) после правок в Excel: без дублей, без пустого английского, одинаковые {0} {1} во всех языках.</summary>
    public class LocTests
    {
        [Test]
        public void StringsTableIsConsistent()
        {
            var rows = Loc.ParseCsv(Resources.Load<TextAsset>("Localization/strings").text);
            var head = rows[0]; var ph = new Regex(@"\{\d+\}");
            string Ph(string s) => string.Join(",", ph.Matches(s).Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x));
            var keys = new System.Collections.Generic.HashSet<string>(); var problems = new System.Collections.Generic.List<string>();
            foreach (var row in rows.Skip(1))
            {
                if (row.Count == 0 || row[0] == "" || row[0] == "_readme") continue;
                if (!keys.Add(row[0])) problems.Add("duplicate " + row[0]);
                if (row.Count < 2 || row[1] == "") { problems.Add("empty en " + row[0]); continue; }
                for (int c = 2; c < head.Count && c < row.Count; c++)
                    if (head[c] != "note" && row[c] != "" && Ph(row[c]) != Ph(row[1])) problems.Add($"placeholders differ {row[0]} [{head[c]}]");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void BrokenPlaceholderDoesNotThrow()
        {
            Loc.Load("key;en\nx;Damage {0} {");
            Assert.DoesNotThrow(() => Loc.T("x", 5));
            Loc.Load(Resources.Load<TextAsset>("Localization/strings").text);
        }
    }
}
