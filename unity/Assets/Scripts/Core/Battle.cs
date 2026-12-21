using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Глобальные таблицы баланса. Загружаются один раз (Unity: из Resources, тесты: из файла).</summary>
    public static class Db
    {
        public static GameData D;
        public static Rules R => D.Rules;
    }

    /// <summary>
    /// Один бой. Перенос класса Battle из prototype/core.js (режим спецрун «как в Candy Crush»).
    /// Порядок вызовов генератора случайных чисел совпадает с прототипом, поэтому одинаковый сид
    /// даёт одинаковый бой — это проверяют тесты паритета.
    /// </summary>
    public sealed partial class Battle
    {
        static readonly int[][] DIRS = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
        static GameData D => Db.D;
        static Rules R => Db.D.Rules;

        public readonly BattleCfg cfg;
        public readonly int W, H;
        public readonly Run run;
        public readonly Upgrades up;
        public readonly Rng rand;
        public Level L;
        int nextId = 1;

        public int maxP, party, timer, moves, turns, shield, phase, armorT, vulnT, strikes, broken, woundTurns, rocksGot, rocksOut, bite, spreadT, rootT;
        public double heal, goalMax;
        /// <summary>Линия, которую босс отметил для большого удара. null — замаха нет.</summary>
        public List<Cell> tele;
        public double foeHp, foeMax, relic;
        public int[] charge;
        public bool free, fresh = true, touched, extraUsed, helped;
        public string status = "play", reason = "";
        public Dictionary<string, double> cnt = new Dictionary<string, double> { ["row"] = 0, ["bomb"] = 0, ["falcon"] = 0, ["star"] = 0, ["ice"] = 0, ["weak"] = 0, ["relic"] = 0 };
        public List<int> heroesUsed = new List<int>();
        public List<Cell> booms = new List<Cell>();
        public Strike strike;
        public Tile[,] board; public bool[,] shadow; public int[,] web;
        List<Fx> fx;
        Snapshot preStep;

        /// <summary>Отладка паритета: вызывается после хода, героя, Реликвии и перемешивания.</summary>
        public static Action<string, string> TraceHook;

        public Battle(Run run, Upgrades up = null, Rng rand = null, BattleCfg cfg = null)
        {
            this.cfg = cfg ?? new BattleCfg();
            W = this.cfg.W; H = this.cfg.H;
            this.run = run; this.up = up ?? new Upgrades(); this.rand = rand ?? Rng.FromTime();
            L = D.Track(run.track)[run.level];
            maxP = R.partyHp + 10 * this.up.L("hp") + (Sk(1) >= 3 ? 20 : 0);
            party = run.partyHp.HasValue ? Math.Max(1, Math.Min(maxP, run.partyHp.Value)) : maxP;
            foeMax = JsMath.Round(L.hp * this.cfg.hpMul);
            foeHp = foeMax;
            timer = L.every;
            moves = L.moves + this.up.L("moves") + (Has("hands") ? 3 : 0);
            relic = L.relicStart; phase = 1;
            charge = new int[5];
            for (int i = 0; i < 5; i++) charge[i] = Has("songs") ? JsMath.Ceil(Need(i) * 0.4) : i == 2 && Sk(2) >= 3 ? JsMath.Ceil(Need(i) * 0.5) : 0;
            Fill();
        }

        public bool Has(string id) => run.boons.Contains(id);
        public int Sk(int i) => up.sk != null && i < up.sk.Length ? up.sk[i] : 0;
        public int JeffN() => (Has("aim") ? 5 : 3) + (Sk(0) >= 1 ? 1 : 0) + (Sk(0) >= 3 ? 1 : 0);
        public int JeffA() => Sk(0) >= 2 ? 8 : 6;
        public int NickShield() => Sk(1) >= 2 ? 3 : 2;
        public int SemN() => R.semSpecials + (Sk(2) >= 1 ? 1 : 0) + (Sk(2) >= 2 ? 1 : 0);
        // На уровне «выжечь Тень» навык «Очищение» не решает уровень одним нажатием.
        public int BurnN() => Sk(3) >= 3 ? (L.goal == "shadow" ? 6 : 99) : 4;
        public int HealAmt() => Sk(3) >= 1 ? 40 : 30;
        public int StealN() => Sk(4) >= 1 ? 3 : 2;
        public int Need(int i) => JsMath.Round(D.Heroes[i].need * (1 - 0.1 * up.L("train")));
        Tile NewTile(int c, string sp = null) => new Tile { id = nextId++, c = c, sp = sp };
        public bool InGrid(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
        /// <summary>Дыра в доске (L.map, символ '#'): клетки нет, руны проваливаются сквозь неё, луч Стрелы пролетает над ней.</summary>
        public bool IsHole(int x, int y) => L.map != null && L.map[y][x] == '#';
        public bool Inside(int x, int y) => InGrid(x, y) && !IsHole(x, y);
        int Key(int x, int y) => y * 64 + x;

        void Fill()
        {
            board = new Tile[H, W]; shadow = new bool[H, W]; web = new int[H, W];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (IsHole(x, y)) continue;
                    int c;
                    do { c = rand.Int(5); }
                    while ((x > 1 && board[y, x - 1]?.c == c && board[y, x - 2]?.c == c) || (y > 1 && board[y - 1, x]?.c == c && board[y - 2, x]?.c == c)
                           || (x > 0 && y > 0 && board[y, x - 1]?.c == c && board[y - 1, x]?.c == c && board[y - 1, x - 1]?.c == c));
                    board[y, x] = NewTile(c);
                }
            PlaceMap();
            for (int i = 0; i < L.shadow + run.whisper; i++) AddShadow();
            for (int i = 0; i < L.ice; i++) Freeze(L.iceLayers > 0 ? L.iceLayers : 1);
            for (int i = 0; i < L.pots; i++) PlaceObj(new Tile { pot = L.potHp > 0 ? L.potHp : 3 });
            for (int i = 0; i < L.mines; i++) PlaceMine();
            for (int i = 0; i < L.bonesStart; i++) PlaceObj(new Tile { bone = 1 });
            for (int i = 0; i < L.webs; i++) AddWeb();
            for (int i = 0; i < L.hearts; i++) PlaceObj(new Tile { heart = L.heartHp > 0 ? L.heartHp : 3 }, Enumerable.Range(1, H - 2).ToList());
            for (int i = 0; i < L.rootsStart; i++) GrowRoot();
            if (L.goal == "rocks") SpawnRocks(true);
            foreach (var sp in L.preset ?? new List<string>()) PlaceSpecial(sp);
            if (Has("dust")) PlaceSpecial("star");
            if (!HasMove()) Shuffle();
            goalMax = GoalLeft();
        }

        // Помехи, расставленные на карте уровня руками: i и I — лёд в 1 и 2 слоя, s — Тень, r — валун, w — паутина.
        void PlaceMap()
        {
            if (L.map == null) return;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    char m = L.map[y][x];
                    if (m == 'i') board[y, x].ice = 1;
                    if (m == 'I') board[y, x].ice = 2;
                    if (m == 's') shadow[y, x] = true;
                    if (m == 'w') web[y, x] = 1;
                    if (m == 'r') board[y, x] = new Tile { id = nextId++, c = -1, rock = 1 };
                }
            rocksOut = Count("rock");
        }

        /// <summary>Сколько осталось до победы: камни, лёд, Тень или жизни врага (цели rocks, ice, shadow и обычный бой).</summary>
        public double GoalLeft() => L.goal == "rocks" ? L.rocks - rocksGot : L.goal == "ice" ? IceCount() : L.goal == "shadow" ? ShadowCount() : Math.Max(0, foeHp);
        public int IceCount() { int n = 0; foreach (var t in board) if (t != null && t.ice > 0) n++; return n; }

        public Snapshot TakeSnapshot(Dictionary<int, int> spawn = null, Dictionary<int, int> made = null)
        {
            var s = new Snapshot { board = new Tile[H, W], shadow = (bool[,])shadow.Clone(), web = (int[,])web.Clone(), spawn = spawn ?? new Dictionary<int, int>(), made = made ?? new Dictionary<int, int>() };
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) s.board[y, x] = board[y, x]?.Clone();
            return s;
        }

        /* ----- Тень ----- */
        public void AddShadow()
        {
            var free = new List<Cell>();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (board[y, x] != null && !shadow[y, x] && board[y, x].sp != "star") free.Add(new Cell(x, y));
            if (free.Count == 0) return;
            var c = rand.Pick(free); shadow[c.y, c.x] = true;
        }

        void SpreadShadow()
        {
            var src = new List<Cell>();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (shadow[y, x]) src.Add(new Cell(x, y));
            if (src.Count == 0) { AddShadow(); return; }
            for (int t = 0; t < 30; t++)
            {
                var c = rand.Pick(src); var d = rand.Pick(DIRS); int nx = c.x + d[0], ny = c.y + d[1];
                if (Inside(nx, ny) && !shadow[ny, nx]) { shadow[ny, nx] = true; return; }
            }
        }

        /* ----- Лёд ----- */
        public bool Frozen(int x, int y) { var t = board[y, x]; return t != null && t.ice > 0; }
        public Cell? Freeze(int layers)
        {
            var free = new List<Cell>();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { var t = board[y, x]; if (t != null && t.c >= 0 && t.sp == null && t.ice == 0 && !shadow[y, x]) free.Add(new Cell(x, y)); }
            if (free.Count == 0) return null;
            var c = rand.Pick(free); board[c.y, c.x].ice = layers; return c;
        }

        /* ----- Предметы ----- */
        public static string Obj(Tile t) => t == null ? null : t.rock > 0 ? "rock" : t.pot > 0 ? "pot" : t.heart > 0 ? "heart" : t.bone > 0 ? "bone" : null;
        public bool Fixed(int x, int y)
        {
            var t = board[y, x]; return t != null && (t.ice > 0 || t.pot > 0 || t.heart > 0 || t.root > 0);
        }
        /// <summary>Руну нельзя сдвинуть свайпом: она закреплена или это камень (камень только падает).</summary>
        public bool Stuck(int x, int y)
        {
            var t = board[y, x]; return t != null && t.rock > 0 || Fixed(x, y);
        }
        public bool Hard(int x, int y) { var t = board[y, x]; return t != null && (t.ice > 0 || t.pot > 0 || t.heart > 0 || t.root > 0 || t.bone > 0); }
        static bool Plain(Tile t) => t != null && t.c >= 0 && t.sp == null && t.ice == 0 && t.mine == 0 && t.root == 0;
        static int ObjVal(Tile t, string k) => k == "pot" ? t.pot : k == "heart" ? t.heart : k == "bone" ? t.bone : 0;
        static int DecObj(Tile t, string k) { if (k == "pot") return --t.pot; if (k == "heart") return --t.heart; return 0; }

        public Cell? AddWeb()
        {
            var free = new List<Cell>();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (web[y, x] == 0 && !shadow[y, x] && board[y, x] != null && board[y, x].c >= 0) free.Add(new Cell(x, y));
            if (free.Count == 0) return null;
            var c = rand.Pick(free); web[c.y, c.x] = 1; return c;
        }
        public int WebCount() { int n = 0; foreach (var w in web) if (w != 0) n++; return n; }

        public Cell? GrowRoot()
        {
            var src = new List<Cell>();
            EachTile((t, x, y) => { if (t.heart > 0 || t.root > 0) src.Add(new Cell(x, y)); });
            var opts = new List<Cell>();
            foreach (var s in src) foreach (var d in DIRS) { int nx = s.x + d[0], ny = s.y + d[1]; if (Inside(nx, ny) && Plain(board[ny, nx]) && !shadow[ny, nx]) opts.Add(new Cell(nx, ny)); }
            if (opts.Count == 0) return null;
            var c = rand.Pick(opts); board[c.y, c.x].root = 1; return c;
        }

        List<Cell> FreeCells(List<int> rows = null)
        {
            var o = new List<Cell>();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (Plain(board[y, x]) && !shadow[y, x] && (rows == null || rows.Contains(y))) o.Add(new Cell(x, y));
            return o;
        }

        Cell? PlaceObj(Tile o, List<int> rows = null)
        {
            var free = FreeCells(rows ?? (o.pot > 0 ? Enumerable.Range(0, H - 1).ToList() : null));
            if (free.Count == 0) return null;
            var c = rand.Pick(free); o.id = nextId++; o.c = -1; board[c.y, c.x] = o; return c;
        }

        Cell? PlaceMine()
        {
            var free = FreeCells(); if (free.Count == 0) return null;
            var c = rand.Pick(free); board[c.y, c.x].mine = L.mineT > 0 ? L.mineT : 5; return c;
        }

        public int Count(string kind) { int n = 0; foreach (var t in board) if (Obj(t) == kind) n++; return n; }

        // Камни приходят сверху, пока не выйдут все: на доске одновременно лежит не больше rocksAt.
        void SpawnRocks(bool start = false)
        {
            if (L.goal != "rocks") return;
            int n = Math.Min((L.rocksAt > 0 ? L.rocksAt : 2) - Count("rock"), L.rocks - rocksOut);
            while (n-- > 0) { if (PlaceObj(new Tile { rock = 1 }, start ? new List<int> { 0, 1 } : new List<int> { 0 }) == null) break; rocksOut++; }
        }

        /// <summary>Клетка, которая держит камень: если её убрать, камень упадёт ниже.</summary>
        public bool UnderRock(int x, int y)
        {
            if (board[y, x] == null || board[y, x].rock > 0) return false;
            for (int k = y - 1; k >= 0; k--) { if (IsHole(x, k)) continue; return board[k, x] != null && board[k, x].rock > 0; }
            return false;
        }

        bool IsBottom(int x, int y) { for (int k = y + 1; k < H; k++) if (Inside(x, k)) return false; return true; }

        // Камень на нижней клетке столбца выпадает с доски.
        List<Cell> DropRocks()
        {
            var o = new List<Cell>();
            EachTile((t, x, y) => { if (t.rock > 0 && IsBottom(x, y)) o.Add(new Cell(x, y)); });
            foreach (var c in o) board[c.y, c.x] = null;
            rocksGot += o.Count; return o;
        }

        public bool Done() => GoalLeft() <= 0;
        public int ShadowCount() { int n = 0; foreach (var s in shadow) if (s) n++; return n; }

        public Cell? PlaceSpecial(string sp)
        {
            var free = FreeCells().Where(c => web[c.y, c.x] == 0).ToList();
            if (free.Count == 0) return null;
            var p = rand.Pick(free);
            board[p.y, p.x] = NewTile(sp == "star" ? 0 : board[p.y, p.x].c, sp); return p;
        }

        /* ----- Совпадения ----- */
        public int ColorAt(int x, int y) { var t = board[y, x]; return t == null || t.sp == "star" || t.sp == "used" ? -1 : t.c; }

        public sealed class RunLine { public string dir; public int c; public List<Cell> cells = new List<Cell>(); }

        public List<RunLine> FindRuns()
        {
            var runs = new List<RunLine>();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W;)
                {
                    int c = ColorAt(x, y), n = 1;
                    while (c >= 0 && x + n < W && ColorAt(x + n, y) == c) n++;
                    if (c >= 0 && n >= 3) { var r = new RunLine { dir = "h", c = c }; for (int i = 0; i < n; i++) r.cells.Add(new Cell(x + i, y)); runs.Add(r); }
                    x += n;
                }
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H;)
                {
                    int c = ColorAt(x, y), n = 1;
                    while (c >= 0 && y + n < H && ColorAt(x, y + n) == c) n++;
                    if (c >= 0 && n >= 3) { var r = new RunLine { dir = "v", c = c }; for (int i = 0; i < n; i++) r.cells.Add(new Cell(x, y + i)); runs.Add(r); }
                    y += n;
                }
            for (int y = 0; y < H - 1; y++)
                for (int x = 0; x < W - 1; x++)
                {
                    int c = ColorAt(x, y);
                    if (c >= 0 && ColorAt(x + 1, y) == c && ColorAt(x, y + 1) == c && ColorAt(x + 1, y + 1) == c)
                        runs.Add(new RunLine { dir = "sq", c = c, cells = { new Cell(x, y), new Cell(x + 1, y), new Cell(x, y + 1), new Cell(x + 1, y + 1) } });
                }
            return runs;
        }

        public List<Special> PlanSpecials(List<RunLine> runs, List<Cell> prefer)
        {
            var o = new List<Special>();
            var used = new HashSet<int>();
            var countOrder = new List<int>(); var count = new Dictionary<int, int>();
            foreach (var r in runs.Where(r => r.dir != "sq"))
                foreach (var c in r.cells) { int k = Key(c.x, c.y); if (!count.ContainsKey(k)) { count[k] = 0; countOrder.Add(k); } count[k]++; }
            bool Ok(Cell c) => !Fixed(c.x, c.y) && board[c.y, c.x].c >= 0;
            Cell Spot(RunLine r)
            {
                if (prefer != null)
                {
                    foreach (var p in prefer)
                        if (r.cells.Any(c => c.x == p.x && c.y == p.y)) { if (Ok(p)) return p; break; }
                }
                var mid = r.cells[r.cells.Count / 2];
                if (Ok(mid)) return mid;
                foreach (var c in r.cells) if (Ok(c)) return c;
                return mid;
            }
            void Mark(RunLine r) { foreach (var c in r.cells) used.Add(Key(c.x, c.y)); }
            foreach (var r in runs.Where(r => r.dir != "sq" && r.cells.Count >= 5).ToList()) { var p = Spot(r); o.Add(new Special { x = p.x, y = p.y, c = r.c, sp = "star" }); Mark(r); }
            foreach (var k in countOrder)
            {
                if (count[k] > 1 && !used.Contains(k))
                {
                    int x = k % 64, y = k / 64;
                    o.Add(new Special { x = x, y = y, c = board[y, x].c, sp = "bomb" });
                    foreach (var r in runs) if (r.cells.Any(c => c.x == x && c.y == y)) Mark(r);
                }
            }
            // Как filter().forEach() в JS: список квадратов берётся до разметки, поэтому соседние квадраты дают по Соколу.
            foreach (var r in runs.Where(r => r.dir == "sq" && !r.cells.Any(c => used.Contains(Key(c.x, c.y)))).ToList())
            { var p = Spot(r); o.Add(new Special { x = p.x, y = p.y, c = r.c, sp = "falcon" }); Mark(r); }
            foreach (var r in runs.Where(r => r.dir != "sq" && r.cells.Count == 4).ToList())
                if (!r.cells.Any(c => used.Contains(Key(c.x, c.y))))
                {
                    var p = Spot(r);
                    // Candy Crush: от свайпа игрока полосы идут по оси свайпа; в каскаде — поперёк линии из четырёх.
                    string sp = prefer != null && prefer.Count == 2 ? (prefer[0].y == prefer[1].y ? "row" : "col") : (r.dir == "h" ? "col" : "row");
                    o.Add(new Special { x = p.x, y = p.y, c = r.c, sp = sp });
                }
            // Все спецруны доступны с первого уровня: фигура T или квадрат не должны пропадать даром (плейтест).
            return o;
        }

        int CommonColor()
        {
            var n = new int[5];
            foreach (var t in board) if (t != null && t.sp == null && t.c >= 0) n[t.c]++;
            int best = 0; for (int i = 1; i < 5; i++) if (n[i] > n[best]) best = i;
            return best;
        }

        (List<Cell> cells, int fired) Expand(List<Cell> start)
        {
            var set = new HashSet<int>(); var order = new List<Cell>();
            var q = new Queue<Cell>(start);
            int fired = 0;
            while (q.Count > 0)
            {
                var p = q.Dequeue(); int x = p.x, y = p.y;
                if (!Inside(x, y) || set.Contains(Key(x, y)) || board[y, x] == null) continue;
                set.Add(Key(x, y)); order.Add(p);
                var t = board[y, x];
                if (t.sp == null || t.sp == "used") continue;
                fired++;
                if (fx == null) fx = new List<Fx>();
                var f = new Fx { sp = t.sp, x = x, y = y, c = t.c }; fx.Add(f);
                string ck = t.sp == "col" ? "row" : t.sp; if (cnt.ContainsKey(ck)) cnt[ck]++;
                if (t.sp == "row" || t.sp == "col")
                {
                    // Луч летит в обе стороны и застревает в первой паутине (она рвётся).
                    int ux = t.sp == "row" ? 1 : 0, uy = t.sp == "row" ? 0 : 1;
                    var ext = new int[2];
                    foreach (int s in new[] { 1, -1 })
                        for (int k = 1; ; k++)
                        {
                            int nx = x + ux * k * s, ny = y + uy * k * s;
                            if (!InGrid(nx, ny)) break;
                            q.Enqueue(new Cell(nx, ny)); ext[s > 0 ? 1 : 0] = k;
                            if (web[ny, nx] != 0) break;
                        }
                    int axis = t.sp == "row" ? x : y;
                    f.a = axis - ext[0]; f.b = axis + ext[1];
                }
                if (t.sp == "bomb") for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) q.Enqueue(new Cell(x + dx, y + dy));
                if (t.sp == "falcon")
                {
                    // Как рыбка в Soda: крест вокруг себя, потом Сокол летит к самой важной цели.
                    q.Enqueue(new Cell(x, y)); foreach (var d in DIRS) q.Enqueue(new Cell(x + d[0], y + d[1]));
                    var tg = FalconTarget(x, y, set);
                    f.tx = tg.x; f.ty = tg.y;
                    q.Enqueue(tg);
                    if (R.falconTarget == "cross") foreach (var d in DIRS) q.Enqueue(new Cell(tg.x + d[0], tg.y + d[1]));
                }
                if (t.sp == "star") { int c = CommonColor(); EachTile((u, xx, yy) => { if (u.c == c && u.sp == null) q.Enqueue(new Cell(xx, yy)); }); }
            }
            return (order, fired);
        }

        // Цель Сокола: котёл/сердце/мина, потом лёд и предметы, потом Тень, потом руна слабого цвета, иначе любая вдали.
        Cell FalconTarget(int x, int y, HashSet<int> taken)
        {
            bool Far(Cell c) => Math.Abs(c.x - x) + Math.Abs(c.y - y) > 1 && !(taken != null && taken.Contains(Key(c.x, c.y)));
            var all = new List<Cell>(); EachTile((t, a, b) => all.Add(new Cell(a, b)));
            Cell? Pick(List<Cell> arr) => arr.Count > 0 ? rand.Pick(arr) : (Cell?)null;
            return (L.goal == "ice" ? Pick(all.Where(c => Far(c) && Frozen(c.x, c.y)).ToList()) : null)
                ?? (L.goal == "shadow" ? Pick(all.Where(c => Far(c) && shadow[c.y, c.x]).ToList()) : null)
                ?? (L.goal == "rocks" ? Pick(all.Where(c => Far(c) && UnderRock(c.x, c.y)).ToList()) : null)
                ?? Pick(all.Where(c => Far(c) && (board[c.y, c.x].pot > 0 || board[c.y, c.x].heart > 0 || board[c.y, c.x].mine > 0)).ToList())
                ?? Pick(all.Where(c => Far(c) && Hard(c.x, c.y)).ToList())
                ?? Pick(all.Where(c => Far(c) && shadow[c.y, c.x]).ToList())
                ?? Pick(all.Where(c => Far(c) && L.weak.HasValue && board[c.y, c.x].c == L.weak.Value && board[c.y, c.x].sp == null).ToList())
                ?? Pick(all.Where(Far).ToList()) ?? new Cell(x, y);
        }

        List<Cell> Ray(int x, int y, int dx, int dy)
        {
            var o = new List<Cell>();
            for (int k = 0; ; k++)
            {
                int cx = x + dx * k, cy = y + dy * k;
                if (!InGrid(cx, cy)) break;
                for (int p = -1; p <= 1; p++) o.Add(dy != 0 ? new Cell(cx + p, cy) : new Cell(cx, cy + p));
            }
            return o.Where(c => Inside(c.x, c.y)).ToList();
        }

        public void EachTile(Action<Tile, int, int> fn) { for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (board[y, x] != null) fn(board[y, x], x, y); }

        Dictionary<int, int> Gravity()
        {
            var spawn = new Dictionary<int, int>();
            for (int x = 0; x < W; x++)
            {
                // Столбец режется льдом на отрезки: вмёрзшая руна стоит на месте. Дыры доски в столбец не входят (ys — его клетки сверху вниз).
                var ys = new List<int>(); for (int y = 0; y < H; y++) if (!IsHole(x, y)) ys.Add(y);
                int bottom = ys.Count - 1;
                while (bottom >= 0)
                {
                    int top = bottom;
                    while (top > 0 && !Fixed(x, ys[top - 1])) top--;
                    int write = bottom;
                    for (int i = bottom; i >= top; i--) if (board[ys[i], x] != null) { var t = board[ys[i], x]; board[ys[i], x] = null; board[ys[write], x] = t; write--; }
                    int k = 1;
                    for (int i = write; i >= top; i--) { var t = NewTile(rand.Int(5)); board[ys[i], x] = t; spawn[t.id] = top == 0 ? ys[0] - k : ys[top - 1]; k++; }
                    bottom = top - 2;
                }
            }
            return spawn;
        }

        public void SwapRaw(int x1, int y1, int x2, int y2) { var t = board[y1, x1]; board[y1, x1] = board[y2, x2]; board[y2, x2] = t; }

        public bool HasMove()
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (board[y, x] == null || shadow[y, x] || Stuck(x, y)) continue;
                    if (board[y, x].sp != null && board[y, x].sp != "used" && board[y, x].sp == "star") return true;
                    foreach (var d in new[] { new[] { 1, 0 }, new[] { 0, 1 } })
                    {
                        int nx = x + d[0], ny = y + d[1];
                        if (!Inside(nx, ny) || shadow[ny, nx] || Stuck(nx, ny)) continue;
                        if (board[y, x].sp != null && board[ny, nx].sp != null) return true;
                        SwapRaw(x, y, nx, ny); bool ok = FindRuns().Count > 0; SwapRaw(x, y, nx, ny);
                        if (ok) return true;
                    }
                }
            return false;
        }

        /// <summary>Перемешивание без готовых троек, пока не найдётся ход. Помехи и спецруны на месте.</summary>
        public bool Shuffle()
        {
            for (int i = 0; i < 200; i++)
            {
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        var t = board[y, x]; if (t == null || t.sp != null || t.c < 0) continue;
                        var bad = new HashSet<int>();
                        if (x >= 2 && ColorAt(x - 1, y) >= 0 && ColorAt(x - 1, y) == ColorAt(x - 2, y)) bad.Add(ColorAt(x - 1, y));
                        if (y >= 2 && ColorAt(x, y - 1) >= 0 && ColorAt(x, y - 1) == ColorAt(x, y - 2)) bad.Add(ColorAt(x, y - 1));
                        var ok = Enumerable.Range(0, 5).Where(c => !bad.Contains(c)).ToList();
                        t.c = rand.Pick(ok); t.id = nextId++;
                    }
                if (FindRuns().Count == 0 && HasMove()) return true;
            }
            return false;
        }

        public double Mult(int c)
        {
            if (armorT > 0 && c != L.weak) return 0;
            return L.weak.HasValue && c == L.weak.Value ? R.weakMul : L.resist.HasValue && c == L.resist.Value ? R.resistMul : 1;
        }
    }
}
