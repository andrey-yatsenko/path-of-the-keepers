using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Каскад: руны исчезают, помехи трескаются, доска досыпается, пока есть совпадения.</summary>
    public sealed partial class Battle
    {
        /// <summary>С чего начинается шаг каскада: клетки удара, собранные фигуры и спецруны из них.</summary>
        sealed class Blast
        {
            public List<Cell> cells;
            public List<Cell> matched = new List<Cell>();
            public List<Special> specials = new List<Special>();
            /// <summary>Собранные фигуры: по ним на экране бежит волна.</summary>
            public List<RunLine> runs = new List<RunLine>();
            /// <summary>Клетки, в которые попал Джеф.</summary>
            public List<Cell> arrows = new List<Cell>();
            /// <summary>Молот: помеха в клетке удара ломается сразу целиком, сколько бы слоёв ни было.</summary>
            public bool crush;
        }

        /// <summary>Сработавшие спецруны текущего шага, для анимации.</summary>
        List<Fx> fx = new List<Fx>();
        /// <summary>Слияние двух спецрун, с которого начался ход, для анимации.</summary>
        Combo combo;

        /// <summary>Доигрывает каскад до конца. first — готовый удар, иначе каскад начинают совпадения на доске.</summary>
        List<Step> Resolve(Blast first, List<string> msgs, List<Cell> prefer = null)
        {
            var steps = new List<Step>();
            for (var blast = first ?? FindBlast(prefer); blast != null; blast = Done() ? null : FindBlast(null))
                steps.Add(new CascadeStep(this, blast, steps.Count + 1).Play(msgs));
            if (steps.Count > cnt.GetValueOrDefault("maxCas")) cnt["maxCas"] = steps.Count;
            if (steps.Count >= 3) msgs.Add(Loc.T("msg.cascade", steps.Count));
            return steps;
        }

        Blast FindBlast(List<Cell> prefer)
        {
            var runs = FindRuns();
            if (runs.Count == 0) return null;
            var cells = runs.SelectMany(r => r.cells).ToList();
            return new Blast { cells = cells, matched = cells, specials = PlanSpecials(runs, prefer), runs = runs };
        }

        /// <summary>Один шаг каскада: собирает урон и трещины, затем меняет доску.</summary>
        sealed class CascadeStep
        {
            readonly Battle b; readonly Blast blast; readonly int number;
            readonly List<Cell> cells; readonly int fired;
            /// <summary>«Стихийный след»: сработавшая спецруна добавляет эффект своей стихии.</summary>
            readonly List<int> elements;
            readonly List<Cracked> cracked = new List<Cracked>();
            readonly List<ElemFx> elemFx = new List<ElemFx>();
            /// <summary>Клетки, которые не очищаются: в них осталась помеха или появится спецруна.</summary>
            readonly HashSet<Cell> keep;
            /// <summary>Плитки, которые пережили шаг, и предметы, разбитые совпадением рядом.</summary>
            readonly HashSet<int> survivors = new HashSet<int>(); readonly List<int> broken = new List<int>();
            readonly List<Cell> burned = new List<Cell>();
            double damage, weakDamage;

            public CascadeStep(Battle battle, Blast blast, int number)
            {
                b = battle; this.blast = blast; this.number = number;
                keep = new HashSet<Cell>(blast.specials.Select(s => new Cell(s.x, s.y)));
                (cells, fired) = b.Expand(blast.cells);
                elements = b.fx.Where(f => f.sp != Sp.Star && f.sp != Sp.Jeff && f.c >= 0).Select(f => f.c).Distinct().ToList();
            }

            public Step Play(List<string> msgs)
            {
                var popped = cells.Select(c => b.At(c).id).ToList();
                bool breaksStrike = b.tele != null && SpecialHit() && cells.Any(b.tele.Contains);
                foreach (var c in cells) HitCell(c);
                HitNeighbours();
                b.Tally(Kind.Ice, cracked.Count(c => c.kind == Kind.Ice && c.left == 0));
                if (burned.Count > 0) { b.burnedThisTurn = true; if (b.Has("blood")) b.Heal(3 * burned.Count); }
                Scale(1 + R.cascadeBonus * (number - 1));
                foreach (int element in elements) ApplyElement(element);
                if (b.vulnT > 0) Scale(R.vulnMul);
                if (breaksStrike) b.BreakTele(msgs);
                if (b.cave != null && SpecialHit() && cells.Any(b.cave.Contains)) b.PropCave(msgs);
                b.Tally("weak", weakDamage);
                ChargeRelic();
                Scale(b.Shielded ? 0 : 1);
                b.HitFoe(damage);

                var made = ClearCells();
                foreach (var c in cracked.Where(c => c.kind == Kind.Ice || c.kind == Kind.Root))
                    if (b.board[c.y, c.x] != null) survivors.Add(b.board[c.y, c.x].id);
                var (spawn, dropped) = Fall(msgs);
                if (number == 3 && b.Has("eye")) b.PlaceSpecial(b.rand.Pick(new[] { Sp.Row, Sp.Col }));

                var step = new Step
                {
                    pop = popped.Where(id => !survivors.Contains(id)).Concat(broken).ToList(),
                    dmg = damage, wk = weakDamage, cascade = number, cracked = cracked, fx = b.fx, elemFx = elemFx,
                    dropped = dropped, burned = burned, snap = b.TakeSnapshot(spawn, made), runs = blast.runs, combo = b.combo,
                };
                b.fx = new List<Fx>(); b.combo = null;
                return step;
            }

            /// <summary>Пары спецрун и Звёздный Свет к этому шагу уже помечены Used, они тоже удар спецруны.</summary>
            bool SpecialHit() => fired > 0 || blast.cells.Any(c => b.Inside(c) && b.At(c)?.sp == Sp.Used);

            /// <summary>Сколько слоёв помехи снимает удар: Каменный след — два, Молот — все.</summary>
            int Blows(Cell c) => blast.crush && blast.cells.Contains(c) ? int.MaxValue : elements.Contains(Rune.Stone) ? 2 : 1;
            void Scale(double k) { damage *= k; weakDamage *= k; }
            void Crack(Cell c, string kind, int left) => cracked.Add(new Cracked { x = c.x, y = c.y, kind = kind, left = left });

            /* ----- Удар по клетке ----- */
            void HitCell(Cell c)
            {
                var t = b.At(c);
                if (b.Veiled(c)) { LiftVeil(c); Survive(c, t); return; }
                bool web = b.web[c.y, c.x] != 0;
                if (web) { b.web[c.y, c.x] = 0; Crack(c, Kind.Web, 0); b.Tally(Kind.Web); }
                if (t.root > 0) { CutRoot(c); keep.Add(c); return; }
                if (t.ice > 0) { for (int i = Blows(c); i > 0 && t.ice > 0; i--) CrackIce(c); return; }
                bool dark = b.Dark(c);
                if (dark) { b.shadow[c.y, c.x] = false; burned.Add(c); }
                if (t.ghost) CatchGhost(c, t);
                if (t.c < 0) { for (int i = Blows(c); i > 0 && HitObject(c, false) > 0; i--) { } return; }
                // Паутина и Тень забирают удар руны на себя.
                if (!web && !dark && t.sp != Sp.Star && t.sp != Sp.Used) HitRune(t.c, blast.arrows.Contains(c));
            }

            /// <summary>Стрела Джефа бьёт через руну сильнее и сама Джефа не заряжает.</summary>
            void HitRune(int color, bool arrow)
            {
                if (!arrow) b.charge[color]++;
                if (color == Rune.Water) b.watered = true;
                if (b.L.goal == Goal.Collect && color == b.L.collect) b.collected++;
                if (color == Rune.Star && !b.InParty(Hero.Charles)) AddRelic(R.relicPerStar);
                double d = (arrow ? b.JeffA() : 1) * (color == Rune.Flame && b.Has("forge") ? 1.5 : 1) * b.Mult(color);
                damage += d;
                if (color == b.L.weak) weakDamage += d;
            }

            /// <summary>Совпадение рядом снимает с помехи один слой, один раз за шаг.</summary>
            void HitNeighbours()
            {
                foreach (var c in blast.matched.SelectMany(b.LitFrom)) if (b.Inside(c)) LiftVeil(c);
                var hit = new HashSet<Cell>(cells);
                foreach (var m in blast.matched)
                    foreach (var d in Dirs)
                    {
                        var c = m.Step(d);
                        if (!b.Inside(c) || !b.Hard(c.x, c.y) || !hit.Add(c)) continue;
                        if (b.At(c).ice > 0) CrackIce(c);
                        else if (b.At(c).root > 0) CutRoot(c);
                        else HitObject(c, true);
                    }
            }

            /// <summary>Скрытая клетка открывается. Освещённая в темноте ещё и светит дольше.</summary>
            void LiftVeil(Cell c)
            {
                if (b.Veiled(c)) { Crack(c, Kind.Veil, 0); b.Tally(Kind.Veil); }
                b.Unveil(c);
            }

            void CatchGhost(Cell c, Tile t)
            {
                t.ghost = false; b.ghostsGot++;
                Crack(c, Kind.Ghost, 0); b.Tally(Kind.Ghost);
            }

            void CrackIce(Cell c) { Crack(c, Kind.Ice, --b.At(c).ice); keep.Add(c); }
            void CutRoot(Cell c) { b.At(c).root = 0; Crack(c, Kind.Root, 0); }

            /// <summary>Снимает слой с предмета и возвращает, сколько осталось. Камень не ломается.</summary>
            int HitObject(Cell c, bool fromNeighbour)
            {
                var t = b.At(c); string kind = Obj(t);
                if (kind == Kind.Rock) { Survive(c, t); return 0; }
                int left = kind == Kind.Pot ? --t.pot : kind == Kind.Heart ? --t.heart : 0;
                Crack(c, kind, left);
                if (left > 0) { Survive(c, t); return left; }
                keep.Remove(c); survivors.Remove(t.id);
                if (fromNeighbour) { broken.Add(t.id); b.board[c.y, c.x] = null; }
                b.Tally(kind);
                if (kind == Kind.Heart) b.CellsWhere((u, _) => u.root > 0).ForEach(CutRoot);
                return 0;
            }

            void Survive(Cell c, Tile t) { keep.Add(c); survivors.Add(t.id); }

            /* ----- Эффекты шага ----- */
            void ApplyElement(int element)
            {
                var e = R.spElem; string text = null;
                switch (element)
                {
                    case Rune.Leaf: for (int i = 0; i < Hero.Count; i++) b.charge[i] += e.leafCharge; text = Loc.T("elem.leaf", e.leafCharge); break;
                    case Rune.Stone: text = Loc.T("elem.stone"); break;
                    case Rune.Flame: Scale(e.fireMul); text = Loc.T("elem.flame", e.fireMul); break;
                    case Rune.Water: b.Heal(e.waterHeal); text = Loc.T("elem.water", e.waterHeal); break;
                    case Rune.Star: if (b.L.dmg == 0) return; b.timer += e.starTimer; text = Loc.T("elem.star"); break;
                }
                elemFx.Add(new ElemFx { c = element, t = text });
            }

            void ChargeRelic()
            {
                AddRelic((number > 1 ? R.relicPerCascade : 0) + blast.specials.Count * R.relicPerSpecialMade + fired * R.relicPerSpecialFired);
            }

            void AddRelic(double gain)
            {
                if (!b.RelicSpent()) b.relic = Math.Min(RelicFull, b.relic + gain * (b.Has("bond") ? 1.5 : 1));
            }

            /* ----- Доска после удара ----- */
            /// <summary>Убирает сбитые руны и ставит новые спецруны. Возвращает ряд, где каждая появилась.</summary>
            Dictionary<int, int> ClearCells()
            {
                foreach (var c in cells) if (!keep.Contains(c)) b.board[c.y, c.x] = null;
                var made = new Dictionary<int, int>();
                foreach (var s in blast.specials)
                {
                    var t = b.NewTile(s.sp == Sp.Star ? 0 : s.c, s.sp);
                    b.board[s.y, s.x] = t; made[t.id] = s.y;
                }
                return made;
            }

            /// <summary>Руны падают. Камни на нижнем краю выпадают во врага, сверху приходят новые.</summary>
            (Dictionary<int, int> spawn, List<Cell> dropped) Fall(List<string> msgs)
            {
                var spawn = b.Gravity(); var dropped = new List<Cell>();
                for (var rocks = b.DropRocks(); rocks.Count > 0; rocks = b.DropRocks())
                {
                    dropped.AddRange(rocks);
                    foreach (var fresh in b.Gravity()) spawn[fresh.Key] = fresh.Value;
                }
                if (dropped.Count > 0) { b.SpawnRocks(); msgs.Add(Loc.T("msg.rocks", b.L.name, dropped.Count)); }
                return (spawn, dropped);
            }
        }

        void Heal(int hp) => party = Math.Min(maxP, party + hp);
    }
}
