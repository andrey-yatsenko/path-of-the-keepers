using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Герои, Реликвия, бустеры и помощь.</summary>
    public sealed partial class Battle
    {
        const int RelicFull = 100, WhisperMax = 10, WhisperCharlesTired = 4, WhisperCharlesLost = 7;
        const int ElixirMoves = 5, SecondWindMoves = 5, SecondWindHp = 30;

        /* ----- Умения героев ----- */
        public string HeroDesc(int hero)
        {
            // Под щитом врага не ранить: обещать урон нельзя.
            if (Shielded && (hero == Hero.Jeff || hero == Hero.Nick)) return HeroAct(hero);
            string text = HeroBase(hero);
            if (L.weak != hero || Shielded) return text;
            return text + ". " + (hero == Hero.Jeff ? Loc.T("hero.weak.jeff") : Loc.T("hero.weak.other", WeakHit));
        }

        public string HeroBase(int hero)
        {
            if (Guest(hero) != null) return HeroAct(hero);
            switch (hero)
            {
                case Hero.Jeff: return Loc.T("hero.desc.jeff", JeffN(), JeffA());
                case Hero.Nick: return Loc.T("hero.desc.nick", NickShield(), CounterDmg());
                case Hero.Sem: return Loc.T("hero.desc.sem", SemN(), SemN() - 1);
                case Hero.Jessica: return Loc.T(Sk(hero) >= 3 ? "hero.desc.jessica.all" : "hero.desc.jessica", HealAmt());
                default:
                    if (run.whisper >= WhisperCharlesLost) return Loc.T("hero.desc.charles.w7");
                    if (run.whisper >= WhisperCharlesTired) return Loc.T("hero.desc.charles.w4");
                    return Loc.T(Sk(hero) >= 3 ? "hero.desc.charles.gift" : "hero.desc.charles", StealN());
            }
        }

        /// <summary>Что герой делает прямо сейчас, одной короткой фразой: для плашки при нажатии.</summary>
        public string HeroAct(int hero) => Guest(hero) != null ? Loc.T("hero.act.guest." + Guest(hero).act, Guest(hero).n) : Loc.T("hero.act." + hero, HeroPower(hero));

        /// <summary>Что герой делает, одним словом для карточки.</summary>
        public string HeroTag(int hero) => Loc.T("hero.tag." + (Guest(hero) is GuestDef g ? "guest." + g.act : hero.ToString()));

        /// <summary>Сила умения одним числом: стрелы, удары щита, спецруны, лечение, ходы.</summary>
        public int HeroPower(int hero)
        {
            switch (hero)
            {
                case Hero.Jeff: return JeffN();
                case Hero.Nick: return NickShield();
                case Hero.Sem: return SemN();
                case Hero.Jessica: return HealAmt();
                default: return Guest(hero)?.n ?? StealN();
            }
        }

        public ActionResult UseHero(int hero)
        {
            if (status != "play" || !InParty(hero) || Wounded(hero) || charge[hero] < Need(hero)) return null;
            charge[hero] = 0;
            if (!heroesUsed.Contains(hero)) heroesUsed.Add(hero);
            var result = new ActionResult();
            LightAll();
            switch (hero)
            {
                case Hero.Jeff: ShootArrows(result); break;
                case Hero.Nick: RaiseShield(result); break;
                case Hero.Sem: Enchant(result); break;
                case Hero.Jessica: HealParty(result); break;
                case Hero.Charles when Guest(hero) != null: AskGuest(result); break;
                case Hero.Charles: StealTime(result); break;
            }
            PhaseCheck(result.msgs);
            if (L.weak == hero && hero != Hero.Jeff && !Shielded)
            {
                HitFoe(WeakHit); result.hits.Add(WeakHit);
                result.msgs.Add(Loc.T("msg.weakhero", NameOf(hero), WeakHit));
            }
            if (!Done()) TryPair(hero, result);
            lastHero = reflected = hero;
            CheckEnd();
            return result;
        }

        /// <summary>Джеф стреляет по доске: сначала в то, что мешает, потом в зелёные руны. Врага ранят сбитые руны.</summary>
        void ShootArrows(ActionResult result)
        {
            var targets = JeffTargets(JeffN());
            result.msgs.Add(Loc.T("msg.jeff", targets.Count));
            HitTargets(targets, result);
        }

        /// <summary>Точечные удары по клеткам: стрелы Джефа (Leaf) или кирка Таксы (Stone).</summary>
        void HitTargets(List<Cell> targets, ActionResult result, int color = Rune.Leaf)
        {
            if (targets.Count == 0) return;
            fx = targets.Select(c => new Fx { sp = Sp.Jeff, x = c.x, y = c.y, c = color }).ToList();
            result.steps.AddRange(Resolve(new Blast { cells = targets, arrows = targets }, result.msgs));
            result.steps.AddRange(Resolve(null, result.msgs));
        }

        /// <summary>Джеф сбивает то, что держит руны. Туман, Тень и обломки — дело других героев.</summary>
        List<Cell> JeffTargets(int count) => PickTargets(count,
            ServesGoal,
            (t, c) => Dangerous(t),
            (t, c) => t.ice > 0 || t.root > 0 || Caught(c.x, c.y),
            (t, c) => PlainLit(t, c) && t.c == Rune.Leaf,
            PlainLit);

        /// <summary>Такса разгребает обломки, потом роет каменные руны.</summary>
        List<Cell> DigTargets(int count) => PickTargets(count,
            (t, c) => t.bone > 0,
            ServesGoal,
            (t, c) => PlainLit(t, c) && t.c == Rune.Stone,
            PlainLit);

        /// <summary>Клетки по очереди важности. Скрытые туманом и Тенью не берём: их снимают только Пёс и Джессика.</summary>
        List<Cell> PickTargets(int count, params Func<Tile, Cell, bool>[] priorities)
        {
            var targets = new List<Cell>();
            foreach (var match in priorities)
                while (targets.Count < count && PickWhere((t, c) => !Dark(c) && !Veiled(c) && !targets.Contains(c) && match(t, c)) is Cell cell) targets.Add(cell);
            return targets;
        }

        void RaiseShield(ActionResult result)
        {
            shield += NickShield();
            if (Has("shoulder")) charge[Hero.Charles] += JsMath.Ceil(Need(Hero.Charles) / 2.0);
            result.msgs.Add(Loc.T("msg.nick", NickShield(), CounterDmg()));
        }

        /// <summary>Чары Сема: простые руны цвета слабости (если мало — любого цвета) становятся спецрунами, последняя — Печатью.</summary>
        void Enchant(ActionResult result)
        {
            int count = SemN();
            var runes = CellsWhere((t, c) => PlainLit(t, c) && web[c.y, c.x] == 0).ToLookup(c => At(c).c == L.weak);
            var chosen = rand.Shuffle(runes[true].ToList()).Concat(rand.Shuffle(runes[false].ToList())).Take(count).ToList();
            for (int i = 0; i < chosen.Count; i++) At(chosen[i]).sp = i == count - 1 ? Sp.Bomb : i % 2 == 1 ? Sp.Col : Sp.Row;
            result.steps.Add(new Step { convert = true, snap = TakeSnapshot() });
            result.msgs.Add(Loc.T("msg.sem", chosen.Count));
        }

        void HealParty(ActionResult result)
        {
            Heal(HealAmt());
            var lit = CellsWhere((t, c) => Dark(c)).Take(BurnN()).ToList();
            foreach (var c in lit) shadow[c.y, c.x] = false;
            result.steps.Add(new Step { burned = lit, snap = TakeSnapshot() });
            result.msgs.Add(Loc.T("msg.jessica", lit.Count));
        }

        /// <summary>Чарльз крадёт время у врага. Чем громче Шёпот Тени, тем хуже ему это даётся.</summary>
        void StealTime(ActionResult result)
        {
            timer += StealN();
            if (run.whisper >= WhisperCharlesLost)
            {
                AddShadow();
                result.steps.Add(new Step { snap = TakeSnapshot() });
                result.msgs.Add(Loc.T("msg.charles.w7"));
            }
            else if (run.whisper >= WhisperCharlesTired)
            {
                charge[Hero.Jessica] = Math.Max(0, charge[Hero.Jessica] - JsMath.Ceil(Need(Hero.Jessica) * 0.2));
                result.msgs.Add(Loc.T("msg.charles.w4"));
            }
            else
            {
                if (Sk(Hero.Charles) >= 3) moves++;
                result.msgs.Add(Loc.T("msg.charles", StealN()));
            }
        }

        /* ----- Реликвия: для игрока это Последний уголёк ----- */
        public bool RelicSpent() => R.relicPerFight > 0 && cnt["relic"] >= R.relicPerFight;

        public ActionResult UseRelic()
        {
            if (status != "play" || relic < RelicFull || !L.relic || RelicSpent()) return null;
            relic = 0; Tally("relic");
            run.whisper = Math.Min(WhisperMax, run.whisper + 1);
            shadow = new bool[H, W];
            HitFoe(R.relicDamage);
            var result = new ActionResult { msgs = { Shielded ? Loc.T("msg.relic.goal", run.whisper) : Loc.T("msg.relic", R.relicDamage, run.whisper) }, hits = { R.relicDamage } };
            if (RelicSpent()) result.msgs.Add(Loc.T("msg.relic.spent"));
            PhaseCheck(result.msgs);
            CheckEnd();
            result.steps.Add(new Step { snap = TakeSnapshot() });
            return result;
        }

        /* ----- Бустеры ----- */
        public static BoosterDef Booster(string id) => D.Boosters.Find(x => x.id == id);

        public bool CanBoost(string id)
        {
            return Booster(id) != null && id != "breath" && status == "play" && L.boosters && run.Boost(id) > 0 && BoostOpen(id);
        }

        /// <summary>Бустеры открываются по одному: каждый со своего уровня главы.</summary>
        public bool BoostOpen(string id)
        {
            var booster = Booster(id);
            return booster.track == null || run.done.Contains(booster.track) || (run.track == booster.track && run.level >= booster.level);
        }

        public ActionResult UseBooster(string id)
        {
            if (Booster(id).aim != null || !CanBoost(id)) return null;
            run.boost[id]--;
            var result = new ActionResult { msgs = { ApplyBooster(id) } };
            result.steps.Add(new Step { snap = TakeSnapshot() });
            return result;
        }

        string ApplyBooster(string id)
        {
            switch (id)
            {
                case "banner":
                    int least = Enumerable.Range(0, Hero.Count).Where(InParty).OrderBy(i => Wounded(i)).ThenBy(i => (double)charge[i] / Need(i)).First();
                    charge[least] = Need(least);
                    return Loc.T("msg.banner", NameOf(least));
                case "elixir": AddBonusMoves(ElixirMoves); return Loc.T("msg.elixir", ElixirMoves);
                case "staff": Shuffle(); return Loc.T("msg.staff");
                default: throw new ArgumentException("Неизвестный бустер: " + id);
            }
        }

        /// <summary>Клетки, которые заденет бустер с прицелом, если навести его на c. Пусто — там ему нечего делать, и он не тратится.</summary>
        public List<Cell> AimCells(string id, Cell c) =>
            Booster(id).aim is int radius ? Square(c, radius).Where(x => Inside(x) && At(x) != null && (id == "torch" ? Burns(x) : Smashes(x))).ToList() : new List<Cell>();

        /// <summary>Огонь жжёт руны, паутину, Тень и корни, разгоняет туман. Льду и камню он не страшен.</summary>
        bool Burns(Cell c) { var t = At(c); return Veiled(c) || t.root > 0 || t.ice == 0 && t.c >= 0; }

        /// <summary>Молот разбивает твёрдое и руны. По паутине, корням, Тени и туману бить бесполезно, камень-цель не ломается.</summary>
        bool Smashes(Cell c) { var t = At(c); return !Veiled(c) && !Dark(c) && web[c.y, c.x] == 0 && t.root == 0 && t.rock == 0; }

        /// <summary>Бустер с прицелом: Молот бьёт одну клетку до конца, Факел поджигает квадрат.</summary>
        public ActionResult UseBooster(string id, Cell at)
        {
            if (!CanBoost(id)) return null;
            var cells = AimCells(id, at);
            if (cells.Count == 0) return null;
            run.boost[id]--;
            var result = new ActionResult();
            result.steps.AddRange(Resolve(new Blast { cells = cells, crush = id == "hammer" }, result.msgs));
            CheckEnd();
            return result;
        }

        /* ----- Помощь и второй шанс ----- */
        /// <summary>Честные «+5 ходов»: ходы кончились, отряд жив и до победы рукой подать. Один раз за бой.</summary>
        public bool NearWin()
        {
            if (status != "lose" || moves > 0 || party <= 0 || extraUsed) return false;
            return GoalLeft() <= (L.goal == null ? foeMax * R.nearWinPct : L.goal == Goal.Rocks ? 1 : 2);
        }

        public bool ExtraMoves()
        {
            if (!NearWin()) return false;
            extraUsed = true;
            Revive(R.nearWinMoves, 0);
            return true;
        }

        public bool SecondWind()
        {
            if (status != "lose") return false;
            Revive(SecondWindMoves, SecondWindHp);
            return true;
        }

        void Revive(int extraMoves, int hp)
        {
            moves = Math.Max(0, moves);
            AddBonusMoves(extraMoves);
            party = Math.Max(0, party); Heal(hp);
            status = "play"; reason = "";
        }

        /// <summary>Скрытая помощь после поражений подряд: готовая Стрела, герой цвета слабости заряжен наполовину, отряд подлечен.</summary>
        public void GiveHelp()
        {
            PlaceSpecial(rand.Pick(new[] { Sp.Row, Sp.Col }));
            int hero = L.weak ?? Hero.Jessica;
            if (InParty(hero)) charge[hero] = Math.Max(charge[hero], JsMath.Ceil(Need(hero) * R.helpCharge));
            party = Math.Max(party, Math.Min(maxP, R.helpHp));
            helped = true;
        }

        /// <summary>Финал: медь за оставшиеся ходы.</summary>
        public int FinaleEmbers()
        {
            if (status != "win") return 0;
            int copper = Math.Min(R.finaleMax, JsMath.Ceil(Math.Max(0, moves) * R.finalePerMove));
            return JsMath.Round(copper * (Sk(Hero.Charles) >= 2 ? 1.5 : 1));
        }
    }
}
