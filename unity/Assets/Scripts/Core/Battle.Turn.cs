using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    public sealed partial class Battle
    {
        sealed class Extra { public List<Special> specials; public List<Cell> matched; }

        /* ----- Каскад: возвращает шаги для анимации ----- */
        List<Step> Resolve(List<Cell> first, List<Cell> prefer, List<string> msgs, Extra extra = null, HashSet<int> jeff = null)
        {
            var steps = new List<Step>();
            int cascade = 0;
            for (; ; )
            {
                List<Cell> baseCells; var specials = new List<Special>(); var matched = new List<Cell>(); bool combo = false;
                if (first != null)
                {
                    // Совпадения, собранные тем же свайпом, исчезают вместе со спецруной, как в Candy Crush.
                    baseCells = first; first = null;
                    // Звёздный Свет и пары спецрун к этому шагу уже помечены used: они тоже считаются ударом спецруны.
                    combo = baseCells.Any(c => InGrid(c.x, c.y) && board[c.y, c.x]?.sp == "used");
                    if (extra != null) { specials = extra.specials; matched = extra.matched; }
                }
                else
                {
                    var runs = FindRuns(); if (runs.Count == 0) break;
                    foreach (var r in runs) matched.AddRange(r.cells);
                    specials = PlanSpecials(runs, cascade == 0 ? prefer : null);
                    baseCells = matched;
                }
                cascade++; if (cascade > 1) jeff = null;
                var (cells, fired) = Expand(baseCells);
                // «Стихийный след»: сработавшая спецруна добавляет эффект своей стихии.
                var elems = new List<int>();
                if (R.spElem != null && fx != null)
                    foreach (var f in fx) if (f.sp != "star" && f.sp != "jeff" && f.c >= 0 && !elems.Contains(f.c)) elems.Add(f.c);
                bool stone = elems.Contains(1);
                var pop = cells.Select(c => board[c.y, c.x].id).ToList();
                var keep = new HashSet<int>(specials.Select(s => Key(s.x, s.y)));
                // Спецруна задела отмеченный ряд: замах босса сбит, он оглушён.
                bool broke = tele != null && (fired > 0 || combo) && cells.Any(c => tele.Any(p => p.x == c.x && p.y == c.y));
                double dmg = 0, wk = 0; int burned = 0;
                var cracked = new List<Cracked>();
                var inCells = new HashSet<int>(cells.Select(c => Key(c.x, c.y)));
                var stay = new HashSet<int>(); var gone = new List<int>(); var webbed = new HashSet<int>();
                void Crack(int x, int y) { var t = board[y, x]; t.ice--; cracked.Add(new Cracked { x = x, y = y, left = t.ice, kind = "ice" }); keep.Add(Key(x, y)); }
                void HitObj(int x, int y, bool adj)
                {
                    var t = board[y, x]; var k = Obj(t);
                    if (k == "rock") { keep.Add(Key(x, y)); stay.Add(t.id); return; }
                    int left = k == "bone" ? 0 : DecObj(t, k);
                    cracked.Add(new Cracked { x = x, y = y, left = left, kind = k });
                    if (left > 0) { keep.Add(Key(x, y)); stay.Add(t.id); }
                    else if (adj) { gone.Add(t.id); board[y, x] = null; }
                    if (left == 0) { cnt.TryGetValue(k, out var v); cnt[k] = v + 1; }
                    if (left == 0 && k == "heart") EachTile((u, ux, uy) => { if (u.root > 0) { u.root = 0; cracked.Add(new Cracked { x = ux, y = uy, left = 0, kind = "root" }); } });
                }
                foreach (var p in cells)
                {
                    int x = p.x, y = p.y; var t = board[y, x];
                    if (web[y, x] != 0)
                    {
                        web[y, x] = 0; cracked.Add(new Cracked { x = x, y = y, left = 0, kind = "web" });
                        cnt.TryGetValue("web", out var wv); cnt["web"] = wv + 1;
                        if (t != null && t.c >= 0 && t.ice == 0 && t.root == 0) webbed.Add(Key(x, y));
                    }
                    if (t != null && t.root > 0) { t.root = 0; cracked.Add(new Cracked { x = x, y = y, left = 0, kind = "root" }); keep.Add(Key(x, y)); continue; }
                    if (t != null && t.ice > 0) { Crack(x, y); if (stone && t.ice > 0) Crack(x, y); continue; }
                    if (t != null && t.c < 0)
                    {
                        if (shadow[y, x]) { shadow[y, x] = false; burned++; }
                        HitObj(x, y, false);
                        var b = board[y, x];
                        if (stone && b != null && Obj(b) != "rock" && ObjVal(b, Obj(b)) > 0 && stay.Contains(b.id)) { stay.Remove(b.id); keep.Remove(Key(x, y)); HitObj(x, y, false); }
                        continue;
                    }
                    if (shadow[y, x]) { shadow[y, x] = false; burned++; continue; }
                    if (webbed.Contains(Key(x, y))) continue;
                    if (t.sp != "star" && t.sp != "used")
                    {
                        // Стрела Джефа бьёт через руну сильнее и сама Джефа не заряжает.
                        bool arrow = jeff != null && jeff.Contains(Key(x, y));
                        if (!arrow) charge[t.c]++;
                        double d = (arrow ? JeffA() : 1) * (t.c == 2 && Has("forge") ? 1.5 : 1) * Mult(t.c);
                        dmg += d; if (L.weak.HasValue && t.c == L.weak.Value) wk += d;
                    }
                }
                if (cfg.burn == "adjacent")
                    foreach (var p in matched) foreach (var d in DIRS)
                        {
                            int nx = p.x + d[0], ny = p.y + d[1];
                            if (Inside(nx, ny) && shadow[ny, nx]) { shadow[ny, nx] = false; burned++; }
                        }
                // Совпадение рядом со льдом, валуном, котлом или костью снимает один слой (один раз за шаг).
                foreach (var p in matched) foreach (var d in DIRS)
                    {
                        int nx = p.x + d[0], ny = p.y + d[1];
                        if (!Inside(nx, ny) || inCells.Contains(Key(nx, ny)) || !Hard(nx, ny)) continue;
                        inCells.Add(Key(nx, ny));
                        if (Frozen(nx, ny)) Crack(nx, ny);
                        else if (board[ny, nx].root > 0) { board[ny, nx].root = 0; cracked.Add(new Cracked { x = nx, y = ny, left = 0, kind = "root" }); }
                        else HitObj(nx, ny, true);
                    }
                if (cracked.Count > 0) cnt["ice"] += cracked.Count(c => c.kind == "ice" && c.left == 0);
                if (burned > 0) { touched = true; if (Has("blood")) party = Math.Min(maxP, party + 3 * burned); }
                double cm = 1 + R.cascadeBonus * (cascade - 1); dmg *= cm; wk *= cm;
                var elemFx = new List<ElemFx>();
                foreach (int c in elems)
                {
                    var E = R.spElem;
                    if (c == 0) { for (int i = 0; i < 5; i++) charge[i] += E.leafCharge; elemFx.Add(new ElemFx { c = c, t = Loc.T("elem.leaf", E.leafCharge) }); }
                    if (c == 1) elemFx.Add(new ElemFx { c = c, t = Loc.T("elem.stone") });
                    if (c == 2) { dmg *= E.fireMul; wk *= E.fireMul; elemFx.Add(new ElemFx { c = c, t = Loc.T("elem.flame", E.fireMul) }); }
                    if (c == 3) { int h = Math.Min(E.waterHeal, maxP - party); party += h; elemFx.Add(new ElemFx { c = c, t = Loc.T("elem.water", E.waterHeal) }); }
                    if (c == 4 && L.dmg != 0) { timer += E.starTimer; elemFx.Add(new ElemFx { c = c, t = Loc.T("elem.star") }); }
                }
                if (vulnT > 0) { dmg *= R.vulnMul; wk *= R.vulnMul; }
                if (broke) BreakTele(msgs);
                cnt["weak"] += wk;
                if (!RelicSpent()) relic = Math.Min(100, relic + ((cascade > 1 ? R.relicPerCascade : 0) + specials.Count * R.relicPerSpecialMade + fired * R.relicPerSpecialFired) * (Has("bond") ? 1.5 : 1));
                foreach (var p in cells) if (!keep.Contains(Key(p.x, p.y))) board[p.y, p.x] = null;
                var made = new Dictionary<int, int>();
                foreach (var s in specials) { var t = NewTile(s.sp == "star" ? 0 : s.c, s.sp); board[s.y, s.x] = t; made[t.id] = s.y; }
                foeHp -= dmg;
                var iceIds = new HashSet<int>(cracked.Where(c => (c.kind == "ice" || c.kind == "root") && board[c.y, c.x] != null).Select(c => board[c.y, c.x].id));
                iceIds.UnionWith(stay);
                var spawn = Gravity();
                // Камни: выпавшие летят во врага, руны досыпаются, сверху приходят новые камни.
                var dropped = new List<Cell>();
                for (var g = DropRocks(); g.Count > 0; g = DropRocks()) { dropped.AddRange(g); foreach (var kv in Gravity()) spawn[kv.Key] = kv.Value; }
                if (dropped.Count > 0) { SpawnRocks(); msgs?.Add(Loc.T("msg.rocks", L.name, dropped.Count)); }
                if (cascade == 3 && Has("eye")) PlaceSpecial(rand.Pick(new[] { "row", "col" }));
                var stepFx = fx ?? new List<Fx>(); fx = new List<Fx>();
                var popOut = pop.Where(id => !iceIds.Contains(id)).ToList(); popOut.AddRange(gone);
                steps.Add(new Step { pop = popOut, dmg = dmg, wk = wk, cascade = cascade, cracked = cracked, fx = stepFx, dropped = dropped, elemFx = elemFx, snap = TakeSnapshot(spawn, made) });
                if (Done()) break;
            }
            cnt.TryGetValue("maxCas", out var mc); cnt["maxCas"] = Math.Max(mc, cascade);
            if (cascade >= 3) msgs?.Add(Loc.T("msg.cascade", cascade));
            return steps;
        }

        /* ----- Ход игрока ----- */
        public string CanSwap(Cell a, Cell b)
        {
            if (status != "play") return "over";
            if (!Inside(a.x, a.y) || !Inside(b.x, b.y)) return "outside";
            if (shadow[a.y, a.x] || shadow[b.y, b.x]) return "shadow";
            if (Frozen(a.x, a.y) || Frozen(b.x, b.y)) return "ice";
            if (board[a.y, a.x].root > 0 || board[b.y, b.x].root > 0) return "root";
            if (Stuck(a.x, a.y) || Stuck(b.x, b.y)) return "rock";
            if (Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y) != 1 && !free) return "far";
            return null;
        }

        public ActionResult Swap(Cell a, Cell b)
        {
            var why = CanSwap(a, b);
            if (why != null) return new ActionResult { ok = false, reason = why };
            int x1 = a.x, y1 = a.y, x2 = b.x, y2 = b.y; var msgs = new List<string>();
            bool adj = Math.Abs(x1 - x2) + Math.Abs(y1 - y2) == 1;
            var t1 = board[y1, x1]; var t2 = board[y2, x2];
            SwapRaw(x1, y1, x2, y2);
            var swapped = TakeSnapshot();
            List<Cell> first = null;
            Extra extra = null;
            // Фигуры, которые свайп собрал вместе со спецруной (линия из 4–5, T/L, квадрат), дают свою спецруну
            // и тогда, когда срабатывают Сокол, Звёздный Свет или пара спецрун.
            var runsAll = FindRuns(); var shapeCells = runsAll.SelectMany(r => r.cells).ToList();
            Extra Shapes() => new Extra { specials = PlanSpecials(runsAll, new List<Cell> { a, b }), matched = shapeCells.ToList() };
            if ((t1.sp == "falcon" || t2.sp == "falcon") && t1.sp != "star" && t2.sp != "star" && (t1.sp != null && t2.sp != null && t1.sp != "used" && t2.sp != "used"))
            {
                // Сокол летит в сторону свайпа из клетки, куда его передвинули.
                bool f1 = t1.sp == "falcon"; int sx = Math.Sign(x2 - x1), sy = Math.Sign(y2 - y1);
                int dx, dy; if (Math.Abs(x2 - x1) >= Math.Abs(y2 - y1)) { dx = sx; dy = 0; } else { dx = 0; dy = sy; }
                if (!f1) { dx = -dx; dy = -dy; }
                int fx_ = f1 ? x2 : x1, fy = f1 ? y2 : y1;
                var other = f1 ? t2 : t1; var joined = shapeCells; extra = Shapes();
                board[fy, fx_].sp = "used";
                fx = new List<Fx> { new Fx { sp = "falcon", x = fx_, y = fy, dx = dx, dy = dy, c = board[fy, fx_].c } }; cnt["falcon"]++;
                first = Ray(fx_, fy, dx, dy);
                if (other.sp != null && other.sp != "used") first.Add(f1 ? new Cell(x1, y1) : new Cell(x2, y2));
                if (other.sp == "row" || other.sp == "col")
                {
                    // Сокол + Стрела: три полные линии по направлению сдвига.
                    other.sp = "used"; first = new List<Cell>();
                    for (int d = -1; d <= 1; d++)
                    {
                        if (dx != 0) { for (int i = 0; i < W; i++) first.Add(new Cell(i, fy + d)); }
                        else { for (int i = 0; i < H; i++) first.Add(new Cell(fx_ + d, i)); }
                    }
                    first = first.Where(c => Inside(c.x, c.y)).ToList();
                    msgs.Add(Loc.T(dx != 0 ? "msg.falconarrow.rows" : "msg.falconarrow.cols"));
                }
                else if (other.sp == "falcon") { other.sp = "used"; first.AddRange(Ray(f1 ? x1 : x2, f1 ? y1 : y2, -dx, -dy)); msgs.Add(Loc.T("msg.falcon2")); }
                else msgs.Add(Loc.T(other.sp != null ? "msg.falcon.carry" : "msg.falcon"));
                first.AddRange(joined);
            }
            else if (t1.sp != null && t2.sp != null && adj) { extra = Shapes(); first = ComboCells(t1, t2, x2, y2, msgs); first.AddRange(shapeCells); }
            else if (t1.sp == "star" || t2.sp == "star")
            {
                var other = t1.sp == "star" ? t2 : t1; var star = t1.sp == "star" ? new Cell(x2, y2) : new Cell(x1, y1);
                first = new List<Cell> { star }; first.AddRange(shapeCells); extra = Shapes();
                EachTile((t, xx, yy) => { if (t.sp != "star" && t.c == other.c && Obj(t) == Obj(other)) first.Add(new Cell(xx, yy)); });
                board[star.y, star.x].sp = "used";
            }
            if (first == null && FindRuns().Count == 0 && !free)
            {
                SwapRaw(x1, y1, x2, y2);
                return new ActionResult { ok = false, reason = "nomatch", swapped = swapped, back = TakeSnapshot() };
            }
            free = false; fresh = false; moves--; turns++; touched = false;
            var res = new ActionResult { msgs = msgs };
            res.steps.Add(new Step { snap = swapped });
            if (preStep != null) { res.steps.Add(new Step { convert = true, snap = preStep }); preStep = null; }
            if (first != null) res.steps.AddRange(Resolve(first, null, msgs, extra));
            res.steps.AddRange(Resolve(null, new List<Cell> { a, b }, msgs));
            EndTurn(msgs);
            return res;
        }

        static string JsSortJoin(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? a + "+" + b : b + "+" + a;

        List<Cell> ComboCells(Tile t1, Tile t2, int x, int y, List<string> msgs)
        {
            string s = JsSortJoin(t1.sp, t2.sp); var o = new List<Cell> { new Cell(x, y) };
            var other = t1.sp == "star" ? t2 : t1; string osp = other.sp;
            t1.sp = t2.sp = "used";
            void Row(int yy) { for (int i = 0; i < W; i++) o.Add(new Cell(i, yy)); }
            void Col(int xx) { for (int i = 0; i < H; i++) o.Add(new Cell(xx, i)); }
            if (s == "star+star") { EachTile((t, xx, yy) => o.Add(new Cell(xx, yy))); msgs.Add(Loc.T("msg.starstar")); }
            else if (s.Contains("star"))
            {
                // Звёздный Свет копирует спецруну на все руны её цвета, и все они срабатывают.
                int k = 0;
                EachTile((t, xx, yy) =>
                {
                    if (t.c != other.c || Obj(t) != null || shadow[yy, xx]) return;
                    if (t.sp == null) t.sp = osp == "row" || osp == "col" ? (k++ % 2 == 1 ? "col" : "row") : osp;
                    o.Add(new Cell(xx, yy));
                });
                preStep = TakeSnapshot();
                msgs.Add(Loc.T(osp == "row" || osp == "col" ? "msg.starcopy.arrow" : osp == "bomb" ? "msg.starcopy.seal" : osp == "falcon" ? "msg.starcopy.falcon" : "msg.starcopy.other"));
            }
            else if (s == "bomb+bomb") { for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) o.Add(new Cell(x + dx, y + dy)); msgs.Add(Loc.T("msg.seal2")); }
            else if (s.Contains("bomb")) { for (int d = -1; d <= 1; d++) { if (y + d >= 0 && y + d < H) Row(y + d); if (x + d >= 0 && x + d < W) Col(x + d); } msgs.Add(Loc.T("msg.arrowseal")); }
            else { Row(y); Col(x); msgs.Add(Loc.T("msg.arrow2")); }
            return o.Where(c => Inside(c.x, c.y)).ToList();
        }

        void EndTurn(List<string> msgs)
        {
            strike = null; heal = 0; bite = 0; booms = new List<Cell>();
            if (WoundedN() > 0) woundTurns++;
            if (CheckEnd()) return;
            // Крысиные мины: каждый ход таймер −1, на нуле взрыв бьёт отряд.
            int boom = 0;
            EachTile((t, x, y) => { if (t.mine > 0 && --t.mine <= 0) { t.mine = 0; boom += L.mineDmg > 0 ? L.mineDmg : 12; booms.Add(new Cell(x, y)); } });
            if (boom > 0) { party -= boom; strike = new Strike { dmg = boom, mine = true }; msgs.Add(Loc.T("msg.mine", boom)); }
            // Тень кусает отряд каждый ход: чем её больше, тем сильнее.
            int dark = ShadowCount();
            if (dark > 0 && R.shadowBite > 0) { bite = JsMath.Ceil(dark * R.shadowBite - 1e-9); party -= bite; msgs.Add(Loc.T("msg.bite", bite)); }
            // Котёл шаманки лечит врага каждый ход, пока цел.
            int pots = Count("pot");
            if (pots > 0 && foeHp < foeMax) { double h = Math.Min(foeMax - foeHp, pots * (L.potHeal > 0 ? L.potHeal : 6)); foeHp += h; heal = h; msgs.Add(Loc.T("msg.pot", h)); }
            if (armorT > 0) armorT--;
            if (vulnT > 0) vulnT--;
            // Корни растут каждые rootEvery ходов, пока цело Сердце древня.
            if (Count("heart") > 0 && L.rootEvery > 0 && (++rootT) >= L.rootEvery) { rootT = 0; if (GrowRoot() != null) msgs.Add(Loc.T("msg.roots")); }
            if (CheckEnd()) return;
            timer--;
            if (timer <= 0)
            {
                timer = L.every; strikes++;
                bool big = tele != null;
                var prev = strike;
                strike = new Strike { dmg = prev != null ? prev.dmg : 0, big = big };
                if (shield > 0)
                {
                    shield--; strike.blocked = prev == null;
                    int c = CounterDmg(); foeHp -= c; strike.counter = c;
                    msgs.Add(Loc.T("msg.block", L.name, c));
                }
                else if (L.dmg != 0) { int d = JsMath.Round(L.dmg * (big ? R.bigDmg : 1) * (Has("skin") ? 0.75 : 1)); party -= d; strike.dmg += d; msgs.Add(Loc.T("msg.strike", L.name, d)); }
                if (big) LandBig(msgs);
                else if (L.armor > 0) { armorT = L.armor; msgs.Add(Loc.T("msg.armor", L.name, L.armor)); }
                for (int i = 0; i < L.mineOnStrike; i++) if (PlaceMine() != null && i == 0) msgs.Add(Loc.T("msg.mineplant"));
                for (int i = 0; i < L.webOnStrike; i++) if (AddWeb() != null && i == 0) msgs.Add(Loc.T("msg.web", L.name));
                for (int i = 0; i < L.bones; i++) if (PlaceObj(new Tile { bone = 1 }) != null && i == 0) msgs.Add(Loc.T("msg.bones", L.name));
                if (L.boss == true) AddShadow();
                for (int i = 0; i < L.shadowOnStrike; i++) { AddShadow(); if (i == 0) msgs.Add(Loc.T("msg.shadowstrike", L.name)); }
                for (int i = 0; i < L.freeze; i++) { var c = Freeze(1); if (c != null && i == 0) msgs.Add(Loc.T("msg.freeze", L.name)); }
            }
            PhaseCheck(msgs);
            AimBig(msgs);
            if (L.spread == false) { }
            else if (touched) spreadT = 0;
            else if (++spreadT >= cfg.spread)
            {
                spreadT = 0;
                for (int i = 0; i < 1 + run.whisper / 2; i++) SpreadShadow();
            }
            if (CheckEnd()) return;
            if (!HasMove()) { Shuffle(); msgs.Add(Loc.T("msg.shuffle")); }
        }

        /* ----- Большой удар босса (L.big): за 2 хода отмечает ряд или столбец. Спецруна, задевшая отметку, сбивает замах:
           удара нет, босс оглушён на R.vulnBreak хода и получает урон ×R.vulnMul. Если удар прошёл, окно короче: R.vulnHit. ----- */
        bool BigNext() => L.big != null && foeHp <= foeMax * R.bigAt && vulnT == 0 && strikes % (foeHp <= foeMax * R.rageAt ? 1 : 2) == 0;

        void AimBig(List<string> msgs)
        {
            if (tele != null || timer > 2 || !BigNext()) return;
            var lines = new List<List<Cell>>();
            for (int y = 0; y < H; y++) lines.Add(Enumerable.Range(0, W).Select(x => new Cell(x, y)).ToList());
            for (int x = 0; x < W; x++) lines.Add(Enumerable.Range(0, H).Select(y => new Cell(x, y)).ToList());
            var ok = lines.Select(l => l.Where(c => Inside(c.x, c.y)).ToList()).Where(l => l.Count(c => Plain(board[c.y, c.x])) >= 5).ToList();
            if (ok.Count == 0) return;
            tele = rand.Pick(ok);
            msgs?.Add(Loc.T("msg.big.aim", L.name));
        }

        void BreakTele(List<string> msgs)
        {
            tele = null; broken++; strikes++;
            vulnT = R.vulnBreak + 1; armorT = 0; timer = L.every + 1;
            msgs?.Add(Loc.T("msg.big.broken", L.name, R.vulnMul, R.vulnBreak));
        }

        void LandBig(List<string> msgs)
        {
            foreach (var p in tele)
            {
                var t = board[p.y, p.x]; if (!Plain(t) || shadow[p.y, p.x]) continue;
                if (L.big.kind == "ice") t.ice = 1;
                if (L.big.kind == "web") web[p.y, p.x] = 1;
                if (L.big.kind == "bone" && rand.Next() < .6) board[p.y, p.x] = new Tile { id = nextId++, c = -1, bone = 1 };
            }
            tele = null; vulnT = R.vulnHit;
            msgs.Add(Loc.T("msg.big.hit", L.name, R.vulnMul, R.vulnHit));
        }

        // Поворот босса: на заданной доле жизней он меняет слабость и правила.
        void PhaseCheck(List<string> msgs)
        {
            var p = L.phase2;
            if (p == null || phase != 1 || foeHp > foeMax * (double)p["at"] || foeHp <= 0) return;
            phase = 2;
            L = L.WithPhase(p);
            int fr = p["freeze"] != null ? (int)p["freeze"] : 0;
            for (int i = 0; i < fr; i++) Freeze(1);
            msgs?.Add((string)p["msg"]);
        }

        public bool CheckEnd()
        {
            if (Done()) { status = "win"; return true; }
            if (party <= 0) { status = "lose"; reason = Loc.T("reason.party"); return true; }
            if (moves <= 0) { status = "lose"; reason = Loc.T(L.goal == "rocks" || L.goal == "ice" || L.goal == "shadow" ? "reason." + L.goal : "reason.moves"); return true; }
            return false;
        }
    }
}
