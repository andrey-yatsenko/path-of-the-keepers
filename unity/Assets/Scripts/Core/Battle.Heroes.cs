using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Герои, Реликвия, бустеры и помощь — вторая половина Battle из core.js.</summary>
    public sealed partial class Battle
    {
        static string Plural(int n, string few, string many) => n < 5 ? few : many;

        /* ----- Умения героев ----- */
        public string HeroDesc(int i)
        {
            var b = HeroBase(i);
            if (L.weak == i) return b + (i == 0 ? ". Бьёт по слабости врага: урон ×2" : $". Знает слабость врага: +{R.weakHeroHit} урона");
            return b;
        }

        public string HeroBase(int i)
        {
            int n = JeffN(), sem = SemN();
            if (i == 0) return $"{n} {Plural(n, "стрелы", "стрел")}: {n * JeffA()} урона врагу, и каждая сносит помеху на доске";
            if (i == 1) return $"щит от {NickShield()} ударов врага, на каждый удар Ник бьёт в ответ на {CounterDmg()}";
            if (i == 2) return $"чары: {sem} {Plural(sem, "руны", "рун")} цвета слабости врага становятся спецрунами ({sem - 1} {Plural(sem - 1, "Стрелы", "Стрел")} и Печать)";
            if (i == 3) return $"лечит {HealAmt()} и выжигает {(Sk(3) >= 3 ? "всю Тень" : "4 клетки Тени")}";
            if (i == 4 && run.whisper < 4) return $"крадёт {StealN()} хода у врага{(Sk(4) >= 3 ? ", дарит вам +1 ход" : "")} и даёт свободный обмен любых двух рун";
            if (i == 4 && run.whisper >= 7) return "крадёт 3 хода и даёт свободный обмен, но приносит клетку Тени";
            if (i == 4) return "крадёт ход у врага и 20% заряда у Джессики, даёт свободный обмен";
            return D.Heroes[i].desc;
        }

        public ActionResult UseHero(int i)
        {
            if (status != "play" || charge[i] < Need(i) || L.heroes == false) return null;
            charge[i] = 0;
            if (!heroesUsed.Contains(i)) heroesUsed.Add(i);
            var res = new ActionResult(); var msgs = res.msgs; var steps = res.steps; var hits = res.hits;
            if (i == 0)
            {
                // Джеф: каждая стрела бьёт врага и сносит одну помеху на доске.
                int n = JeffN(); double a = JeffA() * Mult(0);
                for (int k = 0; k < n; k++) { foeHp -= a; hits.Add(a); }
                var targets = JeffTargets(n);
                msgs.Add($"Джеф: «{n} стрел — ни одной мимо.» {n * a} урона.");
                if (targets.Count > 0)
                {
                    fx = targets.Select(c => new Fx { sp = "jeff", x = c.x, y = c.y, c = 0 }).ToList();
                    steps.AddRange(Resolve(targets, null, msgs));
                    steps.AddRange(Resolve(null, null, msgs));
                }
            }
            if (i == 1)
            {
                int sh = NickShield(); shield += sh;
                if (Has("shoulder")) charge[4] += JsMath.Ceil(Need(4) / 2.0);
                msgs.Add($"Ник поднимает щит: {sh} удара отражены, ответ {CounterDmg()}.");
            }
            if (i == 2)
            {
                int made = Enchant(SemN());
                steps.Add(new Step { convert = true, snap = TakeSnapshot() });
                msgs.Add($"Сем: «Мяу. То есть — чары!» {made} руны стали спецрунами.");
            }
            if (i == 3)
            {
                party = Math.Min(maxP, party + HealAmt());
                int n = 0, nMax = Sk(3) >= 3 ? 99 : 4;
                for (int y = 0; y < H && n < nMax; y++) for (int x = 0; x < W && n < nMax; x++) if (shadow[y, x]) { shadow[y, x] = false; n++; }
                steps.Add(new Step { snap = TakeSnapshot() });
                msgs.Add($"Джессика лечит отряд и выжигает {n} клетки Тени.");
            }
            if (i == 4)
            {
                free = true;
                if (run.whisper >= 7) { timer += 3; AddShadow(); steps.Add(new Step { snap = TakeSnapshot() }); msgs.Add("Чарльз крадёт 3 хода. Рядом проступает Тень."); }
                else if (run.whisper >= 4) { timer += 1; charge[3] = Math.Max(0, charge[3] - JsMath.Ceil(Need(3) * 0.2)); msgs.Add("Чарльз крадёт ход у врага и часть силы у Джессики."); }
                else { int st = StealN(); timer += st; if (Sk(4) >= 3) moves += 1; msgs.Add($"Чарльз украл у врага {st} хода. Следующий обмен: любые две руны."); }
            }
            PhaseCheck(msgs);
            if (L.weak == i && i != 0) { foeHp -= R.weakHeroHit; hits.Add(R.weakHeroHit); msgs.Add($"{D.Heroes[i].name} знает слабость врага: +{R.weakHeroHit} урона."); }
            CheckEnd();
            return res;
        }

        // Цели стрел Джефа: котлы, сердца, мины; потом лёд, валуны, корни, кости, паутина; потом Тень.
        List<Cell> JeffTargets(int n)
        {
            var outp = new List<Cell>(); var used = new HashSet<int>(); var all = new List<Cell>();
            EachTile((t, x, y) => all.Add(new Cell(x, y)));
            var tiers = new List<Func<Tile, int, int, bool>>
            {
                (t, x, y) => t != null && (t.pot > 0 || t.heart > 0 || t.mine > 0),
                (t, x, y) => (t != null && (t.ice > 0 || t.rock > 0 || t.root > 0 || t.bone > 0)) || web[y, x] > 0,
                (t, x, y) => shadow[y, x],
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
            if (cfg.relic == "health") { party -= R.relicHealthCost; res.msgs.Add($"Реликвия вспыхивает: {d} урона, Тень выжжена. Отряд платит {R.relicHealthCost} здоровья."); }
            else { run.whisper = Math.Min(10, run.whisper + 1); res.msgs.Add($"Реликвия вспыхивает: {d} урона, Тень выжжена. Шёпот Тени: {run.whisper}."); }
            if (RelicSpent()) res.msgs.Add("Реликвия угасает до следующего боя.");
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
            if (id == "torch") { PlaceSpecial(rand.Pick(new[] { "row", "col", "bomb" })); PlaceSpecial(rand.Pick(new[] { "row", "col", "bomb" })); res.msgs.Add("Факел освещает доску: две спецруны."); }
            if (id == "banner")
            {
                int i = 0;
                for (int k = 0; k < 5; k++) if ((double)charge[k] / Need(k) < (double)charge[i] / Need(i)) i = k;
                charge[i] = Need(i); res.msgs.Add($"Знамя поднято: {D.Heroes[i].name} готов к бою.");
            }
            if (id == "elixir") { moves += 5; res.msgs.Add("Эликсир: +5 ходов."); }
            if (id == "staff") { Shuffle(); res.msgs.Add("Посох ветра перемешал руны."); }
            res.steps.Add(new Step { snap = TakeSnapshot() });
            return res;
        }

        public ActionResult Hammer(Cell c)
        {
            if (!CanBoost("hammer")) return null;
            run.boost["hammer"]--;
            var res = new ActionResult();
            if (shadow[c.y, c.x]) { shadow[c.y, c.x] = false; res.msgs.Add("Молот гнома раскалывает Тень."); res.steps.Add(new Step { snap = TakeSnapshot() }); return res; }
            res.steps.AddRange(Resolve(new List<Cell> { c }, null, res.msgs));
            res.steps.AddRange(Resolve(null, null, res.msgs));
            CheckEnd();
            return res;
        }

        // Честные «+5 ходов»: ходы кончились, отряд жив и до победы рукой подать. Один раз за бой.
        public bool NearWin()
        {
            if (status != "lose" || moves > 0 || party <= 0 || extraUsed) return false;
            return L.goal == "flies" ? L.flies - fliesGot <= 1 : foeHp <= foeMax * R.nearWinPct;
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
