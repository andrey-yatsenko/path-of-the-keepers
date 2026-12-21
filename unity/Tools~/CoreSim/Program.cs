using System;
using System.IO;
using System.Linq;
using Keepers.Core;

static class Program
{
    static int Main(string[] args)
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        Loc.Load(File.ReadAllText(Path.Combine(root, "Assets/Resources/Localization/strings.csv")));
        if (Environment.GetEnvironmentVariable("LANG_CODE") is string lc) Loc.SetLang(lc);
        Db.D = GameData.FromJson(File.ReadAllText(Environment.GetEnvironmentVariable("KEEPERS_DATA") ?? Path.Combine(root, "Assets/Resources/Data/game-data.json")));
        string mode = args.Length > 0 ? args[0] : "sim";
        if (mode == "sim")
        {
            string track = args.Length > 1 ? args[1] : "chapter1";
            int n = args.Length > 2 ? int.Parse(args[2]) : 40;
            bool novice = args.Length > 3 && args[3] == "novice";
            foreach (var r in Sim.Chapter(track, n, 7, novice))
                Console.WriteLine($"{r.level,2} {r.name,-28} {r.rate * 100,5:0}%  ходов осталось {r.left:0.0}");
            return 0;
        }
        if (mode == "campaign")
        {
            int n = args.Length > 2 ? int.Parse(args[2]) : 200;
            foreach (var t in args.Length > 1 && args[1] != "all" ? new[] { args[1] } : Db.D.Chapters.Select(c => c.id).ToArray())
            {
                Console.WriteLine(t + ": победа с 1-й попытки (цель) · попыток · здоровье на входе → выходе · гибель · ранены · ходов осталось · навыков");
                foreach (var r in Sim.Campaign(t, n, 7)) Console.WriteLine($"{r.level,2} {r.name,-30} {r.first * 100,4:0}% ({Db.D.Track(t)[r.level - 1].target})  {r.tries:0.0}  {r.hpIn,3:0} → {r.hpOut,3:0}  гибель {r.dead * 100,3:0}%  раны {r.wounds:0.0}  ходы {r.left:0.0}  нав {r.skills:0.0}");
            }
            return 0;
        }
        if (mode == "golden") return Golden(Path.Combine(root, "Tools~/parity/goldens.json"));
        if (mode == "step1")
        {
            var run = Battle.NewRun(null, null, 1); var b = new Battle(run, new Upgrades(), new Rng(1101));
            var r = b.Swap(new Cell(3, 3), new Cell(3, 4));
            foreach (var st in r.steps)
            {
                var rows = new System.Collections.Generic.List<string>();
                for (int y = 0; y < b.H; y++) { var c = new System.Collections.Generic.List<string>(); for (int x = 0; x < b.W; x++) { var t = st.snap.board[y, x]; c.Add(t == null ? "_" : t.c + (t.sp != null ? t.sp.Substring(0, 1) : "")); } rows.Add(string.Join(",", c)); }
                Console.WriteLine($"{st.pop.Count} {st.dmg} {st.cascade} {string.Join(" ", st.fx.Select(f => f.sp + f.x + f.y + ">" + f.tx + f.ty))} [{string.Join(",", st.pop)}] {string.Join("/", rows)}");
            }
            return 0;
        }
        if (mode == "trace") { Trace(args); return 0; }
        if (mode == "loc") return LocCheck(root);
        if (mode == "parity") return Parity(Path.Combine(root, "Tools~/parity/goldens.json"), args.Length > 1 && args[1] == "-v");
        return 1;
    }

    static string Board(Battle b, bool first)
    {
        var rows = new System.Collections.Generic.List<string>();
        for (int y = 0; y < b.H; y++)
        {
            var cells = new System.Collections.Generic.List<string>();
            for (int x = 0; x < b.W; x++)
            {
                var t = b.board[y, x];
                cells.Add(first ? (t == null ? "-9" : t.c.ToString()) : t == null ? "_" : t.c + (t.sp != null ? t.sp.Substring(0, 1) : ""));
            }
            rows.Add(string.Join(first ? "" : ",", cells));
        }
        return string.Join("/", rows);
    }

    // Новые эталоны: снимок боёв текущих правил. Запускать только после осознанной правки правил или уровней.
    static int Golden(string file)
    {
        var o = new Newtonsoft.Json.Linq.JArray();
        var variants = new (string name, bool novice, bool help, int[] sk)[] { ("greedy", false, false, new int[5]), ("novice", true, false, new int[5]), ("help", true, true, new int[5]), ("skills", false, false, new[] { 3, 2, 3, 3, 3 }) };
        foreach (var track in Db.D.Tracks.Keys) for (int level = 0; level < Db.D.Track(track).Count; level++)
                foreach (var v in variants) for (int k = 0; k < 6; k++)
                    {
                        long seed = 1000 + level * 100 + k; var run = Battle.NewRun(null, track == "levels" ? null : track, level); var b = new Battle(run, new Upgrades { sk = v.sk }, new Rng(seed));
                        string board0 = Board(b, true); if (v.help) b.GiveHelp(); Bot.PlayBattle(b, true, v.novice);
                        o.Add(new Newtonsoft.Json.Linq.JObject { ["track"] = track, ["level"] = level, ["v"] = v.name, ["seed"] = seed, ["novice"] = v.novice, ["help"] = v.help, ["sk"] = new Newtonsoft.Json.Linq.JArray(v.sk), ["board0"] = board0, ["status"] = b.status, ["foeHp"] = b.foeHp, ["moves"] = b.moves, ["party"] = b.party, ["rocksGot"] = b.rocksGot, ["relic"] = b.relic, ["whisper"] = run.whisper, ["shadow"] = b.ShadowCount(), ["board"] = Board(b, false) });
                    }
        File.WriteAllText(file, o.ToString(Newtonsoft.Json.Formatting.None)); Console.WriteLine($"Эталонов: {o.Count}"); return 0;
    }

    // Сверка с эталонами: тот же сид — тот же бой, до последней руны.
    static int Parity(string file, bool verbose)
    {
        var g = Newtonsoft.Json.Linq.JArray.Parse(File.ReadAllText(file));
        int ok = 0, bad = 0;
        foreach (var e in g)
        {
            string track = (string)e["track"];
            var run = Battle.NewRun(null, track == "levels" ? null : track, (int)e["level"]);
            var up = new Upgrades { sk = e["sk"].ToObject<int[]>() };
            var b = new Battle(run, up, new Rng((long)e["seed"]));
            string b0 = Board(b, true);
            if ((bool)e["help"]) b.GiveHelp();
            Bot.PlayBattle(b, true, (bool)e["novice"]);
            var diffs = new System.Collections.Generic.List<string>();
            void Cmp(string k, object mine, string theirs) { if (mine.ToString() != theirs) diffs.Add($"{k}: C# {mine} / JS {theirs}"); }
            Cmp("board0", b0, (string)e["board0"]);
            Cmp("status", b.status, (string)e["status"]);
            Cmp("foeHp", Num(b.foeHp), Num((double)e["foeHp"]));
            Cmp("moves", b.moves, e["moves"].ToString());
            Cmp("party", b.party, e["party"].ToString());
            Cmp("rocksGot", b.rocksGot, e["rocksGot"].ToString());
            Cmp("relic", Num(b.relic), Num((double)e["relic"]));
            Cmp("whisper", run.whisper, e["whisper"].ToString());
            Cmp("shadow", b.ShadowCount(), e["shadow"].ToString());
            Cmp("board", Board(b, false), (string)e["board"]);
            if (diffs.Count == 0) ok++;
            else { bad++; if (verbose || bad <= 5) Console.WriteLine($"✗ {track} L{(int)e["level"] + 1} {e["v"]} seed {e["seed"]}: " + string.Join("; ", diffs.GetRange(0, Math.Min(3, diffs.Count)))); }
        }
        Console.WriteLine($"Паритет: {ok} совпало, {bad} расходится из {g.Count}");
        return bad == 0 ? 0 : 2;
    }

    static void Trace(string[] a)
    {
        string track = a[1]; var run = Battle.NewRun(null, track == "levels" ? null : track, int.Parse(a[2]));
        var up = new Upgrades { sk = (a.Length > 6 ? a[6] : "00000").Select(ch => ch - '0').ToArray() };
        var b = new Battle(run, up, new Rng(long.Parse(a[3])));
        bool novice = a[4] == "1";
        Battle.TraceHook = (f, arg) => Console.WriteLine($"{f} {arg} {Num(b.foeHp)} {b.moves} {b.party} {b.timer} {Bd(b)}");
        Console.WriteLine("init " + Bd(b));
        if (a[5] == "1") b.GiveHelp();
        Bot.PlayBattle(b, true, novice);
    }
    static string Bd(Battle b)
    {
        var rows = new System.Collections.Generic.List<string>();
        for (int y = 0; y < b.H; y++) { var c = new System.Collections.Generic.List<string>(); for (int x = 0; x < b.W; x++) { var t = b.board[y, x]; c.Add(t == null ? "_" : t.c + (t.sp != null ? t.sp.Substring(0, 1) : "") + (t.ice > 0 ? "i" : "")); } rows.Add(string.Join(",", c)); }
        return string.Join("/", rows) + " sh" + b.ShadowCount();
    }

    // Проверка таблицы текстов: все ключи из кода есть, во всех языках одинаковые {0} {1}, нет пустых строк в en.
    static int LocCheck(string root)
    {
        var rows = Loc.ParseCsv(File.ReadAllText(Path.Combine(root, "Assets/Resources/Localization/strings.csv")));
        var head = rows[0]; int bad = 0; var keys = new System.Collections.Generic.HashSet<string>();
        var ph = new System.Text.RegularExpressions.Regex(@"\{\d+\}");
        for (int r = 1; r < rows.Count; r++)
        {
            var row = rows[r]; if (row[0] == "_readme") continue;
            if (!keys.Add(row[0])) { Console.WriteLine("дубль " + row[0]); bad++; }
            string Ph(string s) => string.Join(",", ph.Matches(s).Select(m => m.Value).Distinct().OrderBy(x => x));
            string en = row[1];
            if (en == "") { Console.WriteLine("пусто en: " + row[0]); bad++; }
            for (int c = 2; c < head.Count - 1 && c < row.Count; c++)
                if (row[c] != "" && Ph(row[c]) != Ph(en)) { Console.WriteLine($"{{}} не совпадают: {row[0]} [{head[c]}]"); bad++; }
        }
        var src = string.Join("\n", Directory.GetFiles(Path.Combine(root, "Assets/Scripts"), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
        foreach (System.Text.RegularExpressions.Match m in new System.Text.RegularExpressions.Regex(@"Loc\.T\(""([a-z0-9_.]+)""").Matches(src))
            if (!keys.Contains(m.Groups[1].Value)) { Console.WriteLine("нет ключа: " + m.Groups[1].Value); bad++; }
        foreach (System.Text.RegularExpressions.Match m in new System.Text.RegularExpressions.Regex(@"""((?:hero|msg|elem|reason|ui)\.[a-z0-9_.]+)""").Matches(src))
            if (!keys.Contains(m.Groups[1].Value)) { Console.WriteLine("нет ключа: " + m.Groups[1].Value); bad++; }
        Console.WriteLine($"Таблица: {keys.Count} ключей, языки {string.Join(", ", Loc.Langs)}, проблем {bad}");
        return bad == 0 ? 0 : 3;
    }

    static string Num(double v) => Math.Round(v, 6).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
