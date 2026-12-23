using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Умения вместе: парные приёмы двух героев и помощь попутчиков.</summary>
    public sealed partial class Battle
    {
        /// <summary>Чьё умение уже сработало в этот ход.</summary>
        int? lastHero;

        /// <summary>Приём, который выйдет, если сейчас нажать на этого героя. null — пары нет.</summary>
        public PairDef PairWith(int hero) =>
            lastHero is int first ? D.Pairs.Find(p => first != hero && p.heroes.Contains(first) && p.heroes.Contains(hero) && PairOpen(p)) : null;

        /// <summary>Приём открыт, и оба его героя сейчас в отряде.</summary>
        public bool PairOpen(PairDef pair) => run.done.Contains(pair.after) && pair.heroes.All(h => InParty(h) && Guest(h) == null);

        void TryPair(int hero, ActionResult result)
        {
            var pair = PairWith(hero);
            if (pair == null) return;
            result.pair = pair; Tally("pairs");
            result.msgs.Add(pair.name + "! " + Loc.T("msg.pair." + pair.id, pair.n));
            switch (pair.id)
            {
                case "burning": HitTargets(JeffTargets(pair.n), result); break;
                case "brothers": shield += pair.n; Counter(result); break;
                case "late": foreach (int h in pair.heroes) charge[h] += JsMath.Ceil(Need(h) * pair.n / 100.0); break;
                case "mother": Heal(pair.n); shield++; break;
                case "spark": PlaceSpecial(Sp.Star); result.steps.Add(new Step { convert = true, snap = TakeSnapshot() }); break;
            }
        }

        /// <summary>Ник бьёт в ответ, не дожидаясь удара врага.</summary>
        void Counter(ActionResult result)
        {
            if (Shielded) return;
            HitFoe(CounterDmg()); result.hits.Add(CounterDmg());
        }

        /// <summary>Умение попутчика: прыжок Белки, свет в тумане или кирка.</summary>
        void AskGuest(ActionResult result)
        {
            var who = Guest(Hero.Charles);
            switch (who.act)
            {
                case "swap": Leap(result); break;
                case "reveal":
                    CellsWhere((t, c) => Veiled(c)).ForEach(Unveil);
                    timer += who.n;
                    result.steps.Add(new Step { snap = TakeSnapshot() });
                    break;
                case "dig":
                    if (cave != null) PropCave(result.msgs);
                    HitTargets(DigTargets(who.n), result, Rune.Stone);
                    break;
            }
            result.msgs.Add(Loc.T("msg.guest." + who.act, who.name, who.n));
        }

        /* ----- Прыжок Белки: сама меняет местами две любые руны, и совпадение сразу срабатывает. Ход не тратится ----- */
        const int LeapSpecial = 100, LeapGoal = 5, LeapWeak = 3;

        void Leap(ActionResult result)
        {
            if (!(BestLeap() is (Cell a, Cell b))) { PlaceSpecial(Sp.Row); result.steps.Add(new Step { convert = true, snap = TakeSnapshot() }); return; }
            SwapRaw(a.x, a.y, b.x, b.y);
            result.steps.Add(new Step { leap = new List<Cell> { a, b }, snap = TakeSnapshot() });
            result.steps.AddRange(Resolve(null, result.msgs, new List<Cell> { a, b }));
        }

        /// <summary>Самый выгодный обмен двух любых рун. null — ни один не даёт совпадения.</summary>
        (Cell, Cell)? BestLeap()
        {
            var runes = CellsWhere((t, c) => t.c >= 0 && t.sp == null && CanMove(c.x, c.y));
            (Cell, Cell)? best = null; int bestScore = 0;
            for (int i = 0; i < runes.Count; i++)
                for (int j = i + 1; j < runes.Count; j++)
                {
                    var (a, b) = (runes[i], runes[j]);
                    if (At(a).c == At(b).c) continue;
                    SwapRaw(a.x, a.y, b.x, b.y);
                    int score = MakesMatch(a.x, a.y) || MakesMatch(b.x, b.y) ? LeapScore(new List<Cell> { a, b }) : 0;
                    SwapRaw(a.x, a.y, b.x, b.y);
                    if (score > bestScore) { bestScore = score; best = (a, b); }
                }
            return best;
        }

        /// <summary>Сначала самая сильная спецруна, потом цель уровня и слабость врага.</summary>
        int LeapScore(List<Cell> swipe)
        {
            var runs = FindRuns();
            int special = PlanSpecials(runs, swipe).Select(s => SpecialRank(s.sp)).DefaultIfEmpty().Max();
            return special * LeapSpecial
                + runs.SelectMany(r => r.cells).Distinct().Sum(c => 1 + (ServesGoal(At(c), c) ? LeapGoal : 0) + (At(c).c == L.weak ? LeapWeak : 0));
        }

        static int SpecialRank(string sp) => sp == Sp.Star ? 4 : sp == Sp.Bomb ? 3 : sp == Sp.Falcon ? 2 : 1;
    }
}
