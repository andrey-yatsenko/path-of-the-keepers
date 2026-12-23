using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Совпадения: линии, квадраты, какие спецруны из них выходят и что спецруны задевают.</summary>
    public sealed partial class Battle
    {
        const int ShuffleTries = 200;

        public enum Shape { Horizontal, Vertical, Square }

        public sealed class RunLine
        {
            public Shape shape; public int c; public List<Cell> cells = new List<Cell>();
            public bool Line => shape != Shape.Square;
        }

        /// <summary>Цвет для совпадений. Звёздный Свет, сработавшие спецруны и всё, что скрыто, не совпадают ни с чем.</summary>
        public int ColorAt(int x, int y)
        {
            var t = board[y, x];
            return t == null || veil[y, x] || t.sp == Sp.Star || t.sp == Sp.Used ? Rune.None : t.c;
        }

        bool Same(int x, int y, int color) => InGrid(x, y) && ColorAt(x, y) == color;

        /// <summary>Руна в клетке входит в линию из трёх или в квадрат. Без выделения памяти: вызывается сотни раз за ход.</summary>
        public bool MakesMatch(int x, int y)
        {
            int color = ColorAt(x, y);
            if (color < 0) return false;
            if (Reach(x, y, 1, 0, color) + Reach(x, y, -1, 0, color) >= 2) return true;
            if (Reach(x, y, 0, 1, color) + Reach(x, y, 0, -1, color) >= 2) return true;
            for (int dx = -1; dx <= 1; dx += 2)
                for (int dy = -1; dy <= 1; dy += 2)
                    if (Same(x + dx, y, color) && Same(x, y + dy, color) && Same(x + dx, y + dy, color)) return true;
            return false;
        }

        int Reach(int x, int y, int dx, int dy, int color)
        {
            int n = 0;
            while (Same(x + dx * (n + 1), y + dy * (n + 1), color)) n++;
            return n;
        }

        public List<RunLine> FindRuns()
        {
            var runs = new List<RunLine>();
            for (int y = 0; y < H; y++) AddLines(runs, new Cell(0, y), (1, 0), W, Shape.Horizontal);
            for (int x = 0; x < W; x++) AddLines(runs, new Cell(x, 0), (0, 1), H, Shape.Vertical);
            for (int y = 0; y < H - 1; y++)
                for (int x = 0; x < W - 1; x++)
                {
                    int c = ColorAt(x, y);
                    if (c >= 0 && ColorAt(x + 1, y) == c && ColorAt(x, y + 1) == c && ColorAt(x + 1, y + 1) == c)
                        runs.Add(new RunLine { shape = Shape.Square, c = c, cells = { new Cell(x, y), new Cell(x + 1, y), new Cell(x, y + 1), new Cell(x + 1, y + 1) } });
                }
            return runs;
        }

        void AddLines(List<RunLine> runs, Cell start, (int x, int y) dir, int length, Shape shape)
        {
            for (int i = 0; i < length;)
            {
                var first = start.Step(dir, i);
                int c = ColorAt(first.x, first.y), n = 1;
                if (c >= 0) n += Reach(first.x, first.y, dir.x, dir.y, c);
                if (n >= 3) runs.Add(new RunLine { shape = shape, c = c, cells = Enumerable.Range(0, n).Select(k => first.Step(dir, k)).ToList() });
                i += n;
            }
        }

        /// <summary>
        /// Какие спецруны дают фигуры: 5 в ряд — Звёздный Свет, T и L — Печать, квадрат — Сокол, 4 в ряд — Стрела.
        /// prefer — две клетки свайпа: спецруна появляется там, куда игрок двинул руну.
        /// </summary>
        public List<Special> PlanSpecials(List<RunLine> runs, List<Cell> prefer)
        {
            var specials = new List<Special>(); var used = new HashSet<Cell>();
            var lines = runs.Where(r => r.Line).ToList();
            void Make(Cell at, int c, string sp) => specials.Add(new Special { x = at.x, y = at.y, c = c, sp = sp });
            bool Untouched(RunLine r) => !r.cells.Any(used.Contains);

            foreach (var r in lines.Where(r => r.cells.Count >= 5)) { Make(SpecialSpot(r, prefer), r.c, Sp.Star); used.UnionWith(r.cells); }

            foreach (var cross in lines.SelectMany(r => r.cells).GroupBy(c => c).Where(g => g.Count() > 1).Select(g => g.Key))
            {
                if (used.Contains(cross)) continue;
                Make(cross, At(cross).c, Sp.Bomb);
                foreach (var r in runs.Where(r => r.cells.Contains(cross))) used.UnionWith(r.cells);
            }

            // Список берётся до разметки: соседние квадраты дают по Соколу каждый.
            foreach (var r in runs.Where(r => !r.Line && Untouched(r)).ToList()) { Make(SpecialSpot(r, prefer), r.c, Sp.Falcon); used.UnionWith(r.cells); }

            // От свайпа Стрела бьёт по оси свайпа, в каскаде — поперёк линии из четырёх.
            foreach (var r in lines.Where(r => r.cells.Count == 4 && Untouched(r)))
            {
                bool row = prefer != null ? prefer[0].y == prefer[1].y : r.shape == Shape.Vertical;
                Make(SpecialSpot(r, prefer), r.c, row ? Sp.Row : Sp.Col);
            }
            return specials;
        }

        Cell SpecialSpot(RunLine r, List<Cell> prefer)
        {
            bool Free(Cell c) => !Fixed(c.x, c.y) && At(c).c >= 0;
            if (prefer != null)
                foreach (var p in prefer)
                    if (r.cells.Contains(p)) { if (Free(p)) return p; break; }
            var middle = r.cells[r.cells.Count / 2];
            if (Free(middle)) return middle;
            foreach (var c in r.cells) if (Free(c)) return c;
            return middle;
        }

        /* ----- Что задевают спецруны ----- */
        /// <summary>Клетки удара вместе с цепочкой спецрун. fired — сколько спецрун сработало, их рисунок копится в fx.</summary>
        (List<Cell> cells, int fired) Expand(List<Cell> start)
        {
            var hit = new HashSet<Cell>(); var order = new List<Cell>(); var queue = new Queue<Cell>(start);
            int fired = 0;
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (!Inside(cell) || At(cell) == null || !hit.Add(cell)) continue;
                order.Add(cell);
                string sp = At(cell).sp;
                if (sp == null || sp == Sp.Used || Veiled(cell)) continue;
                fired++; Tally(sp == Sp.Col ? Sp.Row : sp);
                var f = new Fx { sp = sp, x = cell.x, y = cell.y, c = At(cell).c }; fx.Add(f);
                switch (sp)
                {
                    case Sp.Row: FireArrow(f, cell, (1, 0), cell.x, queue); break;
                    case Sp.Col: FireArrow(f, cell, (0, 1), cell.y, queue); break;
                    case Sp.Bomb: Square(cell, 1).ForEach(queue.Enqueue); break;
                    case Sp.Falcon: FireFalcon(f, cell, hit, queue); break;
                    case Sp.Star:
                        int color = CommonColor();
                        CellsWhere((t, c) => t.c == color && t.sp == null).ForEach(queue.Enqueue);
                        break;
                }
            }
            return (order, fired);
        }

        static List<Cell> Square(Cell center, int radius)
        {
            var cells = new List<Cell>();
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++) cells.Add(new Cell(center.x + dx, center.y + dy));
            return cells;
        }

        /// <summary>Луч летит в обе стороны и застревает в первой паутине (она рвётся).</summary>
        void FireArrow(Fx f, Cell from, (int x, int y) axis, int position, Queue<Cell> queue)
        {
            int Fly((int x, int y) dir)
            {
                for (int k = 1; ; k++)
                {
                    var c = from.Step(dir, k);
                    if (!InGrid(c.x, c.y)) return k - 1;
                    queue.Enqueue(c);
                    if (web[c.y, c.x] != 0) return k;
                }
            }
            f.b = position + Fly(axis);
            f.a = position - Fly((-axis.x, -axis.y));
        }

        /// <summary>Крест вокруг себя, потом Сокол летит к самой важной цели.</summary>
        void FireFalcon(Fx f, Cell from, HashSet<Cell> taken, Queue<Cell> queue)
        {
            foreach (var d in Dirs) queue.Enqueue(from.Step(d));
            var target = FalconTarget(from, taken);
            f.tx = target.x; f.ty = target.y;
            queue.Enqueue(target);
        }

        Cell FalconTarget(Cell from, HashSet<Cell> taken)
        {
            Cell? Far(System.Func<Tile, Cell, bool> match) => PickWhere((t, c) => c.Distance(from) > 1 && !taken.Contains(c) && match(t, c));
            return Far(ServesGoal)
                ?? Far((t, c) => Dangerous(t))
                ?? Far((t, c) => Hard(c.x, c.y))
                ?? Far((t, c) => Dark(c))
                ?? Far((t, c) => t.c == L.weak && t.sp == null)
                ?? Far((t, c) => true)
                ?? from;
        }

        /// <summary>Удар по клетке приближает цель уровня.</summary>
        bool ServesGoal(Tile t, Cell c)
        {
            switch (L.goal)
            {
                case Goal.Ice: return t.ice > 0;
                case Goal.Shadow: return Dark(c);
                case Goal.Rocks: return UnderRock(c.x, c.y);
                case Goal.Ghosts: return t.ghost;
                case Goal.Collect: return t.c == L.collect && !Veiled(c);
                default: return false;
            }
        }

        /// <summary>Вредит каждый ход или по таймеру: котёл, Сердце древня, мина.</summary>
        static bool Dangerous(Tile t) => t.pot > 0 || t.heart > 0 || t.mine > 0 || t.fade > 0;

        int CommonColor()
        {
            var n = new int[Rune.Count];
            foreach (var t in board) if (t != null && t.sp == null && t.c >= 0) n[t.c]++;
            return System.Array.IndexOf(n, n.Max());
        }

        /* ----- Есть ли ход ----- */
        public void SwapRaw(int x1, int y1, int x2, int y2) => (board[y1, x1], board[y2, x2]) = (board[y2, x2], board[y1, x1]);

        bool CanMove(int x, int y) => Inside(x, y) && !shadow[y, x] && !veil[y, x] && !Caught(x, y) && !Fixed(x, y);

        public bool HasMove()
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!CanMove(x, y)) continue;
                    if (board[y, x].sp == Sp.Star || MoveWorks(x, y, x + 1, y) || MoveWorks(x, y, x, y + 1)) return true;
                }
            return false;
        }

        bool MoveWorks(int x, int y, int nx, int ny)
        {
            if (!CanMove(nx, ny)) return false;
            if (board[y, x].sp != null && board[ny, nx].sp != null) return true;
            SwapRaw(x, y, nx, ny);
            bool works = MakesMatch(x, y) || MakesMatch(nx, ny);
            SwapRaw(x, y, nx, ny);
            return works;
        }

        /// <summary>Перемешивание без готовых троек, пока не найдётся ход. Помехи и спецруны на месте.</summary>
        public bool Shuffle()
        {
            shuffles++;
            for (int i = 0; i < ShuffleTries; i++)
            {
                EachTile((t, x, y) =>
                {
                    if (t.sp != null || t.c < 0) return;
                    t.c = rand.Pick(Enumerable.Range(0, Rune.Count).Where(c => !EndsLine(x, y, -1, 0, c) && !EndsLine(x, y, 0, -1, c)).ToList());
                    t.id = nextId++;
                });
                if (FindRuns().Count == 0 && HasMove()) return true;
            }
            return false;
        }

        bool EndsLine(int x, int y, int dx, int dy, int color) => Same(x + dx, y + dy, color) && Same(x + 2 * dx, y + 2 * dy, color);
    }
}
