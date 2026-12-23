using System;
using System.Collections.Generic;

namespace Keepers.Core
{
    /// <summary>Поле: клетки, помехи, предметы и падение рун.</summary>
    public sealed partial class Battle
    {
        const char Hole = '#';
        const int ShadowSpreadTries = 30;

        public static readonly (int x, int y)[] Dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        /// <summary>Строки столбца без дыр, сверху вниз. Форма доски за бой не меняется.</summary>
        int[][] columns;

        /* ----- Клетки ----- */
        public bool InGrid(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
        /// <summary>Дыра в доске: клетки нет, руны проваливаются сквозь неё, луч Стрелы пролетает над ней.</summary>
        public bool IsHole(int x, int y) => L.map != null && L.map[y][x] == Hole;
        public bool Inside(int x, int y) => InGrid(x, y) && !IsHole(x, y);
        bool Inside(Cell c) => Inside(c.x, c.y);
        Tile At(Cell c) => board[c.y, c.x];
        bool Dark(Cell c) => shadow[c.y, c.x];
        Tile NewTile(int c, string sp = null) => new Tile { id = nextId++, c = c, sp = sp };

        public void EachTile(Action<Tile, int, int> fn)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (board[y, x] != null) fn(board[y, x], x, y);
        }

        List<Cell> CellsWhere(Func<Tile, Cell, bool> match)
        {
            var found = new List<Cell>();
            EachTile((t, x, y) => { var c = new Cell(x, y); if (match(t, c)) found.Add(c); });
            return found;
        }

        /// <summary>Случайная подходящая клетка или null, если таких нет.</summary>
        Cell? PickWhere(Func<Tile, Cell, bool> match)
        {
            var found = CellsWhere(match);
            return found.Count > 0 ? rand.Pick(found) : (Cell?)null;
        }

        int CountWhere(Func<Tile, bool> match)
        {
            int n = 0;
            foreach (var t in board) if (t != null && match(t)) n++;
            return n;
        }

        public int Count(string kind) => CountWhere(t => Obj(t) == kind);
        public int IceCount() => CountWhere(t => t.ice > 0);
        public int ShadowCount() { int n = 0; foreach (bool dark in shadow) if (dark) n++; return n; }

        public Snapshot TakeSnapshot(Dictionary<int, int> spawn = null, Dictionary<int, int> made = null)
        {
            var copy = new Tile[H, W];
            EachTile((t, x, y) => copy[y, x] = t.Clone());
            return new Snapshot
            {
                board = copy, shadow = (bool[,])shadow.Clone(), veil = (bool[,])veil.Clone(), web = (int[,])web.Clone(),
                spawn = spawn ?? new Dictionary<int, int>(), made = made ?? new Dictionary<int, int>(),
            };
        }

        /* ----- Что лежит в клетке ----- */
        public static string Obj(Tile t) => t == null ? null : t.rock > 0 ? Kind.Rock : t.pot > 0 ? Kind.Pot : t.heart > 0 ? Kind.Heart : t.bone > 0 ? Kind.Bone : null;
        public bool Frozen(int x, int y) => board[y, x] != null && board[y, x].ice > 0;
        /// <summary>Не падает: держит столбец над собой.</summary>
        public bool Fixed(int x, int y) { var t = board[y, x]; return t != null && (t.ice > 0 || t.pot > 0 || t.heart > 0 || t.root > 0); }
        /// <summary>Руна в паутине: её не сдвинуть, и вниз она не падает.</summary>
        public bool Caught(int x, int y) => web[y, x] != 0;
        public bool Rock(Cell c) => Obj(At(c)) == Kind.Rock;
        /// <summary>Ломается совпадением рядом.</summary>
        public bool Hard(int x, int y) => Fixed(x, y) || Obj(board[y, x]) == Kind.Bone;
        static bool Plain(Tile t) => t != null && t.c >= 0 && t.sp == null && t.ice == 0 && t.mine == 0 && t.root == 0 && t.fade == 0 && !t.ghost;
        bool PlainLit(Tile t, Cell c) => Plain(t) && !Dark(c) && !Veiled(c);

        /* ----- Начальная расстановка ----- */
        void Fill()
        {
            board = new Tile[H, W]; shadow = new bool[H, W]; veil = new bool[H, W]; lit = new int[H, W]; web = new int[H, W];
            columns = new int[W][];
            for (int x = 0; x < W; x++)
            {
                var rows = new List<int>();
                for (int y = 0; y < H; y++) if (!IsHole(x, y)) rows.Add(y);
                columns[x] = rows.ToArray();
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (IsHole(x, y)) continue;
                    board[y, x] = NewTile(Rune.None);
                    do board[y, x].c = rand.Int(Rune.Count); while (MakesMatch(x, y));
                }
            PlaceMap();
            Repeat(L.shadow + run.whisper, AddShadow);
            Repeat(L.ice, () => Freeze(L.iceLayers));
            Repeat(L.pots, () => PlaceObject(new Tile { pot = L.potHp }, 0, H - 2));
            Repeat(L.mines, () => PlaceMine());
            Repeat(L.bonesStart, () => PlaceObject(new Tile { bone = 1 }));
            Repeat(L.webs, () => AddWeb());
            Repeat(L.hearts, () => PlaceObject(new Tile { heart = L.heartHp }, 1, H - 2));
            Repeat(L.rootsStart, () => GrowRoot());
            SpawnRocks(1);
            Repeat(L.fog, () => AddVeil());
            SpawnGhosts();
            if (L.preset != null) foreach (string sp in L.preset) PlaceSpecial(sp);
            if (Has("dust")) PlaceSpecial(Sp.Star);
            Repeat(TrophyN("star"), () => PlaceSpecial(Sp.Row));
            if (!HasMove()) Shuffle();
            goalMax = GoalLeft();
        }

        static void Repeat(int times, Action action) { for (int i = 0; i < times; i++) action(); }

        /// <summary>Помехи, расставленные на карте уровня руками: i и I — лёд в 1 и 2 слоя, s — Тень, r — камень, w — паутина, f — туман или темнота.</summary>
        void PlaceMap()
        {
            if (L.map == null) return;
            EachTile((t, x, y) =>
            {
                switch (L.map[y][x])
                {
                    case 'i': t.ice = 1; break;
                    case 'I': t.ice = 2; break;
                    case 's': shadow[y, x] = true; break;
                    case 'w': web[y, x] = 1; break;
                    case 'f': veil[y, x] = true; break;
                    case 'r': board[y, x] = new Tile { id = nextId++, c = Rune.None, rock = 1 }; rocksOut++; break;
                }
            });
        }

        /* ----- Помехи и предметы: каждый метод ставит одну штуку в случайную клетку, null — места нет ----- */
        public void AddShadow()
        {
            if (PickWhere((t, c) => !Dark(c) && !Veiled(c) && t.sp != Sp.Star) is Cell cell) shadow[cell.y, cell.x] = true;
        }

        void SpreadShadow()
        {
            var sources = CellsWhere((t, c) => Dark(c));
            if (sources.Count == 0) { AddShadow(); return; }
            for (int i = 0; i < ShadowSpreadTries; i++)
            {
                var next = rand.Pick(sources).Step(rand.Pick(Dirs));
                if (Inside(next) && !Dark(next)) { shadow[next.y, next.x] = true; return; }
            }
        }

        public Cell? Freeze(int layers)
        {
            var cell = PickWhere((t, c) => t.c >= 0 && t.sp == null && t.ice == 0 && !Dark(c) && !Veiled(c));
            if (cell is Cell c0) At(c0).ice = layers;
            return cell;
        }

        public Cell? AddWeb()
        {
            var cell = PickWhere((t, c) => t.c >= 0 && t.sp == null && !Caught(c.x, c.y) && !Dark(c) && !Veiled(c));
            if (cell is Cell c0) web[c0.y, c0.x] = 1;
            return cell;
        }

        /// <summary>Корень прорастает из Сердца древня или другого корня.</summary>
        public Cell? GrowRoot()
        {
            var options = new List<Cell>();
            foreach (var source in CellsWhere((t, c) => t.heart > 0 || t.root > 0))
                foreach (var d in Dirs)
                {
                    var next = source.Step(d);
                    if (Inside(next) && PlainLit(At(next), next)) options.Add(next);
                }
            if (options.Count == 0) return null;
            var cell = rand.Pick(options); At(cell).root = 1; return cell;
        }

        Cell? PlaceMine()
        {
            var cell = PickWhere(PlainLit);
            if (cell is Cell c) At(c).mine = L.mineT;
            return cell;
        }

        Cell? PlaceObject(Tile obj, int top = 0, int bottom = int.MaxValue)
        {
            var cell = PickWhere((t, c) => c.y >= top && c.y <= bottom && PlainLit(t, c));
            if (cell is Cell c0) { obj.id = nextId++; obj.c = Rune.None; board[c0.y, c0.x] = obj; }
            return cell;
        }

        public Cell? PlaceSpecial(string sp)
        {
            var cell = PickWhere((t, c) => PlainLit(t, c) && web[c.y, c.x] == 0);
            if (cell is Cell c0) board[c0.y, c0.x] = NewTile(sp == Sp.Star ? 0 : At(c0).c, sp);
            return cell;
        }

        /* ----- Камни: приходят сверху, падают вместе с рунами и выпадают через нижний край ----- */
        /// <summary>Добавляет камни в верхние ряды до lastRow: на доске их не больше L.rocksAt, всего за бой — L.rocks.</summary>
        void SpawnRocks(int lastRow = 0)
        {
            if (L.goal != Goal.Rocks) return;
            int n = Math.Min(L.rocksAt - Count(Kind.Rock), L.rocks - rocksOut);
            while (n-- > 0 && PlaceObject(new Tile { rock = 1 }, 0, lastRow) != null) rocksOut++;
        }

        List<Cell> DropRocks()
        {
            var dropped = CellsWhere((t, c) => t.rock > 0 && c.y == columns[c.x][columns[c.x].Length - 1]);
            foreach (var c in dropped) board[c.y, c.x] = null;
            rocksGot += dropped.Count;
            return dropped;
        }

        /// <summary>Клетка, которая держит камень: если её убрать, камень упадёт ниже.</summary>
        public bool UnderRock(int x, int y)
        {
            if (board[y, x] == null || board[y, x].rock > 0) return false;
            int above = Array.IndexOf(columns[x], y) - 1;
            return above >= 0 && Obj(board[columns[x][above], x]) == Kind.Rock;
        }

        /* ----- Падение ----- */
        /// <summary>Руны падают, сверху приходят новые. Возвращает для новых рун ряд, откуда они прилетели.</summary>
        Dictionary<int, int> Gravity()
        {
            var spawn = new Dictionary<int, int>();
            for (int x = 0; x < W; x++)
                for (int bottom = columns[x].Length - 1; bottom >= 0;)
                {
                    // Закреплённая клетка режет столбец: над ней и под ней руны падают отдельно.
                    int top = bottom;
                    while (top > 0 && !Fixed(x, columns[x][top - 1]) && !Caught(x, columns[x][top - 1])) top--;
                    FallSegment(x, top, bottom, spawn);
                    bottom = top - 2;
                }
            return spawn;
        }

        void FallSegment(int x, int top, int bottom, Dictionary<int, int> spawn)
        {
            var rows = columns[x]; int write = bottom;
            for (int i = bottom; i >= top; i--)
            {
                var t = board[rows[i], x];
                if (t == null) continue;
                board[rows[i], x] = null;
                board[rows[write--], x] = t;
            }
            for (int i = write, k = 1; i >= top; i--, k++)
            {
                var t = NewTile(rand.Int(Rune.Count));
                board[rows[i], x] = t;
                spawn[t.id] = top == 0 ? rows[0] - k : rows[top - 1];
            }
        }
    }
}
