using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Keepers.Core;

namespace Keepers.Tests
{
    /// <summary>
    /// Эталонные бои: бот играет каждый уровень с фиксированными сидами, строка описывает исход и все шаги анимации.
    /// Совпадение строк значит, что правка кода не изменила правила.
    /// </summary>
    public static class Goldens
    {
        const int SeedsPerVariant = 6;

        sealed class Variant
        {
            public string name;
            public bool novice, help;
            public int[] skills = new int[5];
        }

        static readonly Variant[] Variants =
        {
            new Variant { name = "greedy" },
            new Variant { name = "novice", novice = true },
            new Variant { name = "help", novice = true, help = true },
            new Variant { name = "skills", skills = new[] { 3, 2, 3, 3, 3 } },
        };

        /// <summary>Все бои, по строке на бой, в постоянном порядке.</summary>
        public static List<string> PlayAll()
        {
            var lines = new List<string>();
            foreach (var track in Db.D.Tracks.Keys)
                for (int level = 0; level < Db.D.Track(track).Count; level++)
                    foreach (var variant in Variants)
                        for (int k = 0; k < SeedsPerVariant; k++)
                            lines.Add(Play(track, level, variant, 1000 + level * 100 + k));
            return lines;
        }

        static string Play(string track, int level, Variant variant, long seed)
        {
            var run = Battle.NewRun(null, track == "levels" ? null : track, level);
            var battle = new Battle(run, new Upgrades { sk = variant.skills }, new Rng(seed));
            if (variant.help) battle.GiveHelp();
            var digest = new Digest();
            digest.Add(battle.TakeSnapshot());
            Bot.PlayBattle(battle, true, variant.novice, digest.Add);
            digest.Add(battle.TakeSnapshot());
            return string.Join(" ", track, level + 1, variant.name, seed, battle.status,
                "hp=" + Digest.Num(battle.foeHp), "moves=" + battle.moves, "party=" + battle.party, "relic=" + Digest.Num(battle.relic), digest);
        }

        /// <summary>Хеш FNV-1a от всего, что бой отдаёт экрану.</summary>
        sealed class Digest
        {
            ulong hash = 14695981039346656037;

            public static string Num(double v) => Math.Round(v, 4).ToString(CultureInfo.InvariantCulture);
            public override string ToString() => hash.ToString("x16");

            void Add(string text)
            {
                foreach (char ch in text) hash = unchecked((hash ^ ch) * 1099511628211);
            }

            public void Add(ActionResult result)
            {
                if (result == null) { Add("null"); return; }
                Add($"{result.ok} {result.reason} {result.msgs.Count} {string.Join(",", result.hits.Select(Num))}");
                foreach (var step in result.steps) Add(step);
            }

            void Add(Step s)
            {
                Add($"{string.Join(",", s.pop)}|{Num(s.dmg)}|{Num(s.wk)}|{s.cascade}|{s.convert}|{string.Join(" ", s.dropped)}");
                Add(string.Join(" ", s.cracked.Select(c => $"{c.kind}{c.x},{c.y}:{c.left}")));
                Add(string.Join(" ", s.fx.Select(f => $"{f.sp}{f.x},{f.y},{f.c}:{f.a},{f.b},{f.tx},{f.ty},{f.dx},{f.dy}")));
                Add(string.Join(" ", s.elemFx.Select(e => e.c)));
                Add(s.snap);
            }

            public void Add(Snapshot s)
            {
                for (int y = 0; y < s.board.GetLength(0); y++)
                    for (int x = 0; x < s.board.GetLength(1); x++)
                    {
                        var t = s.board[y, x];
                        Add(t == null ? "_" : $"{t.id},{t.c},{t.sp},{t.ice},{t.rock},{t.pot},{t.heart},{t.bone},{t.mine},{t.root}");
                        Add(s.shadow[y, x] + " " + s.web[y, x]);
                    }
                Add(string.Join(",", s.spawn.OrderBy(p => p.Key).Select(p => p.Key + ">" + p.Value)));
                Add(string.Join(",", s.made.OrderBy(p => p.Key).Select(p => p.Key + ">" + p.Value)));
            }
        }
    }
}
