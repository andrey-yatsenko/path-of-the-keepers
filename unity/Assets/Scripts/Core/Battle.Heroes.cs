using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Герои, Реликвия, бустеры и помощь — вторая половина Battle из core.js.</summary>
    public sealed partial class Battle
    {
        /* ----- Умения героев ----- */
        public string HeroDesc(int i)
        {
            var b = HeroBase(i);
            if (L.weak == i) return b + ". " + (i == 0 ? Loc.T("hero.weak.jeff") : Loc.T("hero.weak.other", R.weakHeroHit));
            return b;
        }

        public string HeroBase(int i)
        {
            int n = JeffN(), sem = SemN();
            if (i == 0) return Loc.T("hero.desc.jeff", n, JeffA());
            if (i == 1) return Loc.T("hero.desc.nick", NickShield(), CounterDmg());
            if (i == 2) return Loc.T("hero.desc.sem", sem, sem - 1);
            if (i == 3) return Loc.T(Sk(3) >= 3 ? "hero.desc.jessica.all" : "hero.desc.jessica", HealAmt());
            if (i == 4 && run.whisper < 4) return Loc.T(Sk(4) >= 3 ? "hero.desc.charles.gift" : "hero.desc.charles", StealN());
            if (i == 4 && run.whisper >= 7) return Loc.T("hero.desc.charles.w7");
            if (i == 4) return Loc.T("hero.desc.charles.w4");
            return D.Heroes[i].desc;
        }

        // Раны: каждые 20% потерянного здоровья выводят из строя одного героя, сильных раньше (R.woundOrder).
        // Джессики в списке нет: лечить можно всегда, и лечение возвращает остальных.
        // hp — здоровье, которое сейчас показано на экране: герой выбывает в момент, когда удар долетел.
        public int WoundedN(int? hp = null) => R.woundOrder != null ? Math.Min(R.woundOrder.Length, (int)Math.Floor((1 - Math.Max(0, hp ?? party) / (double)maxP) * 5 + 1e-9)) : 0;
        public bool Wounded(int i, int? hp = null) => L.heroes != false && R.woundOrder != null && Array.IndexOf(R.woundOrder, i, 0, WoundedN(hp)) >= 0;
        /// <summary>Здоровье, при котором герой вернётся в строй.</summary>
        public int WoundHeal(int i) => (int)Math.Floor(maxP * (1 - (Array.IndexOf(R.woundOrder, i) + 1) * 0.2) + 1e-9) + 1;

        public ActionResult UseHero(int i)
        {
            if (Wounded(i)) return null;
            if (status != "play" || charge[i] < Need(i) || L.heroes == false) return null;
            charge[i] = 0;
            if (!heroesUsed.Contains(i)) heroesUsed.Add(i);
            var res = new ActionResult(); var msgs = res.msgs; var steps = res.steps; var hits = res.hits;
            if (i == 0)
            {
                // Джеф стреляет по доске: сначала в то, что мешает, потом в зелёные руны. Удар по врагу идёт через сбитые руны.
                var targets = JeffTargets(JeffN());
                msgs.Add(Loc.T("msg.jeff", targets.Count));
                if (targets.Count > 0)
                {
                    fx = targets.Select(c => new Fx { sp = "jeff", x = c.x, y = c.y, c = 0 }).ToList();
                    steps.AddRange(Resolve(targets, null, msgs, null, new HashSet<int>(targets.Select(c => Key(c.x, c.y)))));
                    steps.AddRange(Resolve(null, null, msgs));
                }
            }
            if (i == 1)
            {
                int sh = NickShield(); shield += sh;
                if (Has("shoulder")) charge[4] += JsMath.Ceil(Need(4) / 2.0);
                msgs.Add(Loc.T("msg.nick", sh, CounterDmg()));
            }
            if (i == 2)
            {
                int made = Enchant(SemN());
                steps.Add(new Step { convert = true, snap = TakeSnapshot() });
                msgs.Add(Loc.T("msg.sem", made));
            }
            if (i == 3)
            {
                party = Math.Min(maxP, party + HealAmt());
                int n = 0, nMax = BurnN();
                for (int y = 0; y < H && n < nMax; y++) for (int x = 0; x < W && n < nMax; x++) if (shadow[y, x]) { shadow[y, x] = false; n++; }
                steps.Add(new Step { snap = TakeSnapshot() });
                msgs.Add(Loc.T("msg.jessica", n));
            }
            if (i == 4)
            {
                free = true;
                if (run.whisper >= 7) { timer += 3; AddShadow(); steps.Add(new Step { snap = TakeSnapshot() }); msgs.Add(Loc.T("msg.charles.w7")); }
                else if (run.whisper >= 4) { timer += 1; charge[3] = Math.Max(0, charge[3] - JsMath.Ceil(Need(3) * 0.2)); msgs.Add(Loc.T("msg.charles.w4")); }
                else { int st = StealN(); timer += st; if (Sk(4) >= 3) moves += 1; msgs.Add(Loc.T("msg.charles", st)); }
            }
            PhaseCheck(msgs);
            if (L.weak == i && i != 0) { foeHp -= R.weakHeroHit; hits.Add(R.weakHeroHit); msgs.Add(Loc.T("msg.weakhero", D.Heroes[i].name, R.weakHeroHit)); }
            CheckEnd();
            return res;
        }

        // Цели стрел Джефа: цель уровня; котлы, сердца, мины; лёд, корни, кости, паутина; Тень; зелёные руны; любые простые.
        List<Cell> JeffTargets(int n)
        {
            var outp = new List<Cell>(); var used = new HashSet<int>(); var all = new List<Cell>();
            EachTile((t, x, y) => all.Add(new Cell(x, y)));
            bool simple(Tile t, int x, int y) => Plain(t) && !shadow[y, x];
            var tiers = new List<Func<Tile, int, int, bool>>
            {
                (t, x, y) => L.goal == "ice" ? t.ice > 0 : L.goal == "shadow" ? shadow[y, x] : L.goal == "rocks" && UnderRock(x, y),
                (t, x, y) => t.pot > 0 || t.heart > 0 || t.mine > 0,
                (t, x, y) => t.ice > 0 || t.root > 0 || t.bone > 0 || web[y, x] > 0,
                (t, x, y) => shadow[y, x],
                (t, x, y) => simple(t, x, y) && t.c == 0,
                simple,
            };
            foreach (var f in tiers)
                while (outp.Count < n)
                {
                    var cand = all.Where(c => !used.Contains(Key(c.x, c.y)) && f(board[c.y, c.x], c.x, c.y)).ToList();
                    if (cand.Count == 0) break;
                    var c0 = rand.Pick(cand); used.Add(Key(c0.x, c0.y)); outp.Add(c0);
                }
            return outp;
        }

        // Чары Сема: n простых рун цвета слабости (если мало — любого цвета) становятся спецрунами.
        int Enchant(int n)
        {
            var free_ = new List<Cell>();
            EachTile((t, x, y) => { if (t.sp == null && t.c >= 0 && Obj(t) == null && !Fixed(x, y) && !shadow[y, x] && web[y, x] == 0 && t.mine == 0) free_.Add(new Cell(x, y)); });
            var weak = free_.Where(c => board[c.y, c.x].c == L.weak).ToList();
            var rest = free_.Where(c => board[c.y, c.x].c != L.weak).ToList();
            var pool = rand.Shuffle(weak).Concat(rand.Shuffle(rest)).Take(n).ToList();
            for (int k = 0; k < pool.Count; k++) board[pool[k].y, pool[k].x].sp = k == n - 1 ? "bomb" : k % 2 == 1 ? "col" : "row";
            return pool.Count;
        }

        // Контрудар Ника, когда щит держит удар.
        public int CounterDmg() => JsMath.Round((Sk(1) >= 1 ? 30 : R.nickCounter) * Mult(1));

        public bool RelicSpent() => R.relicPerFight > 0 && cnt["relic"] >= R.relicPerFight;

        public ActionResult UseRelic()
        {
            if (status != "play" || relic < 100 || L.relic == false || RelicSpent()) return null;
            relic = 0; cnt["relic"]++;
            var res = new ActionResult(); int d = R.relicDamage;
            if (cfg.relic == "health") { party -= R.relicHealthCost; res.msgs.Add(Loc.T("msg.relic.health", d, R.relicHealthCost)); }
            else { run.whisper = Math.Min(10, run.whisper + 1); res.msgs.Add(Loc.T("msg.relic", d, run.whisper)); }
            if (RelicSpent()) res.msgs.Add(Loc.T("msg.relic.spent"));
            shadow = new bool[H, W];
            foeHp -= d;
            PhaseCheck(res.msgs);
            CheckEnd();
            res.steps.Add(new Step { snap = TakeSnapshot() }); res.hits.Add(d);
            return res;
        }

        /* ----- Бустеры ----- */
        public bool CanBoost(string id)
        {
            var b = D.Boosters.FirstOrDefault(x => x.id == id);
            return status == "play" && L.boosters != false && run.Boost(id) > 0 && id != "breath" && b != null && (!b.pre || fresh);
        }

        public ActionResult UseBooster(string id)
        {
            if (!CanBoost(id) || id == "hammer") return null;
            run.boost[id]--;
            var res = new ActionResult();
            if (id == "torch") { PlaceSpecial(rand.Pick(new[] { "row", "col", "bomb" })); PlaceSpecial(rand.Pick(new[] { "row", "col", "bomb" })); res.msgs.Add(Loc.T("msg.torch")); }
            if (id == "banner")
            {
                int i = 0;
                for (int k = 0; k < 5; k++) if ((double)charge[k] / Need(k) < (double)charge[i] / Need(i)) i = k;
                charge[i] = Need(i); res.msgs.Add(Loc.T("msg.banner", D.Heroes[i].name));
            }
            if (id == "elixir") { moves += 5; res.msgs.Add(Loc.T("msg.elixir", 5)); }
            if (id == "staff") { Shuffle(); res.msgs.Add(Loc.T("msg.staff")); }
            res.steps.Add(new Step { snap = TakeSnapshot() });
            return res;
        }

        public ActionResult Hammer(Cell c)
        {
            if (!CanBoost("hammer")) return null;
            run.boost["hammer"]--;
            var res = new ActionResult();
            if (shadow[c.y, c.x]) { shadow[c.y, c.x] = false; res.msgs.Add(Loc.T("msg.hammer")); CheckEnd(); res.steps.Add(new Step { snap = TakeSnapshot() }); return res; }
            res.steps.AddRange(Resolve(new List<Cell> { c }, null, res.msgs));
            res.steps.AddRange(Resolve(null, null, res.msgs));
            CheckEnd();
            return res;
        }

        // Честные «+5 ходов»: ходы кончились, отряд жив и до победы рукой подать. Один раз за бой.
        public bool NearWin()
        {
            if (status != "lose" || moves > 0 || party <= 0 || extraUsed) return false;
            return L.goal == "rocks" ? GoalLeft() <= 1 : L.goal != null ? GoalLeft() <= 2 : foeHp <= foeMax * R.nearWinPct;
        }

        public bool ExtraMoves()
        {
            if (!NearWin()) return false;
            extraUsed = true; moves += R.nearWinMoves; status = "play"; reason = "";
            return true;
        }

        // Скрытая помощь после поражений подряд: готовая Стрела и герой цвета слабости заряжен наполовину.
        public void GiveHelp()
        {
            PlaceSpecial(rand.Pick(new[] { "row", "col" }));
            if (L.heroes != false) { int i = L.weak ?? 3; charge[i] = Math.Max(charge[i], JsMath.Ceil(Need(i) * R.helpCharge)); }
            // Раненый отряд заодно подлатают, чтобы низкое здоровье с прошлых уровней не заперло игрока.
            party = Math.Max(party, Math.Min(maxP, R.helpHp));
            helped = true;
        }

        // Финал: медь за оставшиеся ходы.
        public int FinaleEmbers() => status == "win" ? JsMath.Round(Math.Min(R.finaleMax, JsMath.Ceil(Math.Max(0, moves) * R.finalePerMove)) * (Sk(4) >= 2 ? 1.5 : 1)) : 0;

        public bool SecondWind()
        {
            if (status != "lose") return false;
            moves = Math.Max(0, moves) + 5;
            party = Math.Min(maxP, Math.Max(0, party) + 30);
            status = "play"; reason = "";
            return true;
        }

        /// <summary>Новый Поход или глава: стартовые бустеры, плюс Факелы от улучшения «pack».</summary>
        public static Run NewRun(Upgrades up = null, string track = null, int level = 0)
        {
            var r = new Run { track = track, level = level, boost = new Dictionary<string, int>(D.StartBoosters) };
            r.boost.TryGetValue("torch", out var t); r.boost["torch"] = t + (up?.L("pack") ?? 0);
            return r;
        }
    }
}
