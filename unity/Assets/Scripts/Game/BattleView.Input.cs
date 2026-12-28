using Keepers.Core;
using UnityEngine;

namespace Keepers.Game
{
    /// <summary>Палец на доске: свайп, выбор руны нажатием и свайп, сделанный раньше, чем закончился прошлый ход.</summary>
    public sealed partial class BattleView
    {
        public void OnSwipe(int x, int y, int dx, int dy)
        {
            if (b == null || b.status != "play") return;
            if (busy) { Remember(x, y, dx, dy); return; }
            Deselect();
            TrySwap(new Cell(x, y), new Cell(x + dx, y + dy));
        }

        /* ---------- Свайп, сделанный раньше времени ---------- */
        const float RememberFor = 1.6f; // более старый свайп игрок уже забыл
        (int rune, int dx, int dy, float at)? next;

        /// <summary>Ход ещё показывается, а палец уже двинул руну. Запоминаем саму руну, а не клетку: пока всё падает, она может сместиться.</summary>
        void Remember(int x, int y, int dx, int dy) { if (board.RuneAt(x, y) is int rune) next = (rune, dx, dy, Time.time); }

        /// <summary>Ход показан: делаем запомненный свайп, если руна ещё на доске.</summary>
        void PlayNext()
        {
            if (!(next is (int rune, int dx, int dy, float at))) return;
            next = null;
            if (busy || Overlay || Aiming || b.status != "play" || Time.time - at > RememberFor || !board.TryFind(rune, out int x, out int y, out _)) return;
            Deselect(); TrySwap(new Cell(x, y), new Cell(x + dx, y + dy));
        }

        public void OnTap(int x, int y)
        {
            if (busy || b == null || b.status != "play") return;
            var c = new Cell(x, y); Touch();
            if (selected is Cell s)
            {
                Deselect();
                if (s.x == x && s.y == y) return;
                if (Mathf.Abs(s.x - x) + Mathf.Abs(s.y - y) == 1) { TrySwap(s, c); return; }
            }
            selected = c; board.Select(c); sfx.Play("click");
        }
    }
}
