using System;
using System.Collections.Generic;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>
    /// Доска: у каждой руны (Tile.id) свой живой вид, поэтому обмен, падение и взрыв анимируются.
    /// Всё размечено в долях доски (якоря), так что размер экрана не важен.
    /// </summary>
    public sealed partial class BoardView : MonoBehaviour
    {
        public enum Move { Fall, Swap, Instant, Scatter }

        sealed class TileView
        {
            public RectTransform rt, body; public Image gem, sp, ice, root, mine, ghost, ash; public Text num;
            public int id, cx, cy; public string key, kind;
            public float x, y, fx, fy, t, dur; public bool moving, fall, rock, loose;
            public float land = 1, born = 1, pop = -1, bump = 1, delay, fuse;
            public Vector3 size = Vector3.one; public Vector2 shift; public float tilt; // что сейчас стоит у body
        }

        /// <summary>Камень, который вываливается за нижний край поля.</summary>
        sealed class Boulder { public TileView v; public float y, t, dur, spin; }

        const float OutTime = 1.8f, OutDepth = 1.5f; // вываливается медленнее, чем падают руны, и на столько клеток ниже поля
        const float PopTime = 0.2f, BornTime = 0.26f, GashTime = 0.32f, RipTime = 0.35f, SwellTime = 0.18f;
        // Падение: у всех рун одно ускорение (путь = k², время = корень из высоты), поэтому столбец летит вместе и руны не догоняют друг друга.
        const float FallHang = 0.08f, FallTime = 0.135f;
        static readonly Color CellColor = Color.white, CellAlt = new Color(0.86f, 0.87f, 0.88f); // шахматка едва заметна: она только помогает считать клетки

        int W, H;
        RectTransform rect, tilesRt;
        Image[,] cell, shade, web, veil; RectTransform holes; float[,] shadeA, webA, veilA;
        string junk = Kind.Bone; // чем выглядят обломки на этом уровне
        Image cursor, markFrame, aimFrame, gash; List<Cell> marked = new List<Cell>(); float gashT = 1, ripT = 1;
        readonly Dictionary<int, TileView> tiles = new Dictionary<int, TileView>();
        readonly List<int> dead = new List<int>(); readonly List<Boulder> boulders = new List<Boulder>();
        Cell? selected; Cell? hintA, hintB; float hintT;

        /// <summary>Руна стала спецруной или появилась новая: координаты клетки и стихия.</summary>
        public Action<int, int, int> onMade;

        public void Build(int w, int h, BattleView view)
        {
            W = w; H = h; rect = (RectTransform)transform;
            cell = new Image[H, W]; shade = new Image[H, W]; web = new Image[H, W]; veil = new Image[H, W]; shadeA = new float[H, W]; webA = new float[H, W]; veilA = new float[H, W];
            var cells = Ui.Rect("Cells", rect); cells.Place(0, 0, 1, 1);
            tilesRt = Ui.Rect("Tiles", rect).Alone(); tilesRt.Place(0, 0, 1, 1); tilesRt.gameObject.AddComponent<RectMask2D>();
            var top = Ui.Rect("Overlays", rect).Alone(); top.Place(0, 0, 1, 1); top.gameObject.AddComponent<RectMask2D>();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var c = Ui.Kit($"Cell{x}_{y}", cells, "tile_slate"); c.color = (x + y) % 2 == 0 ? CellColor : CellAlt; Put(c.rectTransform, x, y, 1);
                    c.raycastTarget = true; cell[y, x] = c;
                    var inp = c.gameObject.AddComponent<CellInput>(); inp.x = x; inp.y = y; inp.view = view;
                    web[y, x] = Ui.Img("Web", top, Color.white); Art.Set(web[y, x], "Obj/web", Ui.Shock, Color.white); Put(web[y, x].rectTransform, x, y, 0); web[y, x].enabled = false;
                    shade[y, x] = Ui.Img("Shadow", top, Color.white); Art.Set(shade[y, x], "Obj/shadow", Ui.Rounded, new Color(0.18f, 0.05f, 0.25f)); Put(shade[y, x].rectTransform, x, y, 0); shade[y, x].enabled = false;
                    veil[y, x] = Ui.Img("Veil", top, Color.white); Put(veil[y, x].rectTransform, x, y, 0); veil[y, x].enabled = false;
                }
            holes = Ui.Rect("Holes", top); holes.Place(0, 0, 1, 1);
            gash = Ui.Img("Gash", top, Color.white); gash.enabled = false;
            markFrame = Ui.Img("MarkFrame", top, new Color(1, 0.5f, 0.2f), Ui.Outline); markFrame.pixelsPerUnitMultiplier = 0.55f; markFrame.enabled = false;
            aimFrame = Ui.Img("AimFrame", top, new Color(1, 0.8f, 0.3f), Ui.Outline); aimFrame.pixelsPerUnitMultiplier = 0.35f;
            Ui.Img("Fill", aimFrame.transform, new Color(1, 0.75f, 0.3f, 0.2f), Ui.Rounded).rectTransform.Place(0, 0, 1, 1); aimFrame.gameObject.SetActive(false);
            cursor = Ui.Img("Cursor", top, new Color(1, 0.85f, 0.4f), Ui.Outline); cursor.pixelsPerUnitMultiplier = 0.75f; cursor.enabled = false;
        }

        static readonly Color HoleGroove = new Color(0.07f, 0.04f, 0.02f), HoleLip = new Color(0.62f, 0.42f, 0.24f);

        /// <summary>
        /// Форма доски. На месте дыр лежат доски рамы, поверх рун: руны проваливаются под ними, нажать туда нельзя.
        /// Там, где дыра граничит с клеткой, у досок резной край, поэтому видно, что это рама, а не пустая клетка.
        /// </summary>
        public void Shape(Battle b)
        {
            for (int i = holes.childCount - 1; i >= 0; i--) Destroy(holes.GetChild(i).gameObject);
            junk = b.L.junk; foreach (var v in veil) Art.Set(v, b.L.relight > 0 ? "Obj/dark" : "Obj/fog", Ui.Rounded, new Color(0.5f, 0.55f, 0.6f));
            bool Cell(int x, int y) => b.InGrid(x, y) && !b.IsHole(x, y);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    bool h = b.IsHole(x, y); cell[y, x].enabled = !h; if (!h) continue;
                    var r = Ui.Img("Hole", holes, HoleGroove).rectTransform; Put(r, x, y, -1);
                    for (int k = 0; k < 3; k++)
                    {
                        float tone = 0.5f + 0.06f * ((x * 2 + y * 3 + k * 5) % 3);
                        var p = Ui.Img("Plank", r, new Color(tone, tone, tone), Ui.Plank).rectTransform; p.Place(0, k / 3f, 1, (k + 1) / 3f); p.offsetMin = new Vector2(0, 1.5f); p.offsetMax = new Vector2(0, -1.5f);
                        if ((y + k) % 2 == 1) p.localScale = new Vector3(-1, 1, 1);
                    }
                    bool left = Cell(x - 1, y), right = Cell(x + 1, y), up = Cell(x, y - 1), down = Cell(x, y + 1);
                    void Edge(int side, float from, float to, Color c)
                    {
                        var e = Ui.Img("Edge", r, c).rectTransform;
                        // Край не заходит на соседний край, чтобы углы были чистыми.
                        float l = left ? from : 0, rt = right ? from : 0, t = up ? from : 0, d = down ? from : 0;
                        if (side < 2) { float ax = side; e.anchorMin = new Vector2(ax, 0); e.anchorMax = new Vector2(ax, 1); e.offsetMin = new Vector2(side == 0 ? from : -to, d); e.offsetMax = new Vector2(side == 0 ? to : -from, -t); }
                        else { float ay = side - 2; e.anchorMin = new Vector2(0, ay); e.anchorMax = new Vector2(1, ay); e.offsetMin = new Vector2(l, side == 2 ? from : -to); e.offsetMax = new Vector2(-rt, side == 2 ? to : -from); }
                    }
                    for (int s = 0; s < 4; s++) if (s == 0 ? left : s == 1 ? right : s == 2 ? down : up) { Edge(s, 5, 11, Color.Lerp(HoleLip, HoleGroove, s == 3 || s == 0 ? 0 : 0.45f)); Edge(s, 11, 14, HoleGroove); }
                    // Внутренний угол: сбоку и сверху дыры, а по диагонали клетка.
                    for (int c = 0; c < 4; c++)
                    {
                        int dx = c % 2 == 0 ? -1 : 1, dy = c < 2 ? -1 : 1; if ((dx < 0 ? left : right) || (dy < 0 ? up : down) || !Cell(x + dx, y + dy)) continue;
                        void Corner(float size, Color col) { var q = Ui.Img("Corner", r, col).rectTransform; q.anchorMin = q.anchorMax = q.pivot = new Vector2(dx < 0 ? 0 : 1, dy < 0 ? 1 : 0); q.sizeDelta = Vector2.one * size; q.anchoredPosition = Vector2.zero; }
                        Corner(14, HoleGroove); Corner(11, HoleLip); Corner(5, HoleGroove);
                    }
                }
        }

        static readonly Color StrikeFrame = new Color(1, 0.5f, 0.2f), CaveFrame = new Color(0.95f, 0.75f, 0.35f);

        /// <summary>
        /// Линия, по которой ударит босс, или столбец, где трещит свод (cave). null — отметки нет.
        /// Рисунок один на всю линию: три раны от когтей или трещина. Он прорезается от края до края.
        /// </summary>
        public void Mark(List<Cell> line, bool cave = false)
        {
            bool on = line != null && line.Count > 0;
            markFrame.enabled = on;
            if (!on) { marked.Clear(); if (ripT >= 1) gash.enabled = false; return; }
            if (gash.enabled && ripT >= 1 && Same(line)) return;
            marked = new List<Cell>(line); gashT = 0; ripT = 1;
            int x0 = W, x1 = 0, y0 = H, y1 = 0;
            foreach (var c in line) { x0 = Mathf.Min(x0, c.x); x1 = Mathf.Max(x1, c.x); y0 = Mathf.Min(y0, c.y); y1 = Mathf.Max(y1, c.y); }
            bool row = y0 == y1;
            Art.Set(gash, cave ? "Kit/Obj/fissure" : row ? "Kit/Obj/gash_row" : "Kit/Obj/gash_col", Ui.Claw, Color.red);
            gash.enabled = true; gash.rectTransform.localScale = Vector3.one; gash.type = Image.Type.Filled; gash.fillAmount = 0;
            gash.fillMethod = row ? Image.FillMethod.Horizontal : Image.FillMethod.Vertical;
            gash.fillOrigin = row ? (int)Image.OriginHorizontal.Left : (int)Image.OriginVertical.Top;
            markFrame.color = cave ? CaveFrame : StrikeFrame;
            foreach (var r in new[] { gash.rectTransform, markFrame.rectTransform })
            {
                r.anchorMin = new Vector2((float)x0 / W, 1 - (y1 + 1f) / H); r.anchorMax = new Vector2((x1 + 1f) / W, 1 - (float)y0 / H); r.offsetMin = r.offsetMax = Vector2.zero;
            }
        }

        bool Same(List<Cell> line)
        {
            if (line.Count != marked.Count) return false;
            for (int i = 0; i < line.Count; i++) if (!line[i].Equals(marked[i])) return false;
            return true;
        }

        /// <summary>Удар прошёл: раны вспыхивают, расходятся и гаснут.</summary>
        public void Rip() { if (gash.enabled) ripT = 0; Mark(null); }

        void TickGash(float dt, float now)
        {
            if (markFrame.enabled) { var c = markFrame.color; c.a = 0.3f + 0.15f * Mathf.Sin(now * 6); markFrame.color = c; }
            if (!gash.enabled) return;
            if (gashT < 1) { gashT = Mathf.Min(1, gashT + dt / GashTime); gash.fillAmount = Ease.Out(gashT); }
            if (ripT >= 1) { gash.color = new Color(1, 1, 1, 0.9f + 0.1f * Mathf.Sin(now * 6)); return; }
            ripT = Mathf.Min(1, ripT + dt / RipTime);
            float wide = 1 + 0.9f * Ease.Out(ripT); bool flat = gash.fillMethod == Image.FillMethod.Horizontal;
            gash.rectTransform.localScale = flat ? new Vector3(1.04f, wide, 1) : new Vector3(wide, 1.04f, 1);
            gash.color = new Color(1, 1, 1, 1 - ripT * ripT);
            if (ripT >= 1) gash.enabled = false;
        }

        /// <summary>Рамка отмеченной линии.</summary>
        public RectTransform MarkRect => markFrame.rectTransform;

        /// <summary>Клетки отмеченной линии.</summary>
        public List<Cell> Marked() => new List<Cell>(marked);

        void Put(RectTransform r, float x, float y, float pad)
        {
            r.anchorMin = new Vector2(x / W, 1 - (y + 1) / H); r.anchorMax = new Vector2((x + 1) / W, 1 - y / H);
            r.offsetMin = Vector2.one * pad; r.offsetMax = Vector2.one * -pad;
        }

        public Component CellAt(int x, int y) => cell[Mathf.Clamp(y, 0, H - 1), Mathf.Clamp(x, 0, W - 1)];
        public float CellSize => rect.rect.width / W;

        public void Clear()
        {
            foreach (var t in tiles.Values) Destroy(t.rt.gameObject);
            foreach (var r in boulders) Destroy(r.v.rt.gameObject);
            tiles.Clear(); boulders.Clear(); Select(null); Hint(null, null);
            Array.Clear(shadeA, 0, shadeA.Length); Array.Clear(webA, 0, webA.Length); Array.Clear(veilA, 0, veilA.Length);
        }

        /// <summary>Приводит доску к снимку. Возвращает, сколько секунд займёт движение.</summary>
        public float Show(Snapshot s, Move mode)
        {
            if (s == null) return 0;
            float longest = 0; var seen = new HashSet<int>();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    shadeA[y, x] = s.shadow[y, x] ? 1 : 0; webA[y, x] = s.web[y, x] > 0 ? 1 : 0; veilA[y, x] = s.veil[y, x] ? 1 : 0;
                    var t = s.board[y, x]; if (t == null) continue;
                    seen.Add(t.id);
                    bool isNew = !tiles.TryGetValue(t.id, out var v);
                    if (isNew)
                    {
                        v = Create(t.id); tiles[t.id] = v; v.x = x; v.loose = mode == Move.Scatter;
                        if (s.spawn.TryGetValue(t.id, out var from)) v.y = Mathf.Min(from, y);
                        else { v.y = s.made.TryGetValue(t.id, out var at) ? Mathf.Min(at, y) : y; if (mode != Move.Instant && !v.loose) { v.born = 0; if (t.sp != null) onMade?.Invoke(x, (int)v.y, t.c); } }
                    }
                    string key = $"{t.c}:{t.sp}:{t.ice}:{t.rock}:{t.pot}:{t.heart}:{t.bone}:{t.mine}:{t.root}:{t.ghost}:{t.fade}";
                    if (v.key != key)
                    {
                        if (!isNew && mode != Move.Instant) { v.bump = 0; if (t.sp != null && v.kind != t.sp) onMade?.Invoke(x, y, t.c); }
                        v.key = key; v.kind = t.sp; v.rock = t.rock > 0; Paint(v, t);
                    }
                    v.pop = -1; v.fuse = 0; v.cx = x; v.cy = y;
                    if (mode == Move.Instant) { v.x = x; v.y = y; v.moving = false; }
                    else if (v.moving || v.x != x || v.y != y)
                    {
                        float dist = Mathf.Abs(y - v.y) + Mathf.Abs(x - v.x);
                        v.fx = v.x; v.fy = v.y; v.t = 0; v.moving = true; v.fall = mode == Move.Fall && v.x == x && y > v.y;
                        v.dur = v.fall ? FallTime * Mathf.Sqrt(dist) : mode == Move.Swap ? 0.17f : 0.3f;
                        v.delay = v.fall ? FallHang + 0.012f * x : 0;
                        if (v.fall && isNew && s.spawn.TryGetValue(t.id, out var src) && src >= 0)
                        {
                            // Столбец перекрыт льдом: новые руны выходят из-под него по очереди, нижняя первой, иначе они летят стопкой.
                            int before = 0;
                            for (int q = y + 1; q < H; q++) { var under = s.board[q, x]; if (under == null) continue; if (s.spawn.TryGetValue(under.id, out var same) && same == src) before++; else break; }
                            v.delay += before * FallTime; v.born = -v.delay / BornTime; v.rt.SetAsFirstSibling();
                        }
                        longest = Mathf.Max(longest, v.dur + v.delay);
                    }
                    Place(v);
                }
            dead.Clear();
            foreach (var kv in tiles) if (!seen.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (int id in dead)
            {
                var v = tiles[id]; tiles.Remove(id);
                if (v.rock && mode == Move.Fall) longest = Mathf.Max(longest, TumbleOut(v)); else Destroy(v.rt.gameObject);
            }
            return longest;
        }

        /// <summary>Камень с доски не исчезает, а падает поверх рамы за нижний край. Возвращает время падения.</summary>
        float TumbleOut(TileView v)
        {
            v.rt.SetParent(rect, false); v.rt.SetAsLastSibling(); v.body.localScale = Vector3.one; v.body.anchoredPosition = Vector2.zero; v.rt.Alone();
            var r = new Boulder { v = v, y = v.y, dur = FallTime * OutTime * Mathf.Sqrt(H + OutDepth - 1 - v.y), spin = v.id % 2 == 0 ? 35 : -35 };
            boulders.Add(r); return r.dur;
        }

        void TickBoulders(float dt)
        {
            for (int i = boulders.Count - 1; i >= 0; i--)
            {
                var r = boulders[i]; r.t += dt / r.dur; float k = Mathf.Min(1, r.t);
                if (k >= 1) { Destroy(r.v.rt.gameObject); boulders.RemoveAt(i); continue; }
                r.v.y = Mathf.Lerp(r.y, H + OutDepth - 1, k * k); Place(r.v);
                r.v.body.localRotation = Quaternion.Euler(0, 0, r.spin * k * k);
            }
        }

        public bool TryFind(int id, out int x, out int y, out int c)
        {
            x = y = 0; c = -1;
            if (!tiles.TryGetValue(id, out var v)) return false;
            x = v.cx; y = v.cy; c = int.Parse(v.key.Substring(0, v.key.IndexOf(':'))); return true;
        }

        /// <summary>Какая руна сейчас видна в клетке, даже если она ещё падает. null — никакая.</summary>
        public int? RuneAt(int x, int y)
        {
            foreach (var v in tiles.Values) if (v.pop < 0 && Mathf.RoundToInt(v.x) == x && Mathf.RoundToInt(v.y) == y) return v.id;
            return null;
        }

        /// <param name="delay">Руны лопаются волной от середины, а не все разом.</param>
        public void Pop(int id, float delay = 0) { if (!tiles.TryGetValue(id, out var v)) return; if (delay > 0) v.fuse = delay; else v.pop = 0; }
        /// <summary>Руна въезжает в соседнюю и сливается с ней.</summary>
        public void Merge(Cell from, Cell into, float dur)
        {
            foreach (var v in tiles.Values)
            {
                if (v.cx != from.x || v.cy != from.y) continue;
                v.fx = v.x; v.fy = v.y; v.cx = into.x; v.cy = into.y; v.t = v.delay = 0; v.dur = dur; v.fall = false; v.moving = true;
                v.rt.SetAsLastSibling(); return;
            }
        }
        public void Bump(int x, int y) { foreach (var v in tiles.Values) if (v.cx == x && v.cy == y) v.bump = 0; }

        public void Select(Cell? c)
        {
            selected = c; cursor.enabled = c != null;
            if (c is Cell s) Put(cursor.rectTransform, s.x, s.y, -2);
        }

        /// <summary>Рамка прицела: квадрат вокруг клетки, обрезанный краем доски. null — убрать.</summary>
        public void Aim(Cell? c, int radius)
        {
            if (aimFrame == null) return;
            aimFrame.gameObject.SetActive(c != null); if (!(c is Cell a)) return;
            int x0 = Mathf.Max(0, a.x - radius), x1 = Mathf.Min(W, a.x + radius + 1), y0 = Mathf.Max(0, a.y - radius), y1 = Mathf.Min(H, a.y + radius + 1);
            var r = aimFrame.rectTransform; r.anchorMin = new Vector2((float)x0 / W, 1 - (float)y1 / H); r.anchorMax = new Vector2((float)x1 / W, 1 - (float)y0 / H); r.offsetMin = Vector2.one * -4; r.offsetMax = Vector2.one * 4;
        }

        /// <summary>Подсказка хода: две руны покачиваются друг к другу.</summary>
        public void Hint(Cell? a, Cell? b) { hintA = a; hintB = b; hintT = 0; }

        TileView Create(int id)
        {
            var v = new TileView { id = id, rt = Ui.Rect("Tile", tilesRt) };
            v.body = Ui.Rect("Body", v.rt); v.body.Place(0.06f, 0.06f, 0.94f, 0.94f);
            Image Layer(string n, float pad) { var im = Ui.Img(n, v.body, Color.white); im.rectTransform.Place(pad, pad, 1 - pad, 1 - pad); im.preserveAspect = true; im.enabled = false; return im; }
            v.gem = Layer("Gem", 0); v.sp = Layer("Special", -0.03f); v.mine = Layer("Mine", 0); v.root = Layer("Root", -0.08f); v.ash = Layer("Ash", -0.04f); v.ghost = Layer("Ghost", 0.02f); v.ice = Layer("Ice", -0.06f);
            v.mine.rectTransform.Place(0.5f, 0.5f, 1.05f, 1.05f);
            v.num = Ui.Label("Num", v.body, "", 34, Color.white, TextAnchor.LowerRight); v.num.Bold(); v.num.rectTransform.Place(0.3f, -0.04f, 1, 0.42f); v.num.Shade();
            return v;
        }

        static void Layer(Image im, bool on, string path, Sprite fb, Color c) { im.enabled = on; if (on) Art.Set(im, path, fb, c); else im.sprite = null; }

        void Paint(TileView v, Tile t)
        {
            v.gem.enabled = true; string obj = Battle.Obj(t); int n = 0; if (obj == Kind.Bone) obj = junk;
            if (obj != null)
            {
                // Чем меньше осталось ударов, тем больше трещин.
                int hp = obj == "pot" ? t.pot : obj == "heart" ? t.heart : 0; string worn = obj + hp;
                Art.Set(v.gem, "Obj/" + (hp > 0 && hp < 3 && Art.Get("Obj/" + worn) != null ? worn : obj), Ui.Rounded, new Color(0.45f, 0.4f, 0.35f));
                n = Mathf.Max(t.pot, t.heart);
            }
            else if (t.sp == "star") Art.Set(v.gem, "Specials/star", Ui.Star, new Color(1, 0.92f, 0.6f));
            else Art.Gem(v.gem, t.c);
            Layer(v.sp, t.sp == "row" || t.sp == "col" || t.sp == "bomb" || t.sp == "falcon", "Specials/" + t.sp, Ui.Spark, new Color(1, 0.92f, 0.6f));
            // Стрела и Печать — золото поверх руны: руну чуть гасим, стрелу делаем крупнее, чтобы спецруну было видно сразу.
            bool arrow = t.sp == "row" || t.sp == "col", falcon = t.sp == "falcon"; float big = arrow || falcon ? -0.14f : -0.03f;
            // Кольцо Сокола — рама: отверстие в картинке ниже её середины из-за головы, поэтому поднимаем её и отверстие встаёт ровно на руну.
            float up = falcon ? 0.05f : 0, inset = falcon ? 0.05f : 0;
            v.sp.rectTransform.Place(big, big + up, 1 - big, 1 - big + up); v.gem.rectTransform.Place(inset, inset, 1 - inset, 1 - inset);
            if (obj == null && (arrow || t.sp == "bomb")) v.gem.color = new Color(0.68f, 0.68f, 0.68f);
            Layer(v.ice, t.ice > 0, t.ice > 1 ? "Obj/ice2" : "Obj/ice1", Ui.Rounded, new Color(0.75f, 0.9f, 1, 0.45f)); // прозрачность нарисована в самих картинках (Tools~/art/clear_ice.py): над руной лёд почти чистый
            Layer(v.root, t.root > 0, "Obj/root", Ui.Shock, new Color(0.4f, 0.25f, 0.1f));
            Layer(v.mine, t.mine > 0, "Obj/mine", Ui.Circle, new Color(0.1f, 0.1f, 0.1f));
            Layer(v.ash, t.fade > 0, "Obj/ash", Ui.Rounded, new Color(0.3f, 0.26f, 0.24f, 0.7f));
            Layer(v.ghost, t.ghost, "Obj/ghost", Ui.Circle, new Color(0.85f, 0.95f, 1, 0.8f));
            if (t.mine > 0) n = t.mine; else if (t.fade > 0) n = t.fade;
            v.num.text = n > 0 ? n.ToString() : ""; v.num.color = t.mine > 0 && t.mine <= 2 || t.fade == 1 ? new Color(1, 0.45f, 0.3f) : Color.white;
        }

        void Place(TileView v)
        {
            v.rt.anchorMin = new Vector2(v.x / W, 1 - (v.y + 1) / H); v.rt.anchorMax = new Vector2((v.x + 1) / W, 1 - v.y / H);
            v.rt.offsetMin = v.rt.offsetMax = Vector2.zero;
        }

        void Update()
        {
            if (cell == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f), now = Time.time; hintT += dt;
            foreach (var v in tiles.Values)
            {
                if (v.moving)
                {
                    v.t += dt; float k = Mathf.Clamp01((v.t - v.delay) / v.dur), e = v.fall ? k * k : Ease.InOut(k);
                    v.x = Mathf.Lerp(v.fx, v.cx, e); v.y = Mathf.Lerp(v.fy, v.cy, e);
                    if (k >= 1) { v.moving = false; v.x = v.cx; v.y = v.cy; if (v.fall) v.land = 0; }
                    Place(v);
                }
                var s = Vector3.one; var off = Vector2.zero;
                if (v.fuse > 0 && (v.fuse -= dt) <= 0) v.pop = 0;
                if (v.fuse > 0) { float near = Mathf.Clamp01(1 - v.fuse / SwellTime); s *= 1 + 0.2f * near * near; off.y = 0.1f * near * near; } // волна подходит: руна вздымается
                if (v.moving && v.fall && v.t > v.delay) { float rush = Mathf.Clamp01((v.t - v.delay) / 0.3f); s = new Vector3(1 - 0.07f * rush, 1 + 0.12f * rush, 1); } // в полёте вытягивается
                if (v.land < 1) { v.land = Mathf.Min(1, v.land + dt / 0.22f); float q = Mathf.Sin(v.land * Mathf.PI) * (1 - v.land * 0.5f); s = new Vector3(1 + 0.13f * q, 1 - 0.17f * q, 1); off.y = -0.06f * q; }
                if (v.born < 1) { v.born = Mathf.Min(1, v.born + dt / BornTime); s *= Mathf.Max(0.01f, Ease.Back(Mathf.Max(0, v.born))); }
                if (v.bump < 1) { v.bump = Mathf.Min(1, v.bump + dt / 0.28f); s *= 1 + 0.24f * Mathf.Sin(v.bump * Mathf.PI); }
                if (v.pop >= 0) { v.pop = Mathf.Min(1, v.pop + dt / PopTime); s *= v.pop < 0.3f ? 1 + 0.6f * v.pop : Mathf.Max(0.001f, 1.18f * (1 - Ease.In((v.pop - 0.3f) / 0.7f))); }
                else if (selected is Cell c && c.x == v.cx && c.y == v.cy) s *= 1.06f + 0.05f * Mathf.Sin(now * 9);
                else if (hintA is Cell a && hintB is Cell b && (a.x == v.cx && a.y == v.cy || b.x == v.cx && b.y == v.cy))
                {
                    float cyc = Mathf.Repeat(hintT, 1.6f), w = cyc < 0.8f ? Mathf.Sin(cyc / 0.8f * Mathf.PI * 2) * 0.09f : 0;
                    bool first = a.x == v.cx && a.y == v.cy; int sx = (b.x - a.x) * (first ? 1 : -1), sy = (b.y - a.y) * (first ? 1 : -1);
                    off += new Vector2(sx, -sy) * Mathf.Abs(w); s *= 1 + Mathf.Abs(w) * 0.9f;
                }
                if (v.ghost.enabled) v.ghost.rectTransform.anchoredPosition = new Vector2(0, 0.05f * CellSize * Mathf.Sin(now * 2.6f + v.id));
                if (v.sp.enabled) v.sp.rectTransform.localScale = Vector3.one * (1 + 0.04f * Mathf.Sin(now * 3.5f + v.id));
                float tilt = 0; if (v.loose) Spin(v, ref off, ref s, ref tilt);
                if (s != v.size) v.body.localScale = v.size = s;
                if (off != v.shift) { v.shift = off; v.body.anchoredPosition = off * CellSize; }
                if (tilt != v.tilt) { v.tilt = tilt; v.body.localRotation = Quaternion.Euler(0, 0, tilt); }
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Approach(shade[y, x], shadeA[y, x] * (0.88f + 0.12f * Mathf.Sin(now * 1.7f + x * 1.3f + y * 2.1f)), dt);
                    Approach(web[y, x], webA[y, x], dt);
                    Approach(veil[y, x], veilA[y, x], dt);
                }
            TickGash(dt, now); TickBoulders(dt);
            if (aimFrame.gameObject.activeSelf) { var c = aimFrame.color; c.a = 0.7f + 0.3f * Mathf.Sin(now * 9); aimFrame.color = c; }
            if (cursor.enabled) { var c = cursor.color; c.a = 0.75f + 0.25f * Mathf.Sin(now * 8); cursor.color = c; }
        }

        static void Approach(Image im, float a, float dt)
        {
            if (!im.enabled && a <= 0) return;
            // Прозрачность у готовой картинки, а не цвет вершин: тень дышит каждый кадр, и её сетку не нужно строить заново.
            float now = Mathf.MoveTowards(im.enabled ? im.canvasRenderer.GetAlpha() : 0, a, dt * 3.5f);
            im.enabled = now > 0.001f; im.canvasRenderer.SetAlpha(now);
        }
    }
}
