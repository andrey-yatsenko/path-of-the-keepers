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

        /// <summary>Умение попутчика: обмен любых рун, свет в тумане или кирка.</summary>
        void AskGuest(ActionResult result)
        {
            var who = Guest(Hero.Charles);
            switch (who.act)
            {
                case "swap": free = true; break;
                case "reveal":
                    CellsWhere((t, c) => Veiled(c)).ForEach(Unveil);
                    var dark = CellsWhere((t, c) => Dark(c)).Take(who.n).ToList();
                    foreach (var c in dark) shadow[c.y, c.x] = false;
                    timer++;
                    result.steps.Add(new Step { burned = dark, snap = TakeSnapshot() });
                    break;
                case "dig": HitTargets(JeffTargets(who.n), result); break;
            }
            result.msgs.Add(Loc.T("msg.guest." + who.act, who.name));
        }
    }
}
