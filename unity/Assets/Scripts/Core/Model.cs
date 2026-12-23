using System;
using System.Collections.Generic;

namespace Keepers.Core
{
    /// <summary>Цвета рун. Герой заряжается рунами своего цвета, поэтому его номер — тот же.</summary>
    public static class Rune { public const int Leaf = 0, Stone = 1, Flame = 2, Water = 3, Star = 4, Count = 5, None = -1; }

    public static class Hero { public const int Jeff = 0, Nick = 1, Sem = 2, Jessica = 3, Charles = 4, Count = 5; }

    /// <summary>Спецруны: Стрела по ряду и столбцу, Печать, Сокол, Звёздный Свет. Used — уже сработала в этом ходу, Jeff — стрела Джефа (только в Fx).</summary>
    public static class Sp { public const string Row = "row", Col = "col", Bomb = "bomb", Falcon = "falcon", Star = "star", Used = "used", Jeff = "jeff"; }

    /// <summary>Предметы и помехи на доске.</summary>
    public static class Kind { public const string Rock = "rock", Pot = "pot", Heart = "heart", Bone = "bone", Ice = "ice", Web = "web", Root = "root", Veil = "veil", Ghost = "ghost"; }

    /// <summary>Цели уровня. null — победить врага.</summary>
    public static class Goal { public const string Ice = "ice", Shadow = "shadow", Rocks = "rocks", Ghosts = "ghosts", Collect = "collect"; }

    /// <summary>Клетка доски: руна (c — цвет из Rune) или предмет (c = -1). sp — спецруна из Sp.</summary>
    public sealed class Tile
    {
        public int id, c;
        public string sp;
        public int ice, rock, pot, heart, bone, mine, root;
        public bool ghost;   // в руне сидит призрак
        public int fade;     // через сколько ходов руна погаснет и станет обломком, 0 — не гаснет
        public Tile Clone() => (Tile)MemberwiseClone();
    }

    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int x, y;
        public Cell(int x, int y) { this.x = x; this.y = y; }
        public Cell Step((int x, int y) d, int n = 1) => new Cell(x + d.x * n, y + d.y * n);
        public int Distance(Cell o) => Math.Abs(x - o.x) + Math.Abs(y - o.y);
        public bool Equals(Cell o) => x == o.x && y == o.y;
        public override bool Equals(object o) => o is Cell c && Equals(c);
        public override int GetHashCode() => y * 64 + x;
        public override string ToString() => x + "," + y;
    }

    /// <summary>Состояние Похода или главы: уровень, Шёпот Тени, Дары, бустеры.</summary>
    public sealed class Run
    {
        public string track;          // null — Поход (DATA.levels), иначе chapter1…
        public int level, whisper, runEmbers;
        public List<string> boons = new List<string>();
        public Dictionary<string, int> boost = new Dictionary<string, int>();
        public List<int> heroes = new List<int>();         // кто в отряде
        public List<string> done = new List<string>();     // пройденные главы: от них зависят бустеры
        public int? partyHp;          // здоровье отряда переходит между уровнями главы

        public int Boost(string id) => boost.TryGetValue(id, out var n) ? n : 0;
    }

    /// <summary>Постоянные улучшения (Убежище) и навыки героев (уровень 0–3 по индексу героя).</summary>
    public sealed class Upgrades
    {
        public Dictionary<string, int> lv = new Dictionary<string, int>();
        public int[] sk = new int[5];
        public string trophy;   // какой трофей с босса надет
        public int L(string id) => lv.TryGetValue(id, out var n) ? n : 0;
    }

    /// <summary>Что сделала спецруна или стрела Джефа — для анимации.</summary>
    public sealed class Fx
    {
        public string sp; public int x, y, c;
        public int? a, b, tx, ty, dx, dy;
    }

    /// <summary>Слияние двух спецрун: что вышло (kind), клетки from и at, где они сошлись, их цвета и куда летит Сокол.</summary>
    public sealed class Combo
    {
        public const string Cross = "cross", Wide = "wide", Quake = "quake", Nova = "nova", Swarm = "swarm", Flight = "flight";
        public string kind; public Cell from, at; public int c, c2, dx, dy;
    }

    public sealed class Cracked { public int x, y, left; public string kind; }
    public sealed class ElemFx { public int c; public string t; }

    public sealed class Snapshot
    {
        public Tile[,] board; public bool[,] shadow, veil; public int[,] web;
        public Dictionary<int, int> spawn = new Dictionary<int, int>();
        public Dictionary<int, int> made = new Dictionary<int, int>(); // новая спецруна → ряд, где она собралась (дальше падает со всеми)
    }

    /// <summary>Один шаг каскада для анимации.</summary>
    public sealed class Step
    {
        public List<int> pop = new List<int>();
        public double dmg, wk; public int cascade;
        public List<Cell> dropped = new List<Cell>();   // камни, выпавшие с доски: откуда они ушли
        public List<Cell> burned = new List<Cell>();    // клетки, где сгорела Тень
        public List<Cracked> cracked = new List<Cracked>();
        public List<Fx> fx = new List<Fx>();
        public List<Battle.RunLine> runs = new List<Battle.RunLine>(); // собранные линии и квадраты
        public List<ElemFx> elemFx = new List<ElemFx>();
        public bool convert;
        public Combo combo;                             // удар начался со слияния двух спецрун
        public List<Cell> leap;                         // две руны, которые переставила Белка
        public Snapshot snap;
    }

    public sealed class ActionResult
    {
        public bool ok = true; public string reason;
        public List<Step> steps = new List<Step>();
        public List<string> msgs = new List<string>();
        public List<double> hits = new List<double>();
        public Snapshot swapped, back;
        public PairDef pair;                       // парный приём, который сработал этим умением
    }

    public sealed class Strike { public double dmg; public bool blocked, mine, big; public double counter; }

    public sealed class Special { public int x, y, c; public string sp; }
}
