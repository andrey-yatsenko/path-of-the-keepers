using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Симуляции баланса: сколько боёв выигрывает бот.</summary>
    public static class Sim
    {
        /// <summary>Средние по уровню главы. first — доля побед с первой попытки; left и hpOut — среди этих побед, wounds и dead — тоже по первым попыткам.</summary>
        public sealed class StepResult { public int level; public string name; public double stars, first, tries, hpIn, hpOut, dead, wounds, left, skills; }

        public sealed class LevelResult { public int level; public string name; public double rate, left; }

        /// <summary>
        /// Глава подряд, как у живого игрока: здоровье переходит между уровнями, медь тратится на самый дешёвый навык,
        /// после поражения уровень повторяется, но не больше maxTries раз.
        /// </summary>
        public static List<StepResult> Campaign(string track, int players, long seed, bool novice = true, int maxTries = 8)
        {
            var results = Db.D.Track(track).Select((l, i) => new StepResult { level = i + 1, name = l.name }).ToList();
            for (int player = 0; player < players; player++)
            {
                var meta = StartOfChapter(track);
                for (int i = 0; i < results.Count; i++)
                {
                    SpendCopper(meta);
                    PlayLevel(meta, track, i, results[i], seed + player * 7919 + i * 101, novice, maxTries);
                }
            }
            foreach (var r in results)
            {
                double wins = Math.Max(1, r.first);
                r.stars /= players; r.left /= wins; r.hpOut /= wins;
                r.first /= players; r.tries /= players; r.hpIn /= players; r.dead /= players; r.wounds /= players; r.skills /= players;
            }
            return results;
        }

        /// <summary>Игрок, который прошёл все главы до этой и накопил за них медь.</summary>
        static Meta StartOfChapter(string track)
        {
            var meta = Meta.New();
            foreach (var c in Db.D.Chapters.TakeWhile(c => c.id != track))
            {
                meta.PassUntil(c.id, Meta.Count(c.id));
                meta.embers += Db.D.Track(c.id).Sum(l => l.embers + l.gift + Db.R.avgFinale);
            }
            return meta;
        }

        static void SpendCopper(Meta meta)
        {
            while (meta.BuySkill(Array.IndexOf(meta.skills, meta.skills.Min()))) { }
        }

        static void PlayLevel(Meta meta, string track, int level, StepResult result, long seed, bool novice, int maxTries)
        {
            result.skills += meta.skills.Sum();
            for (int attempt = 0; attempt < maxTries; attempt++)
            {
                var run = meta.StartLevel(track, level); var battle = meta.NewBattle(run, new Rng(seed + attempt));
                int hpIn = battle.party;
                bool win = Bot.PlayBattle(battle, true, novice);
                result.tries++;
                if (attempt == 0) AddFirstTry(result, battle, hpIn, win);
                if (win) { result.stars += Meta.StarsFor(battle); meta.Win(run, battle, 1); return; }
                meta.Lose(run, battle, 1);
            }
            meta.PassUntil(track, level + 1);
        }

        static void AddFirstTry(StepResult result, Battle battle, int hpIn, bool win)
        {
            result.hpIn += hpIn;
            result.wounds += battle.woundTurns / (double)Math.Max(1, battle.turns);
            if (win) { result.first++; result.left += battle.moves; result.hpOut += battle.party; }
            else if (battle.party <= 0) result.dead++;
        }

        /// <summary>Каждый уровень отдельно: полное здоровье, без навыков.</summary>
        public static List<LevelResult> Chapter(string track, int fights, long seed, bool novice = false) =>
            Db.D.Track(track).Select((level, i) =>
            {
                var won = Enumerable.Range(0, fights)
                    .Select(k => new Battle(Battle.NewRun(null, track, i), new Upgrades(), new Rng(seed + i * 1000 + k)))
                    .Where(b => Bot.PlayBattle(b, true, novice)).Select(b => b.moves).ToList();
                return new LevelResult { level = i + 1, name = level.name, rate = (double)won.Count / fights, left = won.DefaultIfEmpty(0).Average() };
            }).ToList();
    }
}
