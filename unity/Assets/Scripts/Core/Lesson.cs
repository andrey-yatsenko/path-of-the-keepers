using System;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Чему учит первый ход уровня: какой обмен показать игроку и доска, на которой такой обмен точно есть.</summary>
    public static class Lesson
    {
        /// <summary>Просто собрать три в ряд.</summary>
        public const string Match = "match";
        /// <summary>Пустить в ход спецруну, которая уже лежит на доске.</summary>
        public const string Special = "special";
        /// <summary>Зарядить героя и нажать на него.</summary>
        public const string Hero = "hero";

        const int Tries = 60; // доска с нужным ходом выпадает раз в несколько попыток

        /// <summary>Собирает доски, пока не найдётся такая, где есть чему научить.</summary>
        public static Battle Prepare(Func<Battle> make, string kind)
        {
            var battle = make();
            for (int i = 1; i < Tries && Move(battle, kind) == null; i++) battle = make();
            return battle;
        }

        /// <summary>Обмен, который показывает лапа. null — сейчас такого нет.</summary>
        public static (Cell from, Cell to)? Move(Battle b, string kind)
        {
            if (kind != Special) return Bot.BestMove(b);
            foreach (var move in Bot.Moves(b).OrderByDescending(m => m.score)) if (Fires(b, move.from, move.to)) return (move.from, move.to);
            return null;
        }

        /// <summary>Обмен пускает в ход спецруну: она сама срабатывает от любого обмена или встаёт в ряд со своим цветом.</summary>
        static bool Fires(Battle b, Cell from, Cell to)
        {
            if (b.board[from.y, from.x].sp == Sp.Star || b.board[to.y, to.x].sp == Sp.Star) return true;
            b.SwapRaw(from.x, from.y, to.x, to.y);
            bool fires = b.FindRuns().Any(run => run.cells.Any(c => b.board[c.y, c.x].sp != null));
            b.SwapRaw(from.x, from.y, to.x, to.y);
            return fires;
        }
    }
}
