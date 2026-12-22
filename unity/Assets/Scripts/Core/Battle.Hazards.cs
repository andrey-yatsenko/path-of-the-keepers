using System;
using System.Collections.Generic;
using System.Linq;

namespace Keepers.Core
{
    /// <summary>Помехи глав 4–8: туман и темнота, призраки, обвалы, пепел, жара, босс-зеркало.</summary>
    public sealed partial class Battle
    {
        /// <summary>Клетка скрыта туманом или темнотой: руну не видно, сдвинуть и собрать её нельзя.</summary>
        public bool[,] veil;
        /// <summary>Темнота: сколько ходов клетка ещё светится.</summary>
        int[,] lit;
        public int ghostsGot, collected;
        int ghostsOut, fadeCount, caveCount;
        bool watered;
        /// <summary>Урон от жары за последний ход, для анимации.</summary>
        public int burn;

        public bool Veiled(Cell c) => veil[c.y, c.x];
        bool InDark => L.relight > 0;

        /* ----- Туман и темнота: одна помеха, но туман уходит навсегда, а темнота возвращается ----- */
        public Cell? AddVeil()
        {
            var cell = PickWhere((t, c) => PlainLit(t, c) && web[c.y, c.x] == 0);
            if (cell is Cell c0) veil[c0.y, c0.x] = true;
            return cell;
        }

        /// <summary>Что открывает собранная руна: в тумане соседей, в темноте всё вокруг себя.</summary>
        IEnumerable<Cell> LitFrom(Cell c) => InDark ? Square(c, 1) : Dirs.Select(d => c.Step(d));

        void Unveil(Cell c)
        {
            bool wasDark = Veiled(c);
            veil[c.y, c.x] = false;
            if (InDark && (wasDark || lit[c.y, c.x] > 0)) lit[c.y, c.x] = L.relight + 1;
        }

        /// <summary>Умение любого героя освещает всю пещеру.</summary>
        void LightAll()
        {
            if (InDark) CellsWhere((t, c) => Veiled(c)).ForEach(Unveil);
        }

        void DimLights()
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (lit[y, x] > 0 && --lit[y, x] == 0) veil[y, x] = true;
        }

        /* ----- Призраки: сидят в рунах и каждый ход перелетают в соседнюю. Собрал руну — поймал призрака ----- */
        void SpawnGhosts()
        {
            if (L.goal != Goal.Ghosts) return;
            int n = Math.Min(L.ghostsAt - CountWhere(t => t.ghost), L.ghosts - ghostsOut);
            while (n-- > 0 && PickWhere(PlainLit) is Cell c) { At(c).ghost = true; ghostsOut++; }
        }

        void MoveGhosts()
        {
            if (L.goal != Goal.Ghosts) return;
            foreach (var from in CellsWhere((t, c) => t.ghost))
            {
                var next = Dirs.Select(d => from.Step(d)).Where(c => Inside(c) && PlainLit(At(c), c)).ToList();
                if (next.Count == 0) continue;
                At(from).ghost = false; At(rand.Pick(next)).ghost = true;
                if (L.ghostFog && PlainLit(At(from), from)) veil[from.y, from.x] = true;
            }
            SpawnGhosts();
        }

        /* ----- Обвал: за CaveWarn хода трещит столбец. Спецруна в этом столбце подпирает свод ----- */
        const int CaveWarn = 2, CaveJunk = 3, CaveMinRunes = 4;

        /// <summary>Столбец, который скоро обвалится. null — тихо.</summary>
        public List<Cell> cave;

        void TickCave(List<string> msgs)
        {
            if (L.caveEvery <= 0) return;
            caveCount++;
            if (cave == null)
            {
                if (tele != null || caveCount < L.caveEvery) return;
                var columns = Enumerable.Range(0, W).Select(x => ColumnCells(x).Where(Inside).ToList()).Where(line => line.Count(c => PlainLit(At(c), c)) >= CaveMinRunes).ToList();
                if (columns.Count == 0) return;
                cave = rand.Pick(columns); caveCount = 0;
                msgs.Add(Loc.T("msg.cave.warn"));
            }
            else if (caveCount >= CaveWarn) CaveIn(msgs);
        }

        void CaveIn(List<string> msgs)
        {
            foreach (var c in cave.Where(c => PlainLit(At(c), c)).Take(CaveJunk)) MakeJunk(c);
            party -= L.caveDmg; burn += L.caveDmg; cave = null; caveCount = 0;
            msgs.Add(Loc.T("msg.cave", L.caveDmg));
        }

        void PropCave(List<string> msgs)
        {
            cave = null; caveCount = 0; propped++;
            msgs.Add(Loc.T("msg.cave.held"));
        }

        /// <summary>Сколько обвалов остановлено, для анимации.</summary>
        public int propped;

        /// <summary>Руна превращается в обломок: он не собирается, но рассыпается от совпадения рядом.</summary>
        void MakeJunk(Cell c) => board[c.y, c.x] = new Tile { id = nextId++, c = Rune.None, bone = 1 };

        /* ----- Пепел: руна гаснет, если её не собрать вовремя ----- */
        void FadeRunes(List<string> msgs)
        {
            if (L.fadeEvery <= 0) return;
            var gone = CellsWhere((t, c) => t.fade > 0 && --t.fade == 0);
            gone.ForEach(MakeJunk);
            if (gone.Count > 0) msgs.Add(Loc.T("msg.faded"));
            if (++fadeCount % L.fadeEvery == 0 && PickWhere(PlainLit) is Cell c) At(c).fade = L.fadeT;
        }

        /// <summary>Жара бьёт отряд в каждый ход, в котором не собрали Воду.</summary>
        void Scorch(List<string> msgs)
        {
            if (L.heat <= 0 || watered) return;
            party -= L.heat; burn += L.heat;
            msgs.Add(Loc.T("msg.heat", L.heat));
        }

        /* ----- Зеркало: после удара босс повторяет последнее умение героя против отряда ----- */
        int? reflected;
        const int MirrorJunk = 3, MirrorArmor = 2, MirrorIce = 3, MirrorHeal = 30, MirrorShadow = 3;

        void Mirror(List<string> msgs)
        {
            if (!(reflected is int hero)) return;
            reflected = null;
            switch (hero)
            {
                case Hero.Jeff: Repeat(MirrorJunk, () => { if (PickWhere(PlainLit) is Cell c) MakeJunk(c); }); break;
                case Hero.Nick: armorT = MirrorArmor; break;
                case Hero.Sem: Repeat(MirrorIce, () => Freeze(1)); break;
                case Hero.Jessica: foeHp = Math.Min(foeMax, foeHp + MirrorHeal); break;
                case Hero.Charles: Repeat(MirrorShadow, AddShadow); break;
            }
            msgs.Add(Loc.T("msg.mirror." + hero, L.name));
        }
    }
}
