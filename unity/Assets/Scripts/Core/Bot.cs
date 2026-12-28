using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Жадный бот и бот-новичок: проверяют баланс и подсказывают ход игроку.</summary>
    public static class Bot
    {
        const int TurnLimit = 200, NoviceChoices = 3;
        const double SpecialPairScore = 40, StarScore = 30, RockDownScore = 4;

        /// <summary>Насколько хорош обмен. 0 — совпадения нет.</summary>
        public static double ScoreSwap(Battle b, Cell from, Cell to)
        {
            var first = b.board[from.y, from.x]; var second = b.board[to.y, to.x];
            if (b.Rock(from) || b.Rock(to)) return ScoreRock(b, from, to);
            if (first.sp != null && second.sp != null) return SpecialPairScore;
            if (first.sp == Sp.Star || second.sp == Sp.Star) return StarScore;
            return ScoreMatch(b, from, to);
        }

        /// <summary>Совпадение, которое заодно опускает камень, выгоднее обычного.</summary>
        static double ScoreRock(Battle b, Cell from, Cell to)
        {
            double match = ScoreMatch(b, from, to);
            return match > 0 && b.Rock(from) && to.y > from.y ? match + RockDownScore : match;
        }

        static double ScoreMatch(Battle b, Cell from, Cell to)
        {
            b.SwapRaw(from.x, from.y, to.x, to.y);
            double score = b.MakesMatch(from.x, from.y) || b.MakesMatch(to.x, to.y) ? ScoreRuns(b, b.FindRuns()) : 0;
            b.SwapRaw(from.x, from.y, to.x, to.y);
            return score;
        }

        static double ScoreRuns(Battle b, List<Battle.RunLine> runs)
        {
            double score = runs.Count > 1 ? 6 : 0;
            foreach (var r in runs) score += r.cells.Count >= 5 ? 14 : r.cells.Count == 4 ? 6 : 0;
            foreach (var c in runs.SelectMany(r => r.cells).Distinct()) score += ScoreCell(b, c);
            return score;
        }

        static double ScoreCell(Battle b, Cell c)
        {
            var t = b.board[c.y, c.x];
            // Нижние совпадения чаще дают каскад.
            double score = b.Mult(t.c) + (double)c.y / b.H;
            if (t.sp != null) score += 8;
            if (t.ghost) score += 10;
            if (t.fade > 0) score += 3;
            if (b.L.goal == Goal.Collect && t.c == b.L.collect) score += 4;
            if (b.L.heat > 0 && t.c == Rune.Water) score += 1.5;
            if (t.mine > 0) score += 6 + Math.Max(0, 4 - t.mine) * 4;
            if (b.web[c.y, c.x] > 0) score += 1;
            if (b.shadow[c.y, c.x]) score += b.L.goal == Goal.Shadow ? 8 : 4;
            if (b.L.goal == Goal.Ice && t.ice > 0) score += 4;
            if (b.L.goal == Goal.Rocks) for (int y = 0; y < c.y; y++) if (Battle.Obj(b.board[y, c.x]) == Kind.Rock) score += 5;
            foreach (var d in Battle.Dirs)
            {
                var n = c.Step(d);
                if (b.Inside(n.x, n.y) && b.Veiled(n)) score += 1.5;
                if (!b.Inside(n.x, n.y) || !b.Hard(n.x, n.y)) continue;
                var near = b.board[n.y, n.x];
                score += near.pot > 0 || near.heart > 0 ? 5 : 2;
                if (b.L.goal == Goal.Ice && near.ice > 0) score += 4;
            }
            return score;
        }

        /// <summary>Все обмены, которые что-то дают.</summary>
        public static IEnumerable<(double score, Cell from, Cell to)> Moves(Battle b)
        {
            for (int y = 0; y < b.H; y++)
                for (int x = 0; x < b.W; x++)
                    foreach (var to in new[] { new Cell(x + 1, y), new Cell(x, y + 1) })
                    {
                        var from = new Cell(x, y);
                        if (b.CanSwap(from, to) != null) continue;
                        double score = ScoreSwap(b, from, to);
                        if (score > 0) yield return (score, from, to);
                    }
        }

        public static (Cell, Cell)? BestMove(Battle b)
        {
            (double score, Cell from, Cell to) best = default;
            foreach (var move in Moves(b)) if (move.score > best.score) best = move;
            return best.score > 0 ? (best.from, best.to) : ((Cell, Cell)?)null;
        }

        /// <summary>Как играет обычный человек: в части ходов любое совпадение, иначе одно из трёх лучших.</summary>
        public static (Cell, Cell)? NoviceMove(Battle b)
        {
            var moves = Moves(b).ToList();
            if (moves.Count == 0) return null;
            var (_, from, to) = b.rand.Next() < Db.R.noviceRandom
                ? b.rand.Pick(moves)
                : moves.OrderByDescending(m => m.score).ElementAt(b.rand.Int(Math.Min(NoviceChoices, moves.Count)));
            return (from, to);
        }

        /// <summary>Один бой до конца. onAction получает результат каждого действия.</summary>
        public static bool PlayBattle(Battle b, bool useRelic = true, bool novice = false, Action<ActionResult> onAction = null)
        {
            void Act(ActionResult result) => onAction?.Invoke(result);
            for (int turn = 0; b.status == "play" && turn < TurnLimit; turn++)
            {
                for (int hero = 0; hero < Hero.Count; hero++)
                    if (b.InParty(hero) && b.charge[hero] >= b.Need(hero) && (hero != Hero.Jessica || HealNeeded(b, novice))) Act(b.UseHero(hero));
                if (b.status != "play") break;
                if (useRelic && b.relic >= 100 && (novice || b.run.whisper < 3 || b.foeHp > b.foeMax * 0.5)) Act(b.UseRelic());
                if (b.status != "play") break;
                if ((novice ? NoviceMove(b) : BestMove(b)) is (Cell from, Cell to)) Act(b.Swap(from, to));
                else b.Shuffle();
            }
            return b.status == "win";
        }

        /// <summary>Лечение приберегают, пока отряд цел, кроме случаев, когда Джессика нужна против Тени.</summary>
        static bool HealNeeded(Battle b, bool novice) =>
            b.party <= b.maxP * (novice ? 0.8 : 0.7) || b.ShadowCount() >= (b.L.goal == Goal.Shadow ? 1 : 4);
    }
}
