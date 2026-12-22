using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Строка журнала боёв: по ней видно, где игроки застревают. Поля как в журнале прототипа.</summary>
    public sealed class LogRow
    {
        public string k, n, r;            // бой, враг, итог: win, lose, quit
        public int mv, ml, m0, s, st;     // сделано ходов, осталось, было, секунды, звёзды
        public int cas, sp, hp, h, x;     // лучший каскад, спецруны, жизни врага в %, скрытая помощь, «+5 ходов»
        public long t;
    }

    /// <summary>Сводка журнала по одному бою.</summary>
    public sealed class LogStat { public string k, n; public int N, quit, help, extra, hard, bore; public double win, secs, stars; }

    /// <summary>
    /// Прогресс игрока между боями: звёзды, жизни, медь (embers) и золото (gems), навыки, достижения, журнал.
    /// Правила перенесены из prototype/ui.js (META). Экранов здесь нет, только данные; хранится одной строкой JSON.
    /// </summary>
    public sealed class Meta
    {
        public int embers, gems, lives;
        public long lifeTs;
        public string mode = "chapter", track = "chapter1";
        public Dictionary<string, int> up = new Dictionary<string, int>();
        public int[] skills = new int[5];
        /// <summary>Для какого по счёту навыка уже показали предложение прокачки: каждый предлагаем один раз.</summary>
        public int skillOffered;
        public Dictionary<string, int> stats = new Dictionary<string, int>();
        public Dictionary<string, int> passed = new Dictionary<string, int>();         // сколько уровней главы пройдено
        public Dictionary<string, List<int>> stars = new Dictionary<string, List<int>>();
        public Dictionary<string, int> party = new Dictionary<string, int>();          // здоровье отряда между уровнями главы
        public Dictionary<string, int> boost;                                          // запас бустеров: общий для всех уровней глав
        /// <summary>ТЕСТ (убрать перед релизом): все уровни открыты, бой можно пройти кнопкой. Включается в настройках.</summary>
        public bool test;
        public int v;                                                                  // версия уровней: после смены карт и целей карточки «Новое» показываем заново
        public Dictionary<string, int> streak = new Dictionary<string, int>();         // поражения подряд
        public List<string> seen = new List<string>(), ach = new List<string>(), trophies = new List<string>();
        public List<LogRow> log = new List<LogRow>();
        public LogRow pending;                                                         // начатый бой: если игру закрыли, это выход

        /// <summary>Часы в миллисекундах; тест подставляет свои.</summary>
        public Func<long> Now = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        static GameData D => Db.D;
        static Rules R => Db.R;

        const int Version = 33;
        /// <summary>Уровни, вставленные в главы в версии 33: их индексы. Старый прогресс сдвигается, чтобы боссы остались пройденными.</summary>
        static readonly Dictionary<string, int[]> Inserted33 = new Dictionary<string, int[]> { ["chapter2"] = new[] { 4, 9 }, ["chapter3"] = new[] { 3, 5, 7, 8, 10, 11 } };
        public static Meta New() => new Meta { v = Version, gems = D.Economy.startGems, lives = R.livesMax, boost = new Dictionary<string, int>(D.StartBoosters) };

        public static Meta Load(string json)
        {
            var m = Parse(json);
            if (m == null) return New();
            if (m.skills == null || m.skills.Length != 5) m.skills = new int[5];
            if (m.v < 33) m.ShiftProgress(Inserted33);
            if (m.v != Version) { m.v = Version; m.seen.Clear(); }
            m.RefundSkills();
            if (m.boost == null) m.boost = new Dictionary<string, int>(D.StartBoosters);
            if (m.pending != null) { m.pending.r = "quit"; m.AddLog(m.pending); m.pending = null; }
            return m;
        }
        public string Save() => Json.Save(this);

        /// <summary>Сохранение есть, но прочитать его нельзя: игра начнётся заново, поэтому запись надо отложить.</summary>
        public static bool Broken(string json) => !string.IsNullOrEmpty(json) && Parse(json) == null;

        static Meta Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return Json.Parse<Meta>(json); } catch (JsonException) { return null; }
        }

        /* ---------- Счётчики ---------- */
        public int Stat(string k) => stats.TryGetValue(k, out var n) ? n : 0;
        public void Add(string k, int n = 1) => stats[k] = Stat(k) + n;
        static int Get(Dictionary<string, int> d, string k) => d.TryGetValue(k, out var n) ? n : 0;
        public Upgrades Ups() => new Upgrades { lv = new Dictionary<string, int>(up), sk = (int[])skills.Clone(), trophy = Worn?.id };

        /* ---------- Главы и звёзды ---------- */
        static int Ix(string t) => D.Chapters.FindIndex(c => c.id == t);
        public static ChapterDef Info(string t) => D.Chapters[Ix(t)];
        public static int Number(string t) => Ix(t) + 1;
        public static string NextChapter(string t) => Ix(t) + 1 < D.Chapters.Count ? D.Chapters[Ix(t) + 1].id : null;
        static string Key(string t) => "ch" + Number(t);
        public static int Count(string t) => D.Track(t).Count;
        public int Passed(string t) => Get(passed, t);
        public bool Done(string t) => Passed(t) >= Count(t);
        public int StarsAt(string t, int i) => stars.TryGetValue(t, out var a) && i < a.Count ? a[i] : 0;
        public int Stars(string t, bool withoutBoss = false) => Enumerable.Range(0, Count(t) - (withoutBoss ? 1 : 0)).Sum(i => StarsAt(t, i));
        public int AllStars() => D.Chapters.Sum(c => Stars(c.id));
        /// <summary>Следующая глава открывается победой над боссом предыдущей.</summary>
        public bool ChapterOpen(string t) => test || Ix(t) <= 0 || Done(D.Chapters[Ix(t) - 1].id);
        public bool BossOpen(string t) => test || Stars(t, true) >= Info(t).bossStars;
        public bool LevelOpen(string t, int i) => test || (ChapterOpen(t) && i <= Passed(t));
        /// <summary>Текущий уровень на карте: первый непройденный в последней открытой главе.</summary>
        public (string t, int i) Current()
        {
            foreach (var c in D.Chapters) if (ChapterOpen(c.id) && !Done(c.id)) return (c.id, Passed(c.id));
            var last = D.Chapters[D.Chapters.Count - 1].id; return (last, Count(last) - 1);
        }
        public bool AnyProgress => Stat("levels") > 0 || passed.Values.Any(n => n > 0);

        /// <summary>Звёзды — за ходы в запасе, без добавленных. Третья — только если к концу боя никто не ранен.</summary>
        public static int StarsFor(Battle b)
        {
            if (b.OwnMoves < b.L.moves * R.starMoves[0]) return 1;
            return b.OwnMoves >= b.L.moves * R.starMoves[1] && !b.AnyWounded ? 3 : 2;
        }
        public static string FightKey(Run r) => (r.track ?? "run") + ":" + r.level;

        /// <summary>ТЕСТ: отмечает всё до уровня i пройденным на три звезды.</summary>
        public void PassUntil(string t, int i)
        {
            foreach (var c in D.Chapters)
            {
                int n = c.id == t ? i : Count(c.id);
                if (!stars.TryGetValue(c.id, out var a)) stars[c.id] = a = new List<int>();
                while (a.Count < n) a.Add(0);
                for (int k = 0; k < n; k++) a[k] = 3;
                passed[c.id] = Math.Max(Passed(c.id), n);
                if (c.id == t) break;
            }
            GiftSkills();
        }

        /// <summary>Глава выросла: места новых уровней внутри пройденного считаются пройденными, но без звёзд.</summary>
        void ShiftProgress(Dictionary<string, int[]> inserted)
        {
            foreach (var (t, places) in inserted.Select(p => (p.Key, p.Value)))
            {
                int won = Passed(t); if (won == 0) continue;
                stars.TryGetValue(t, out var row);
                foreach (int place in places.Where(place => place < won))
                {
                    if (row != null && place <= row.Count) row.Insert(place, 0);
                    won++;
                }
                passed[t] = won; trophies.Remove(t);
            }
        }

        /* ---------- Трофеи с боссов: носить можно один ---------- */
        public string worn;
        public bool HasTrophy(BossTrophyDef trophy) => Done(trophy.track);
        /// <summary>Надетый трофей. Первый добытый отряд надевает сам.</summary>
        public BossTrophyDef Worn => D.BossTrophies.Find(t => t.id == worn && HasTrophy(t)) ?? D.BossTrophies.Find(HasTrophy);
        public void Wear(BossTrophyDef trophy) { if (HasTrophy(trophy)) worn = trophy.id; }

        /* ---------- Отряд ---------- */
        /// <summary>Герой уже в отряде: он был с начала или встреча с ним пройдена.</summary>
        public bool HasHero(int hero) => !(Party.Join(hero) is JoinDef j) || (j.track != null && Passed(j.track) > j.level);
        public IEnumerable<int> Heroes => Enumerable.Range(0, Hero.Count).Where(HasHero);
        List<string> Finished() => D.Chapters.Where(c => Done(c.id)).Select(c => c.id).ToList();

        /// <summary>Первый навык нового героя — подарок.</summary>
        void GiftSkills()
        {
            foreach (int hero in Heroes) if (Party.Join(hero) != null) skills[hero] = Math.Max(1, skills[hero]);
        }

        /// <summary>Старые сохранения: за навыки героев, которых в отряде ещё нет, возвращаем медь.</summary>
        void RefundSkills()
        {
            for (int hero = 0; hero < skills.Length; hero++)
                while (skills[hero] > 0 && !HasHero(hero)) embers += D.SkillCost[--skills[hero]];
        }

        /* ---------- Сценки ---------- */
        /// <summary>Сценка перед уровнем: каждая глава начинается своей. null — её уже видели или здесь её нет.</summary>
        public List<SceneLine> TakeIntro(string t, int i) => i == 0 ? TakeScene(t, "intro", Info(t).intro) : null;

        /// <summary>Сценка после победы над боссом. У последней главы две концовки: с Реликвией и без неё.</summary>
        public List<SceneLine> TakeOutro(string t, bool relicSpent) =>
            relicSpent && Info(t).outroDark != null ? TakeScene(t, "outroDark", Info(t).outroDark) : TakeScene(t, "outro", Info(t).outro);

        List<SceneLine> TakeScene(string t, string part, List<SceneLine> lines)
        {
            string key = $"scene:{t}:{part}";
            if (lines == null || seen.Contains(key)) return null;
            seen.Add(key);
            return lines;
        }

        /* ---------- Начало боя ---------- */
        public Run StartLevel(string t, int i)
        {
            mode = "chapter"; track = t;
            var r = Battle.NewRun(Ups(), t, i);
            r.heroes = Party.Heroes(j => HasHero(j.hero) || r.heroes.Contains(j.hero)); r.done = Finished();
            r.boost = boost;   // запас бустеров переходит между уровнями
            // Здоровье отряда переходит только на новый уровень; старые переигрываются с полным.
            if (i == Passed(t) && i > 0 && party.TryGetValue(t, out var hp)) r.partyHp = Math.Max(R.minStartHp, hp);
            return r;
        }
        public Run StartRun() { mode = "run"; Add("runs"); var r = Battle.NewRun(Ups()); r.heroes = Party.Heroes(j => HasHero(j.hero) || r.heroes.Contains(j.hero)); r.done = Finished(); return r; }

        /// <summary>После двух поражений подряд доска чуть добрее. Игроку не говорим.</summary>
        public Battle NewBattle(Run r, Rng rand)
        {
            var b = new Battle(r, Ups(), rand);
            if (Get(streak, FightKey(r)) >= R.helpAfter) b.GiveHelp();
            return b;
        }

        public static List<BoonDef> BoonChoices(Run r, Meta m, Rng rand) =>
            rand.Shuffle(D.Boons.Where(b => !r.boons.Contains(b.id) && b.heroes.All(r.heroes.Contains)).ToList()).Take(3 + Get(m.up, "lib")).ToList();

        /* ---------- Итог боя ---------- */
        public sealed class WinInfo { public BossTrophyDef trophy; public int? found; public int stars, embers, finale, gift, bonus, partyHp = -1, partyMax, camp, needHp; public bool last; }

        /// <summary>Счётчики боя переносятся один раз за бой.</summary>
        public void Bank(Battle b)
        {
            foreach (var k in new[] { "row", "falcon", "bomb", "star", "ice", "weak", "relic", "ghost", "pairs" }) Add(k, JsMath.Round(b.cnt.GetValueOrDefault(k)));
            if (b.L.heroes && Enumerable.Range(0, Hero.Count).Where(b.InParty).All(b.heroesUsed.Contains)) Add("team");
        }

        public WinInfo Win(Run r, Battle b, int seconds, bool skipped = false)
        {
            var w = new WinInfo { stars = StarsFor(b), finale = b.FinaleEmbers() };
            // Ходов на третью звезду хватило, помешали раны: скажем, сколько здоровья нужно.
            if (w.stars == 2 && b.OwnMoves >= b.L.moves * R.starMoves[1]) w.needHp = b.WoundHeal(b.WoundOrder[0]);
            w.embers = b.L.embers + w.finale;
            if (skipped) pending = null; else Log("win", r, b, seconds);   // пропущенный бой не портит статистику
            streak.Remove(FightKey(r)); Bank(b);
            embers += w.embers; Add("levels");
            if (r.track == null)
            {
                r.runEmbers += w.embers; stats["best"] = Math.Max(Stat("best"), r.level + 1);
                w.last = r.level == Count(null) - 1;
                if (w.last) { Add("runsWon"); if (r.whisper >= 8) Add("darkRun"); }
                return w;
            }
            string t = r.track; int i = r.level, n = Count(t); w.last = i == n - 1;
            var met = Heroes.ToList();
            // Привал: здоровье переходит на следующий новый уровень, после босса — полное.
            if (i == Passed(t))
            {
                w.gift = b.L.gift; embers += w.gift;
                if (w.last) { party.Remove(t); w.trophy = D.BossTrophies.Find(x => x.track == t); }
                else { w.camp = R.campHeal + (skills[3] >= 2 ? 10 : 0); w.partyMax = b.maxP; w.partyHp = party[t] = Math.Min(b.maxP, Math.Max(0, b.party) + w.camp); }
            }
            if (!stars.TryGetValue(t, out var a)) stars[t] = a = new List<int>();
            while (a.Count <= i) a.Add(0);
            a[i] = Math.Max(a[i], w.stars);
            Add(Key(t) + "won"); if (w.last) { Add(Key(t) + "boss"); if (t == D.Chapters[0].id && b.cnt["relic"] == 0) Add("pureBoss"); }
            passed[t] = Math.Max(Passed(t), Math.Min(i + 1, n)); GiftSkills();
            foreach (int h in Heroes.Except(met).Where(h => !b.InParty(h) || b.Guest(h) != null)) w.found = h; // кто пришёл посреди боя, того уже встретили
            if (!trophies.Contains(t) && Stars(t) == n * 3) { trophies.Add(t); w.bonus = Info(t).allStarsEmbers; embers += w.bonus; }
            return w;
        }

        public void Lose(Run r, Battle b, int seconds) { Log("lose", r, b, seconds); var k = FightKey(r); streak[k] = Get(streak, k) + 1; }

        /// <summary>Бой продолжился («+5 ходов» или Второе дыхание): поражение не считается.</summary>
        public void Unlose(Run r) { if (log.Count > 0 && log[log.Count - 1].r == "lose") log.RemoveAt(log.Count - 1); var k = FightKey(r); streak[k] = Math.Max(0, Get(streak, k) - 1); }

        public void EndRun() => embers += R.runConsolationEmbers;

        /* ---------- Жизни: −1 за проигрыш или выход из начатого боя, +1 каждые lifeRefillMin минут ---------- */
        static long LifeMs => R.lifeRefillMin * 60000L;
        /// <summary>Начисляет жизни за прошедшее время. true — жизней стало больше.</summary>
        public bool Refill()
        {
            if (lives >= R.livesMax) { lifeTs = 0; return false; }
            long now = Now();
            if (lifeTs == 0 || lifeTs > now) lifeTs = now;
            int n = (int)Math.Min(R.livesMax, (now - lifeTs) / LifeMs);
            if (n <= 0) return false;
            lives = Math.Min(R.livesMax, lives + n); lifeTs = lives >= R.livesMax ? 0 : lifeTs + n * LifeMs;
            return true;
        }
        public void LoseLife() { Refill(); if (lives >= R.livesMax) lifeTs = Now(); lives = Math.Max(0, lives - 1); Add("livesLost"); }
        public void FillLives() { lives = R.livesMax; lifeTs = 0; Add("livesBought"); }
        /// <summary>Время до следующей жизни, «м:сс».</summary>
        public string NextLife() { long s = Math.Max(0, (lifeTs + LifeMs - Now() + 999) / 1000); return $"{s / 60}:{s % 60:00}"; }

        /* ---------- Деньги, навыки, улучшения ---------- */
        public bool Pay(int cost) { if (gems < cost) return false; gems -= cost; Add("gemsSpent", cost); return true; }
        /// <summary>Бустер покупается за медь. Золото тратится только на жизни и продолжение боя.</summary>
        public bool BuyBooster(Run r, string id)
        {
            int c = D.Economy.price.boosterCu; if (embers < c) return false;
            embers -= c; r.boost[id] = r.Boost(id) + 1; Add("bought"); return true;
        }
        public bool BuySkill(int hero)
        {
            if (!(SkillPrice(hero) is int price) || embers < price) return false;
            embers -= price; skills[hero]++; return true;
        }

        /// <summary>Цена следующего навыка героя. null — все открыты или героя нет в отряде.</summary>
        public int? SkillPrice(int hero) => HasHero(hero) && skills[hero] < D.HeroSkills[hero].Count ? D.SkillCost[skills[hero]] : (int?)null;

        /// <summary>Герой, чей следующий навык дешевле всех: до него и копит игрок. null — открыты все навыки.</summary>
        public int? NextSkillHero()
        {
            int? best = null;
            for (int hero = 0; hero < skills.Length; hero++)
                if (SkillPrice(hero) is int price && (best == null || price < SkillPrice(best.Value))) best = hero;
            return best;
        }

        public bool CanLearn => NextSkillHero() is int hero && embers >= SkillPrice(hero);

        /// <summary>Кого предложить прокачать после победы. Возвращает героя один раз на каждый навык, дальше напоминает только значок.</summary>
        public int? TakeSkillOffer()
        {
            int next = skills.Sum() + 1;
            if (!CanLearn || skillOffered >= next) return null;
            skillOffered = next;
            return NextSkillHero();
        }
        public bool BuyUpgrade(string id)
        {
            var u = D.Upgrades.Find(x => x.id == id); int l = Get(up, id);
            if (u == null || l >= u.max || embers < D.UpgradeCost[l]) return false;
            embers -= D.UpgradeCost[l]; up[id] = l + 1; return true;
        }
        public int Up(string id) => Get(up, id);

        /* ---------- Достижения ---------- */
        public int Progress(AchievementDef a) => a.stat == "ch1stars" ? Stars(D.Chapters[0].id) : Stat(a.stat);
        public bool Unlocked(string id) => D.Achievements.Any(a => a.reward.id == id && ach.Contains(a.id));
        /// <summary>Выдаёт награды за новые достижения и возвращает их.</summary>
        public List<AchievementDef> CheckAch()
        {
            var fresh = D.Achievements.Where(a => !ach.Contains(a.id) && Progress(a) >= a.need).ToList();
            foreach (var a in fresh) { ach.Add(a.id); if (a.reward.kind == "embers") embers += a.reward.n; gems += a.gems; }
            return fresh;
        }

        /* ---------- Журнал боёв ---------- */
        static LogRow Row(string res, Run r, Battle b, int seconds) => new LogRow
        {
            k = FightKey(r), n = b.L.art, r = res, mv = b.turns, ml = Math.Max(0, b.moves), m0 = b.L.moves, s = seconds,
            st = res == "win" ? StarsFor(b) : 0, cas = b.cnt.TryGetValue("maxCas", out var mc) ? (int)mc : 0, sp = (int)(b.cnt["row"] + b.cnt["bomb"] + b.cnt["falcon"] + b.cnt["star"]),
            hp = b.L.goal != null ? JsMath.Round(Math.Min(1, b.GoalLeft() / Math.Max(1, b.goalMax)) * 100) : JsMath.Round(Math.Max(0, b.foeHp) / b.foeMax * 100),
            h = b.helped ? 1 : 0, x = b.extraUsed ? 1 : 0,
        };
        void AddLog(LogRow e) { if (e.t == 0) e.t = Now(); log.Add(e); if (log.Count > R.logMax) log.RemoveRange(0, log.Count - R.logMax); }
        public void Log(string res, Run r, Battle b, int seconds) { pending = null; AddLog(Row(res, r, b, seconds)); }
        /// <summary>Запоминает начатый бой: если игру закроют, он попадёт в журнал как выход.</summary>
        public void Track(Run r, Battle b, int seconds) { pending = Row("quit", r, b, seconds); pending.t = Now(); }

        /// <summary>«Скука» 0–100: выходы, победы с большим запасом, мало событий, долгие ходы. «Трудность» — доля поражений.</summary>
        public List<LogStat> LogStats() => log.GroupBy(e => e.k).Select(g =>
        {
            var a = g.ToList(); double n = a.Count; var win = a.Where(e => e.r == "win").ToList(); int quit = a.Count(e => e.r == "quit");
            double easy = win.Count(e => (double)e.ml / e.m0 >= 0.4), perMove = a.Sum(e => e.s) / (double)Math.Max(1, a.Sum(e => e.mv));
            double action = a.Average(e => Math.Min(1, (e.sp + Math.Max(0, e.cas - 1)) / (double)Math.Max(1, e.mv) * 2));
            return new LogStat
            {
                k = g.Key, n = a[0].n, N = a.Count, quit = quit, win = win.Count / n, secs = a.Average(e => e.s), stars = win.Count > 0 ? win.Average(e => e.st) : 0,
                help = a.Count(e => e.h > 0), extra = a.Count(e => e.x > 0), hard = JsMath.Round(100 * a.Count(e => e.r == "lose") / n),
                bore = JsMath.Round(100 * (0.35 * quit / n + 0.3 * easy / n + 0.2 * (1 - action) + 0.15 * Math.Min(1, Math.Max(0, perMove - 4) / 8))),
            };
        }).OrderByDescending(x => x.bore).ToList();
    }
}
