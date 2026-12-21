using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Жадный бот и «бот-новичок» для проверки баланса (Bot из core.js, режим cc).</summary>
    public static class Bot
    {
        static readonly int[][] DIRS = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
        static readonly int[][] FWD = { new[] { 1, 0 }, new[] { 0, 1 } };

        public static double ScoreSwap(Battle b, Cell a, Cell c)
        {
            var t1 = b.board[a.y, a.x]; var t2 = b.board[c.y, c.x];
            if (t1.sp != null && t2.sp != null) return 40;
            if (t1.sp == "star" || t2.sp == "star") return 30;
            b.SwapRaw(a.x, a.y, c.x, c.y);
            var runs = b.FindRuns();
            double s = 0;
            if (runs.Count > 0)
            {
                var order = new List<Cell>(); var seen = new HashSet<int>();
                foreach (var r in runs)
                {
                    foreach (var p in r.cells) if (seen.Add(p.y * 64 + p.x)) order.Add(p);
                    s += r.cells.Count >= 5 ? 14 : r.cells.Count == 4 ? 6 : 0;
                }
                s += order.Count;
                if (runs.Count > 1) s += 6;
                foreach (var p in order)
                {
                    int x = p.x, y = p.y; var t = b.board[y, x];
                    if (t.sp != null) s += 8;
                    if (b.L.goal == "ice" && t.ice > 0) s += 4;
                    if (b.shadow[y, x]) s += b.L.goal == "shadow" ? 8 : 4;
                    if (t.mine > 0) s += 6 + System.Math.Max(0, 4 - t.mine) * 4;
                    if (b.web[y, x] > 0) s += 1;
                    s += b.Mult(t.c) - 1;
                    foreach (var d in DIRS)
                    {
                        int nx = x + d[0], ny = y + d[1];
                        if (!b.Inside(nx, ny)) continue;
                        var u = b.board[ny, nx];
                        if (b.Hard(nx, ny)) s += u != null && (u.pot > 0 || u.heart > 0) ? 5 : 2;
                        if (b.L.goal == "ice" && u != null && u.ice > 0) s += 4;
                    }
                    if (b.L.goal == "rocks") for (int yy = 0; yy < y; yy++) if (b.board[yy, x] != null && b.board[yy, x].rock > 0) s += 5;
                    s += (double)y / b.H;
                }
            }
            b.SwapRaw(a.x, a.y, c.x, c.y);
            return runs.Count > 0 ? s : 0;
        }

        public static (Cell, Cell)? BestMove(Battle b)
        {
            (Cell, Cell)? best = null; double bestS = 0;
            for (int y = 0; y < b.H; y++) for (int x = 0; x < b.W; x++) foreach (var d in FWD)
                    {
                        var a = new Cell(x, y); var c = new Cell(x + d[0], y + d[1]);
                        if (b.CanSwap(a, c) != null) continue;
                        double s = ScoreSwap(b, a, c);
                        if (s > bestS) { bestS = s; best = (a, c); }
                    }
            return best;
        }

        /// <summary>Как играет обычный человек: в части ходов любое совпадение, иначе одно из трёх лучших.</summary>
        public static (Cell, Cell)? NoviceMove(Battle b, Rng rand = null)
        {
            var all = new List<(double s, Cell a, Cell c)>();
            for (int y = 0; y < b.H; y++) for (int x = 0; x < b.W; x++) foreach (var d in FWD)
                    {
                        var a = new Cell(x, y); var c = new Cell(x + d[0], y + d[1]);
                        if (b.CanSwap(a, c) != null) continue;
                        double s = ScoreSwap(b, a, c);
                        if (s > 0) all.Add((s, a, c));
                    }
            if (all.Count == 0) return null;
            var r = rand ?? b.rand;
            if (r.Next() < Db.R.noviceRandom) { var m = all[r.Int(all.Count)]; return (m.a, m.c); }
            var sorted = all.OrderByDescending(m => m.s).ToList();   // устойчивая сортировка, как Array.sort в JS
            var k = sorted[r.Int(System.Math.Min(3, sorted.Count))]; return (k.a, k.c);
        }

        /// <summary>Один бой до конца.</summary>
        public static bool PlayBattle(Battle b, bool useRelic = true, bool novice = false)
        {
            int guard = 0;
            while (b.status == "play" && guard++ < 200)
            {
                for (int i = 0; i < 5; i++)
                {
                    if (b.charge[i] < b.Need(i)) continue;
                    // Лечение приберегают, пока отряд цел (кроме уровней, где Джессика нужна против Тени).
                    if (i == 3 && b.party > b.maxP * (novice ? 0.8 : 0.7) && b.ShadowCount() < (b.L.goal == "shadow" ? 1 : 4)) continue;
                    b.UseHero(i); Battle.TraceHook?.Invoke("useHero", "[" + i + "]");
                }
                if (b.status != "play") break;
                if (useRelic && b.relic >= 100)
                {
                    bool ok = novice || (b.cfg.relic == "health" ? b.party > 45 : (b.run.whisper < 3 || b.foeHp > b.foeMax * 0.5));
                    if (ok) { b.UseRelic(); Battle.TraceHook?.Invoke("useRelic", "[]"); if (b.status != "play") break; }
                }
                var m = novice ? NoviceMove(b) : BestMove(b);
                if (m == null) { b.Shuffle(); continue; }
                b.Swap(m.Value.Item1, m.Value.Item2); Battle.TraceHook?.Invoke("swap", $"[[{m.Value.Item1.x},{m.Value.Item1.y}],[{m.Value.Item2.x},{m.Value.Item2.y}]]");
            }
            return b.status == "win";
        }
    }

    /// <summary>Симуляции баланса.</summary>
    public static class Sim
    {
        public sealed class StepResult { public int level; public string name; public double first, tries, hpIn, hpOut, dead, wounds, left, skills; }

        /// <summary>
        /// Глава подряд, как у живого игрока: здоровье переходит между уровнями, медь тратится на самый дешёвый навык,
        /// после поражения уровень повторяется (не больше maxTries раз). first — доля побед с первой попытки.
        /// </summary>
        public static List<StepResult> Campaign(string track, int n, long seed, bool novice = true, int maxTries = 8)
        {
            var levels = Db.D.Track(track); var o = levels.Select((l, i) => new StepResult { level = i + 1, name = l.name }).ToList();
            for (int k = 0; k < n; k++)
            {
                var m = Meta.New();
                foreach (var c in Db.D.Chapters) { if (c.id == track) break; m.PassUntil(c.id, Meta.Count(c.id)); m.embers += Db.D.Track(c.id).Sum(l => l.embers + Db.R.avgFinale); }
                for (int i = 0; i < levels.Count; i++)
                {
                    for (; ; ) { int h = Array.IndexOf(m.skills, m.skills.Min()); if (!m.BuySkill(h)) break; }
                    var s = o[i]; s.skills += m.skills.Sum(); int t = 0; bool win = false;
                    while (!win && t < maxTries)
                    {
                        var r = m.StartLevel(track, i); var b = m.NewBattle(r, new Rng(seed + k * 7919 + i * 101 + t)); if (t == 0) s.hpIn += b.party;
                        win = Bot.PlayBattle(b, true, novice); t++;
                        if (t == 1) { s.wounds += b.woundTurns / (double)Math.Max(1, b.turns); if (win) { s.first++; s.left += b.moves; s.hpOut += b.party; } else if (b.party <= 0) s.dead++; }
                        if (win) m.Win(r, b, 1); else m.Lose(r, b, 1);
                    }
                    s.tries += t; if (!win) m.PassUntil(track, i + 1);
                }
            }
            foreach (var s in o) { s.left /= Math.Max(1, s.first); s.hpOut /= Math.Max(1, s.first); s.first /= n; s.tries /= n; s.hpIn /= n; s.dead /= n; s.wounds /= n; s.skills /= n; }
            return o;
        }

        public sealed class LevelResult { public int level; public string name; public double rate, left; }

        public static List<LevelResult> Chapter(string track, int n, long seed, bool novice = false, bool help = false, int[] only = null, Upgrades up = null)
        {
            var levels = Db.D.Track(track); var outp = new List<LevelResult>();
            for (int level = 0; level < levels.Count; level++)
            {
                if (only != null && !only.Contains(level)) { outp.Add(null); continue; }
                int wins = 0; double left = 0;
                for (int k = 0; k < n; k++)
                {
                    var run = Battle.NewRun(null, track, level);
                    var b = new Battle(run, up ?? new Upgrades(), new Rng(seed + level * 1000 + k));
                    if (help) b.GiveHelp();
                    if (Bot.PlayBattle(b, true, novice)) { wins++; left += b.moves; }
                }
                outp.Add(new LevelResult { level = level + 1, name = levels[level].name, rate = (double)wins / n, left = wins > 0 ? left / wins : 0 });
            }
            return outp;
        }
    }
}
