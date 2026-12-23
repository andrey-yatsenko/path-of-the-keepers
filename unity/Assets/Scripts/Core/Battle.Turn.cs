using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Ход игрока и ответ врага.</summary>
    public sealed partial class Battle
    {
        /// <summary>Сколько ходов подряд можно не трогать Тень, прежде чем она расползётся.</summary>
        const int ShadowSpreadTurns = 2;
        const double BoneChance = 0.6;

        /// <summary>Снимок между свайпом и ударом: Звёздный Свет превратил руны в спецруны.</summary>
        Snapshot convertedBoard;

        /* ----- Ход игрока ----- */
        /// <summary>Почему нельзя поменять клетки местами, null — можно.</summary>
        public string CanSwap(Cell a, Cell b)
        {
            if (status != "play") return "over";
            if (!Inside(a) || !Inside(b)) return "outside";
            if (Veiled(a) || Veiled(b)) return "veil";
            if (Dark(a) || Dark(b)) return "shadow";
            if (Caught(a.x, a.y) || Caught(b.x, b.y)) return "web";
            if (Frozen(a.x, a.y) || Frozen(b.x, b.y)) return "ice";
            if (At(a).root > 0 || At(b).root > 0) return "root";
            if (Fixed(a.x, a.y) || Fixed(b.x, b.y)) return "fixed";
            return a.Distance(b) == 1 ? null : "far";
        }

        /// <summary>Камень двигают, как руну, но спецруны он не включает.</summary>
        bool MovesRock(Cell a, Cell b) => Rock(a) || Rock(b);

        public ActionResult Swap(Cell a, Cell b)
        {
            string why = CanSwap(a, b);
            if (why != null) return new ActionResult { ok = false, reason = why };

            SwapRaw(a.x, a.y, b.x, b.y);
            var swapped = TakeSnapshot();
            var runs = FindRuns(); var msgs = new List<string>();
            var swipe = new List<Cell> { a, b };
            var struck = SpecialSwap(a, b, msgs);
            if (struck == null && runs.Count == 0)
            {
                SwapRaw(a.x, a.y, b.x, b.y);
                return new ActionResult { ok = false, reason = "nomatch", swapped = swapped, back = TakeSnapshot() };
            }

            fresh = false; burnedThisTurn = false; watered = false;
            moves--; turns++; lastHero = null;
            var result = new ActionResult { msgs = msgs };
            result.steps.Add(new Step { snap = swapped });
            if (convertedBoard != null) { result.steps.Add(new Step { convert = true, snap = convertedBoard }); convertedBoard = null; }
            if (struck != null)
            {
                // Фигуры, которые свайп собрал вместе со спецруной, тоже исчезают и дают свою спецруну.
                var matched = runs.SelectMany(r => r.cells).ToList();
                result.steps.AddRange(Resolve(new Blast { cells = struck.Concat(matched).ToList(), matched = matched, specials = PlanSpecials(runs, swipe) }, msgs));
            }
            result.steps.AddRange(Resolve(null, msgs, swipe));
            EndTurn(msgs);
            return result;
        }

        /// <summary>Клетки, которые бьёт свайп двух спецрун или Звёздного Света. null — обычный свайп.</summary>
        List<Cell> SpecialSwap(Cell a, Cell b, List<string> msgs)
        {
            if (MovesRock(a, b)) return null;
            // После обмена руна, которую вели из a, лежит в b.
            var moved = At(b); var other = At(a);
            bool star = moved.sp == Sp.Star || other.sp == Sp.Star, pair = moved.sp != null && other.sp != null;
            if (pair && !star && moved.sp == Sp.Falcon) return FalconPair(b, a, msgs);
            if (pair && !star && other.sp == Sp.Falcon) return FalconPair(a, b, msgs);
            if (pair) return SpecialPair(moved, other, a, b, msgs);
            return star ? StarSwap(moved.sp == Sp.Star ? b : a, moved.sp == Sp.Star ? other : moved) : null;
        }

        /// <summary>Сокол летит в сторону свайпа и уносит вторую спецруну.</summary>
        List<Cell> FalconPair(Cell falcon, Cell other, List<string> msgs)
        {
            int dx = falcon.x - other.x, dy = falcon.y - other.y;
            bool sideways = Math.Abs(dx) >= Math.Abs(dy);
            (int x, int y) dir = sideways ? (Math.Sign(dx), 0) : (0, Math.Sign(dy));
            At(falcon).sp = Sp.Used;
            fx = new List<Fx> { new Fx { sp = Sp.Falcon, x = falcon.x, y = falcon.y, dx = dir.x, dy = dir.y, c = At(falcon).c } };
            Tally(Sp.Falcon);

            string carried = At(other).sp;
            combo = new Combo { kind = Combo.Flight, from = other, at = falcon, c = At(falcon).c, c2 = At(other).c, dx = dir.x, dy = dir.y };
            if (carried == Sp.Row || carried == Sp.Col)
            {
                At(other).sp = Sp.Used;
                msgs.Add(Loc.T(sideways ? "msg.falconarrow.rows" : "msg.falconarrow.cols"));
                return Enumerable.Range(-1, 3).SelectMany(d => sideways ? RowCells(falcon.y + d) : ColumnCells(falcon.x + d)).Where(Inside).ToList();
            }
            var cells = Strip(falcon, dir); cells.Add(other);
            if (carried == Sp.Falcon) { At(other).sp = Sp.Used; cells.AddRange(Strip(other, (-dir.x, -dir.y))); }
            msgs.Add(Loc.T(carried == Sp.Falcon ? "msg.falcon2" : "msg.falcon.carry"));
            return cells;
        }

        /// <summary>Две спецруны рядом усиливают друг друга.</summary>
        List<Cell> SpecialPair(Tile first, Tile second, Cell from, Cell at, List<string> msgs)
        {
            bool Has(string sp) => first.sp == sp || second.sp == sp;
            bool bothStars = first.sp == Sp.Star && second.sp == Sp.Star, bothSeals = first.sp == Sp.Bomb && second.sp == Sp.Bomb;
            bool star = Has(Sp.Star), seal = Has(Sp.Bomb);
            var plain = first.sp == Sp.Star ? second : first; string copied = plain.sp;
            combo = new Combo
            {
                kind = bothStars ? Combo.Nova : star ? Combo.Swarm : bothSeals ? Combo.Quake : seal ? Combo.Wide : Combo.Cross,
                from = from, at = at, c = first.c, c2 = second.c,
            };
            first.sp = second.sp = Sp.Used;

            IEnumerable<Cell> cells;
            if (bothStars) { cells = CellsWhere((t, c) => true); msgs.Add(Loc.T("msg.starstar")); }
            else if (star) cells = CopySpecial(copied, plain.c, msgs);
            else if (bothSeals) { cells = Square(at, 2); msgs.Add(Loc.T("msg.seal2")); }
            else if (seal) { cells = Enumerable.Range(-1, 3).SelectMany(d => RowCells(at.y + d).Concat(ColumnCells(at.x + d))); msgs.Add(Loc.T("msg.arrowseal")); }
            else { cells = RowCells(at.y).Concat(ColumnCells(at.x)); msgs.Add(Loc.T("msg.arrow2")); }
            return cells.Prepend(at).Where(Inside).ToList();
        }

        /// <summary>Звёздный Свет копирует спецруну на все руны её цвета, и все они срабатывают.</summary>
        List<Cell> CopySpecial(string sp, int color, List<string> msgs)
        {
            bool arrow = sp == Sp.Row || sp == Sp.Col; int copies = 0;
            var cells = CellsWhere((t, c) => t.c == color && Obj(t) == null && !Dark(c));
            foreach (var t in cells.Select(At).Where(t => t.sp == null)) t.sp = arrow ? (copies++ % 2 == 1 ? Sp.Col : Sp.Row) : sp;
            convertedBoard = TakeSnapshot();
            msgs.Add(Loc.T(arrow ? "msg.starcopy.arrow" : sp == Sp.Bomb ? "msg.starcopy.seal" : "msg.starcopy.falcon"));
            return cells;
        }

        /// <summary>Звёздный Свет с обычной руной убирает все руны её цвета (с предметом — все такие предметы).</summary>
        List<Cell> StarSwap(Cell star, Tile other)
        {
            var cells = CellsWhere((t, c) => t.sp != Sp.Star && t.c == other.c && Obj(t) == Obj(other));
            cells.Insert(0, star);
            At(star).sp = Sp.Used;
            return cells;
        }

        IEnumerable<Cell> RowCells(int y) => Enumerable.Range(0, W).Select(x => new Cell(x, y));
        IEnumerable<Cell> ColumnCells(int x) => Enumerable.Range(0, H).Select(y => new Cell(x, y));

        /// <summary>Полоса в три клетки шириной от клетки до края доски.</summary>
        List<Cell> Strip(Cell from, (int x, int y) dir)
        {
            var cells = new List<Cell>();
            for (var c = from; InGrid(c.x, c.y); c = c.Step(dir))
                for (int side = -1; side <= 1; side++) cells.Add(c.Step((dir.y != 0 ? 1 : 0, dir.y != 0 ? 0 : 1), side));
            return cells.Where(Inside).ToList();
        }

        /* ----- Конец хода: всё, что вредит отряду и помогает врагу ----- */
        void EndTurn(List<string> msgs)
        {
            strike = null; heal = 0; bite = 0; burn = 0; booms = new List<Cell>();
            if (WoundedN() > 0) woundTurns++;
            if (CheckEnd()) return;
            TickMines(msgs);
            BiteParty(msgs);
            HealFoe(msgs);
            if (armorT > 0) armorT--;
            if (vulnT > 0) vulnT--;
            GrowRoots(msgs);
            Scorch(msgs);
            FadeRunes(msgs);
            TickCave(msgs);
            if (CheckEnd()) return;
            if (--timer <= 0) FoeStrike(msgs);
            PhaseCheck(msgs);
            AimBig(msgs);
            CreepShadow();
            MoveGhosts();
            DimLights();
            if (CheckEnd()) return;
            if (!HasMove()) { Shuffle(); msgs.Add(Loc.T("msg.shuffle")); }
        }

        void TickMines(List<string> msgs)
        {
            booms = CellsWhere((t, c) => t.mine > 0 && --t.mine == 0);
            if (booms.Count == 0) return;
            int damage = booms.Count * L.mineDmg;
            party -= damage; strike = new Strike { dmg = damage, mine = true };
            msgs.Add(Loc.T("msg.mine", damage));
        }

        /// <summary>Тень кусает отряд каждый ход: чем её больше, тем сильнее.</summary>
        void BiteParty(List<string> msgs)
        {
            bite = JsMath.Ceil(ShadowCount() * R.shadowBite - Epsilon);
            if (bite == 0) return;
            party -= bite; msgs.Add(Loc.T("msg.bite", bite));
        }

        /// <summary>Котёл лечит врага каждый ход, пока цел.</summary>
        void HealFoe(List<string> msgs)
        {
            heal = Math.Max(0, Math.Min(foeMax - foeHp, Count(Kind.Pot) * L.potHeal));
            if (heal == 0) return;
            foeHp += heal; msgs.Add(Loc.T("msg.pot", heal));
        }

        /// <summary>Корни растут каждые L.rootEvery ходов, пока цело Сердце древня.</summary>
        void GrowRoots(List<string> msgs)
        {
            if (L.rootEvery <= 0 || Count(Kind.Heart) == 0 || ++rootT < L.rootEvery) return;
            rootT = 0;
            if (GrowRoot() != null) msgs.Add(Loc.T("msg.roots"));
        }

        void CreepShadow()
        {
            if (!L.spread) return;
            if (burnedThisTurn) { spreadT = 0; return; }
            if (++spreadT < ShadowSpreadTurns) return;
            spreadT = 0;
            Repeat(1 + run.whisper / 2, SpreadShadow);
        }

        /* ----- Удар врага ----- */
        void FoeStrike(List<string> msgs)
        {
            timer = L.every; strikes++;
            bool big = tele != null, mined = strike != null;
            strike = new Strike { dmg = strike?.dmg ?? 0, big = big };
            if (shield > 0)
            {
                shield--; strike.blocked = !mined;
                strike.counter = HitFoe(CounterDmg());
                msgs.Add(Shielded ? Loc.T("msg.block.only", L.name) : Loc.T("msg.block", L.name, strike.counter));
            }
            else if (L.dmg != 0)
            {
                int damage = JsMath.Round(L.dmg * (big ? R.bigDmg : 1) * (Has("skin") ? 0.75 : 1) * (1 - TrophyN("ember") / 100.0));
                party -= damage; strike.dmg += damage;
                msgs.Add(Loc.T("msg.strike", L.name, damage));
            }
            if (big) LandBig(msgs);
            else if (L.armor > 0) { armorT = L.armor; msgs.Add(Loc.T("msg.armor", L.name, L.armor)); }
            LeaveObstacles(msgs);
        }

        /// <summary>Помехи, которые удар врага оставляет на доске.</summary>
        void LeaveObstacles(List<string> msgs)
        {
            void Leave(int count, Func<Cell?> place, Func<string> text)
            {
                for (int i = 0; i < count; i++) if (place() != null && i == 0) msgs.Add(text());
            }
            Leave(L.mineOnStrike, PlaceMine, () => Loc.T("msg.mineplant"));
            Leave(L.fogOnStrike, AddVeil, () => Loc.T("msg.fog", L.name));
            if (L.mirror) Mirror(msgs);
            Leave(L.webOnStrike, AddWeb, () => Loc.T("msg.web", L.name));
            Leave(L.bones, () => PlaceObject(new Tile { bone = 1 }), () => Loc.T("msg.bones", L.name));
            if (L.boss) AddShadow();
            Repeat(L.shadowOnStrike, AddShadow);
            if (L.shadowOnStrike > 0) msgs.Add(Loc.T("msg.shadowstrike", L.name));
            Leave(L.freeze, () => Freeze(1), () => Loc.T("msg.freeze", L.name));
        }

        /* ----- Большой удар босса (L.big): за 2 хода отмечает ряд или столбец. Спецруна, задевшая отметку, сбивает замах:
           удара нет, босс оглушён на R.vulnBreak хода и получает урон ×R.vulnMul. Если удар прошёл, окно короче: R.vulnHit. ----- */
        const int AimTurns = 2, AimMinRunes = 5;

        bool BigNext()
        {
            if (L.big == null || vulnT > 0 || foeHp > foeMax * R.bigAt) return false;
            return foeHp <= foeMax * R.rageAt || strikes % 2 == 0;
        }

        void AimBig(List<string> msgs)
        {
            if (tele != null || cave != null || timer > AimTurns || !BigNext()) return;
            var lines = Enumerable.Range(0, H).Select(RowCells).Concat(Enumerable.Range(0, W).Select(ColumnCells))
                .Select(line => line.Where(Inside).ToList()).Where(line => line.Count(c => Plain(At(c))) >= AimMinRunes).ToList();
            if (lines.Count == 0) return;
            tele = rand.Pick(lines);
            msgs.Add(Loc.T("msg.big.aim", L.name));
        }

        void BreakTele(List<string> msgs)
        {
            tele = null; broken++; strikes++;
            vulnT = R.vulnBreak + 1; armorT = 0; timer = L.every + 1;
            msgs.Add(Loc.T("msg.big.broken", L.name, R.vulnMul, R.vulnBreak));
        }

        void LandBig(List<string> msgs)
        {
            foreach (var c in tele.Where(c => PlainLit(At(c), c)))
                switch (L.big.kind)
                {
                    case Kind.Ice: At(c).ice = 1; break;
                    case Kind.Web: web[c.y, c.x] = 1; break;
                    case Kind.Bone: if (rand.Next() < BoneChance) board[c.y, c.x] = new Tile { id = nextId++, c = Rune.None, bone = 1 }; break;
                }
            tele = null; vulnT = R.vulnHit;
            msgs.Add(Loc.T("msg.big.hit", L.name, R.vulnMul, R.vulnHit));
        }

        /// <summary>Поворот босса: на заданной доле жизней он меняет слабость и правила.</summary>
        void PhaseCheck(List<string> msgs)
        {
            var next = L.phase2;
            if (next == null || phase != 1 || foeHp <= 0 || foeHp > foeMax * (double)next["at"]) return;
            phase = 2;
            L = L.WithPhase(next);
            Repeat(next["freeze"] != null ? L.freeze : 0, () => Freeze(1));
            msgs.Add(L.msg);
            if (L.join is int hero) Welcome(hero, msgs);
        }
    }
}
