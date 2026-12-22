using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Keepers.Core;
using Keepers.Tests;

/// <summary>Инструменты без Unity: баланс, эталоны, проверка текстов, замер скорости логики.</summary>
static class Program
{
    const int Ok = 0, Failed = 1;
    const long SimSeed = 7;

    static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
    static string StringsFile => Path.Combine(Root, "Assets/Resources/Localization/strings.csv");
    static string GoldensFile => Path.Combine(Root, "Tools~/parity/goldens.txt");

    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Loc.Load(File.ReadAllText(StringsFile));
        if (Environment.GetEnvironmentVariable("LANG_CODE") is string lang) Loc.SetLang(lang);
        // KEEPERS_DATA подставляет другой файл уровней: так удобно пробовать баланс, не трогая игру.
        string data = Environment.GetEnvironmentVariable("KEEPERS_DATA") ?? Path.Combine(Root, "Assets/Resources/Data/game-data.json");
        Db.D = GameData.FromJson(File.ReadAllText(data));

        string track = args.ElementAtOrDefault(1) ?? "chapter1";
        int count = int.TryParse(args.ElementAtOrDefault(2), out int n) ? n : 200;
        switch (args.FirstOrDefault())
        {
            case "campaign": return Campaign(track, count);
            case "sim": return Levels(track, count, args.Contains("novice"));
            case "golden": File.WriteAllLines(GoldensFile, Goldens.PlayAll()); return Ok;
            case "parity": return Parity();
            case "loc": return LocCheck();
            case "bench": return Bench();
        }
        Console.WriteLine("campaign <глава|all> <боёв> · sim <глава> <боёв> [novice] · golden · parity · loc · bench");
        return Failed;
    }

    static int Campaign(string track, int count)
    {
        foreach (var id in track == "all" ? Db.D.Chapters.Select(c => c.id) : new[] { track })
        {
            Console.WriteLine(id + ": победа с 1-й попытки (цель) · попыток · здоровье на входе → выходе · гибель · ранены · ходов осталось · навыков");
            foreach (var r in Sim.Campaign(id, count, SimSeed))
                Console.WriteLine($"{r.level,2} {r.name,-30} {r.first * 100,4:0}% ({Db.D.Track(id)[r.level - 1].target})  {r.tries:0.0}  {r.hpIn,3:0} → {r.hpOut,3:0}  "
                                  + $"гибель {r.dead * 100,3:0}%  раны {r.wounds:0.0}  ходы {r.left:0.0}  нав {r.skills:0.0}  звёзды {r.stars:0.0}");
        }
        return Ok;
    }

    static int Levels(string track, int count, bool novice)
    {
        foreach (var r in Sim.Chapter(track, count, SimSeed, novice))
            Console.WriteLine($"{r.level,2} {r.name,-28} {r.rate * 100,5:0}%  ходов осталось {r.left:0.0}");
        return Ok;
    }

    static int Parity()
    {
        var expected = File.ReadAllLines(GoldensFile); var actual = Goldens.PlayAll();
        var different = Enumerable.Range(0, Math.Max(expected.Length, actual.Count))
            .Where(i => expected.ElementAtOrDefault(i) != actual.ElementAtOrDefault(i)).ToList();
        foreach (int i in different.Take(5)) Console.WriteLine($"было  {expected.ElementAtOrDefault(i)}\nстало {actual.ElementAtOrDefault(i)}");
        Console.WriteLine($"Эталоны: изменились {different.Count} из {actual.Count}");
        return different.Count == 0 ? Ok : Failed;
    }

    /// <summary>Сколько времени и памяти стоит одно действие игрока: ход, умение или Реликвия.</summary>
    static int Bench()
    {
        const int warmup = 2, fights = 5;
        foreach (var chapter in Db.D.Chapters)
        {
            double total = 0, worst = 0; long bytes = 0; int actions = 0;
            for (int level = 0; level < Db.D.Track(chapter.id).Count; level++)
                for (int k = -warmup; k < fights; k++)
                {
                    var battle = new Battle(Battle.NewRun(null, chapter.id, level), new Upgrades(), new Rng(k + 100));
                    while (battle.status == "play" && Bot.BestMove(battle) is (Cell a, Cell b))
                    {
                        long memory = GC.GetAllocatedBytesForCurrentThread(), start = Stopwatch.GetTimestamp();
                        battle.Swap(a, b);
                        double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                        if (k < 0) continue;
                        total += ms; worst = Math.Max(worst, ms); bytes += GC.GetAllocatedBytesForCurrentThread() - memory; actions++;
                    }
                }
            Console.WriteLine($"{chapter.id}: ход {total / actions:0.000} мс, худший {worst:0.00} мс, {bytes / actions / 1024.0:0.0} КБ памяти, ходов {actions}");
        }
        var watch = Stopwatch.StartNew(); Goldens.PlayAll();
        Console.WriteLine($"Все эталонные бои: {watch.Elapsed.TotalSeconds:0.0} с");
        return Ok;
    }

    /// <summary>Ключи из кода есть в таблице, во всех языках одинаковые {0} {1}, английский заполнен.</summary>
    static int LocCheck()
    {
        var rows = Loc.ParseCsv(File.ReadAllText(StringsFile)); var head = rows[0];
        var keys = new HashSet<string>(); var problems = new List<string>();
        foreach (var row in rows.Skip(1).Where(r => r[0] != "_readme"))
        {
            if (!keys.Add(row[0])) problems.Add("дубль " + row[0]);
            // Лишняя «;» в тексте без кавычек сдвигает столбцы: на русском появится обрывок английского.
            if (row.Count != head.Count) problems.Add($"столбцов {row.Count} вместо {head.Count}: {row[0]}");
            if (row[1] == "") problems.Add("пусто en: " + row[0]);
            for (int c = 2; c < head.Count - 1 && c < row.Count; c++)
                if (row[c] != "" && Placeholders(row[c]) != Placeholders(row[1])) problems.Add($"{{}} не совпадают: {row[0]} [{head[c]}]");
        }
        var source = string.Join("\n", Directory.GetFiles(Path.Combine(Root, "Assets/Scripts"), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
        foreach (string pattern in new[] { @"Loc\.T\(""([a-z0-9_.]+)""", @"""((?:hero|msg|elem|reason|ui)\.[a-z0-9_.]+)""" })
            problems.AddRange(Regex.Matches(source, pattern).Select(m => m.Groups[1].Value).Where(k => !keys.Contains(k) && !k.EndsWith(".")).Distinct().Select(k => "нет ключа: " + k));
        problems.ForEach(Console.WriteLine);
        Console.WriteLine($"Таблица: {keys.Count} ключей, языки {string.Join(", ", Loc.Langs)}, проблем {problems.Count}");
        return problems.Count == 0 ? Ok : Failed;
    }

    static string Placeholders(string text) => string.Join(",", Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Distinct().OrderBy(x => x));
}
