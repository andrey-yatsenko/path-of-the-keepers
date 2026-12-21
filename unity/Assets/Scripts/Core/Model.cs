using System.Collections.Generic;

namespace Keepers.Core
{
    /// <summary>Клетка доски: руна (c = 0..4) или предмет (c = -1). sp — спецруна: row, col, bomb, falcon, star, used.</summary>
    public sealed class Tile
    {
        public int id, c;
        public string sp;
        public int ice, rock, pot, heart, bone, mine, root;
        public Tile Clone() => (Tile)MemberwiseClone();
    }

    public struct Cell
    {
        public int x, y;
        public Cell(int x, int y) { this.x = x; this.y = y; }
        public override string ToString() => x + "," + y;
    }

    /// <summary>Состояние Похода или главы: уровень, Шёпот Тени, Дары, бустеры.</summary>
    public sealed class Run
    {
        public string track;          // null — Поход (DATA.levels), иначе chapter1…
        public int level, whisper, runEmbers;
        public List<string> boons = new List<string>();
        public Dictionary<string, int> boost = new Dictionary<string, int>();
        public int? partyHp;          // здоровье отряда переходит между уровнями главы

        public int Boost(string id) => boost.TryGetValue(id, out var n) ? n : 0;
    }

    /// <summary>Постоянные улучшения (Убежище) и навыки героев (уровень 0–3 по индексу героя).</summary>
    public sealed class Upgrades
    {
        public Dictionary<string, int> lv = new Dictionary<string, int>();
        public int[] sk = new int[5];
        public int L(string id) => lv.TryGetValue(id, out var n) ? n : 0;
    }

    public sealed class BattleCfg
    {
        public int W = 7, H = 8, spread = 2;
        public string burn = "match", relic = "whisper";
        public double hpMul = 1;
    }

    /// <summary>Что сделала спецруна или стрела Джефа — для анимации.</summary>
    public sealed class Fx
    {
        public string sp; public int x, y, c;
        public int? a, b, tx, ty, dx, dy;
    }

    public sealed class Cracked { public int x, y, left; public string kind; }
    public sealed class ElemFx { public int c; public string t; }

    public sealed class Snapshot
    {
        public Tile[,] board; public bool[,] shadow; public int[,] web;
        public Dictionary<int, int> spawn = new Dictionary<int, int>();
        public Dictionary<int, int> made = new Dictionary<int, int>(); // новая спецруна → ряд, где она собралась (дальше падает со всеми)
    }

    /// <summary>Один шаг каскада для анимации (как step в прототипе).</summary>
    public sealed class Step
    {
        public List<int> pop = new List<int>();
        public double dmg, wk; public int cascade;
        public List<Cell> dropped = new List<Cell>();   // камни, выпавшие с доски: откуда они ушли
        public List<Cracked> cracked = new List<Cracked>();
        public List<Fx> fx = new List<Fx>();
        public List<ElemFx> elemFx = new List<ElemFx>();
        public bool convert;
        public Snapshot snap;
    }

    public sealed class ActionResult
    {
        public bool ok = true; public string reason;
        public List<Step> steps = new List<Step>();
        public List<string> msgs = new List<string>();
        public List<double> hits = new List<double>();
        public Snapshot swapped, back;
    }

    public sealed class Strike { public double dmg; public bool blocked, mine, big; public double counter; }

    public sealed class Special { public int x, y, c; public string sp; }
}
