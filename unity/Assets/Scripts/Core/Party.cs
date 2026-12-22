using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Когда герой приходит в отряд: после уровня level главы track. Без track — пока нигде.</summary>
    public sealed class JoinDef { public int hero, level; public string track; }

    /// <summary>Попутчик: занимает место отсутствующего героя на время одной главы. act — его умение: swap, reveal или dig, n — сила.</summary>
    public sealed class GuestDef { public string track, id, art, name, role, act; public int slot, need, n; }

    /// <summary>Состав отряда. Отряд собирается по пути: сначала трое, остальных находят по сюжету (joins в game-data.json).</summary>
    public static class Party
    {
        static GameData D => Db.D;

        public static JoinDef Join(int hero) => D.Joins.Find(j => j.hero == hero);

        /// <summary>Кто в отряде у того, кто дошёл до этого уровня впервые. Поход открывается после первой главы.</summary>
        public static List<int> At(string track, int level) => Heroes(j => track == null
            ? Order(j.track) == 0
            : Order(track) > Order(j.track) || (track == j.track && level > j.level));

        /// <summary>Кто в отряде: те, кто был всегда, и те, чья встреча уже произошла.</summary>
        public static List<int> Heroes(System.Func<JoinDef, bool> met) =>
            Enumerable.Range(0, Hero.Count).Where(h => !(Join(h) is JoinDef j) || (j.track != null && met(j))).ToList();

        /// <summary>Главы, пройденные к этому уровню.</summary>
        public static List<string> ChaptersBefore(string track) =>
            D.Chapters.Take(track == null ? 1 : Order(track)).Select(c => c.id).ToList();

        static int Order(string track) => D.Chapters.FindIndex(c => c.id == track);
    }
}
