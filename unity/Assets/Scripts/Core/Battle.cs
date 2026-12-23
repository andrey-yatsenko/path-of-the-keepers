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
    /// Один бой: состояние и числа. Поле и помехи — Battle.Board, совпадения и спецруны — Battle.Matches,
    /// каскад — Battle.Cascade, ход игрока и врага — Battle.Turn, умения и бустеры — Battle.Heroes.
    /// Порядок вызовов rand влияет на исход: его меняют только вместе с эталонами.
    /// </summary>
    public sealed partial class Battle
    {
        static GameData D => Db.D;
        static Rules R => Db.D.Rules;

        public readonly int W = 7, H = 8;
        public readonly Run run;
        public readonly Upgrades up;
        public readonly Rng rand;
        public Level L;

        // Отряд и враг.
        public int maxP, party, timer, moves, turns, shield, phase = 1, armorT, vulnT, strikes, broken, shuffles, woundTurns;
        public double foeHp, foeMax, relic;
        public int[] charge;
        public List<int> heroesUsed = new List<int>();
        /// <summary>Линия, которую босс отметил для большого удара. null — замаха нет.</summary>
        public List<Cell> tele;

        // Доска.
        public Tile[,] board; public bool[,] shadow; public int[,] web;
        public int rocksGot, rocksOut;
        int nextId = 1, spreadT, rootT;
        /// <summary>Сколько было до победы в начале боя.</summary>
        public double goalMax { get; private set; }

        // Что случилось за последний ход, для анимации.
        public Strike strike;
        public double heal; public int bite;
        public List<Cell> booms = new List<Cell>();

        public bool free, fresh = true, extraUsed, helped;
        bool burnedThisTurn;
        public string status = "play", reason = "";
        /// <summary>Счётчики боя для достижений и журнала.</summary>
        public Dictionary<string, double> cnt = new Dictionary<string, double> { [Sp.Row] = 0, [Sp.Bomb] = 0, [Sp.Falcon] = 0, [Sp.Star] = 0, [Kind.Ice] = 0, ["weak"] = 0, ["relic"] = 0 };

        public Battle(Run run, Upgrades up = null, Rng rand = null)
        {
            this.run = run; this.up = up ?? new Upgrades(); this.rand = rand ?? Rng.FromTime();
            L = D.Track(run.track)[run.level];
            trophy = D.BossTrophies.Find(t => t.id == this.up.trophy);
            guest = FindGuest();
            inParty = Enumerable.Range(0, Hero.Count).Select(h => run.heroes.Contains(h) || guest?.slot == h).ToArray();
            CountWounds();
            maxP = R.partyHp + 10 * this.up.L("hp") + (Sk(Hero.Nick) >= 3 ? 20 : 0) + TrophyN("silk");
            party = Math.Max(1, Math.Min(maxP, run.partyHp ?? maxP));
            foeHp = foeMax = L.hp;
            timer = L.every;
            moves = L.moves + this.up.L("moves") + (Has("hands") ? 3 : 0) + TrophyN("pick");
            relic = Math.Min(RelicFull, L.relicStart + TrophyN("staff"));
            charge = Enumerable.Range(0, Hero.Count).Select(StartCharge).ToArray();
            Fill();
        }

        /* ----- Отряд ----- */
        readonly bool[] inParty; GuestDef guest; int[] woundOrder;
        /// <summary>Герой, который пришёл посреди боя за последнее действие. Экран показывает встречу и сбрасывает.</summary>
        public int? newcomer;

        /// <summary>Герой или попутчик на этом месте есть и сражается.</summary>
        public bool InParty(int hero) => L.heroes && inParty[hero];
        GuestDef FindGuest() => D.Guests.Find(g => g.track == run.track);

        /// <summary>Язык сменили посреди боя: имена и подсказки берём из заново загруженных данных.</summary>
        public void RefreshTexts()
        {
            var fresh = D.Track(run.track)[run.level];
            L.name = fresh.name; L.teach = fresh.teach; if (L.phase2 != null) L.phase2 = fresh.phase2;
            guest = FindGuest();
        }

        /// <summary>Попутчик на этом месте. null — здесь свой герой или никого.</summary>
        public GuestDef Guest(int hero) => guest != null && guest.slot == hero ? guest : null;
        public string NameOf(int hero) => Guest(hero)?.name ?? D.Heroes[hero].name;
        /// <summary>Кто выбывает от ран, по порядку: только те, кто в отряде.</summary>
        public IReadOnlyList<int> WoundOrder => woundOrder;

        void CountWounds() => woundOrder = R.woundOrder.Where(h => inParty[h]).ToArray();

        /// <summary>Герой приходит посреди боя с полным зарядом.</summary>
        void Welcome(int hero, List<string> msgs)
        {
            if (inParty[hero]) return;
            inParty[hero] = true; newcomer = hero; charge[hero] = Need(hero);
            CountWounds();
            msgs.Add(Loc.T("msg.join", D.Heroes[hero].name));
        }

        int StartCharge(int hero)
        {
            double share = Has("songs") ? 0.4 : hero == Hero.Sem && Sk(Hero.Sem) >= 3 ? 0.5 : 0;
            return JsMath.Ceil(Need(hero) * Math.Max(share, TrophyN("lantern") / 100.0));
        }

        /// <summary>Трофей, который отряд взял с собой.</summary>
        readonly BossTrophyDef trophy;
        int TrophyN(string id) => trophy?.id == id ? trophy.n : 0;

        void Tally(string counter, double n = 1)
        {
            cnt.TryGetValue(counter, out double value);
            cnt[counter] = value + n;
        }

        /* ----- Сила героев с учётом навыков и Даров ----- */
        public bool Has(string boon) => run.boons.Contains(boon);
        public int Sk(int hero) => up.sk != null && hero < up.sk.Length && Guest(hero) == null ? up.sk[hero] : 0;
        public int Need(int hero) => JsMath.Round((Guest(hero)?.need ?? D.Heroes[hero].need) * (1 - 0.1 * up.L("train")));
        public int JeffN() => (Has("aim") ? 5 : 3) + (Sk(Hero.Jeff) >= 1 ? 1 : 0) + (Sk(Hero.Jeff) >= 3 ? 1 : 0);
        public int JeffA() => Sk(Hero.Jeff) >= 2 ? 8 : 6;
        public int NickShield() => Sk(Hero.Nick) >= 2 ? 3 : 2;
        /// <summary>Контрудар Ника, когда щит держит удар.</summary>
        public int CounterDmg() => JsMath.Round((Sk(Hero.Nick) >= 1 ? 30 : R.nickCounter) * Mult(Rune.Stone));
        public int SemN() => R.semSpecials + Math.Min(2, Sk(Hero.Sem));
        public int HealAmt() => (Sk(Hero.Jessica) >= 1 ? 40 : 30) + TrophyN("moonleaf");
        /// <summary>Сколько умение героя добавляет по слабости врага.</summary>
        public int WeakHit => R.weakHeroHit + TrophyN("fang");
        /// <summary>Сколько клеток Тени снимает Джессика. На уровне «выжечь Тень» навык не решает всё одним нажатием.</summary>
        public int BurnN() => Sk(Hero.Jessica) < 3 ? 4 : L.goal == Goal.Shadow ? 6 : W * H;
        /// <summary>На сколько ходов Чарльз задерживает врага. Шёпот Тени мешает ему по-разному.</summary>
        public int StealN() => run.whisper >= WhisperCharlesLost ? 3 : run.whisper >= WhisperCharlesTired ? 1 : Sk(Hero.Charles) >= 1 ? 3 : 2;

        /// <summary>Множитель урона руны: слабость, стойкость, броня врага.</summary>
        public double Mult(int color)
        {
            if (color == L.weak) return R.weakMul;
            if (armorT > 0) return 0;
            return color == L.resist ? R.resistMul : 1;
        }

        /* ----- Цель и исход ----- */
        /// <summary>Сколько осталось до победы: камни, лёд, Тень или жизни врага.</summary>
        public double GoalLeft()
        {
            switch (L.goal)
            {
                case Goal.Rocks: return L.rocks - rocksGot;
                case Goal.Ice: return IceCount();
                case Goal.Shadow: return ShadowCount();
                case Goal.Ghosts: return L.ghosts - ghostsGot;
                case Goal.Collect: return Math.Max(0, L.collectN - collected);
                default: return Math.Max(0, foeHp);
            }
        }

        /// <summary>У уровня своя цель: враг под щитом, руны и герои его не ранят, победить можно только целью.</summary>
        public bool Shielded => L.goal != null;

        /// <summary>Удар по врагу. Возвращает урон, который прошёл: под щитом — 0.</summary>
        double HitFoe(double damage)
        {
            if (Shielded) return 0;
            foeHp -= damage;
            return damage;
        }

        /// <summary>Ходы сверх уровня: Эликсир, «+5 ходов», Второе дыхание. Для звёзд они не считаются.</summary>
        public int bonusMoves { get; private set; }
        public int OwnMoves => moves - bonusMoves;

        void AddBonusMoves(int n)
        {
            moves += n;
            bonusMoves += n;
        }

        public bool Done() => GoalLeft() <= 0;

        public bool CheckEnd()
        {
            if (Done()) { status = "win"; return true; }
            if (party > 0 && moves > 0) return false;
            status = "lose";
            reason = Loc.T(party <= 0 ? "reason.party" : L.goal == null ? "reason.moves" : "reason." + L.goal);
            return true;
        }

        /* ----- Раны: каждые 20% потерянного здоровья выводят из строя одного героя, сильных раньше (R.woundOrder).
           Джессики в списке нет: лечить можно всегда, и лечение возвращает остальных. ----- */
        const double WoundStep = 0.2, Epsilon = 1e-9;

        /// <summary>hp — здоровье, которое сейчас показано на экране: герой выбывает в момент, когда удар долетел.</summary>
        public int WoundedN(int? hp = null)
        {
            double lost = 1 - Math.Max(0, hp ?? party) / (double)maxP;
            return Math.Min(woundOrder.Length, (int)Math.Floor(lost / WoundStep + Epsilon));
        }

        public bool Wounded(int hero, int? hp = null) => L.heroes && Array.IndexOf(woundOrder, hero, 0, WoundedN(hp)) >= 0;

        public bool AnyWounded => L.heroes && WoundedN() > 0;

        /// <summary>Здоровье, при котором герой вернётся в строй.</summary>
        public int WoundHeal(int hero) => (int)Math.Floor(maxP * (1 - (Array.IndexOf(woundOrder, hero) + 1) * WoundStep) + Epsilon) + 1;

        /// <summary>Новый Поход или глава: стартовые бустеры, плюс Факелы от улучшения «pack».</summary>
        public static Run NewRun(Upgrades up = null, string track = null, int level = 0)
        {
            var run = new Run { track = track, level = level, boost = new Dictionary<string, int>(D.StartBoosters), heroes = Party.At(track, level), done = Party.ChaptersBefore(track) };
            run.boost["torch"] = run.Boost("torch") + (up?.L("pack") ?? 0);
            return run;
        }
    }
}
