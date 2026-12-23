using System.Collections;
using System.Linq;
using Keepers.Core;
using UnityEngine;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>Крупные зрелища: у каждой пары спецрун своё разрушение. Здесь же прыжок Белки.</summary>
    public sealed partial class BattleView
    {
        const float MergeTime = 0.34f, ComboStep = 0.06f;       // слияние двух рун; за сколько волна проходит одну клетку
        const float HopTime = 0.3f, HopRest = 0.12f;

        /// <summary>Две спецруны втягивают свет и сливаются в одну. Возвращает, сколько это длится.</summary>
        float Merge(Combo combo)
        {
            var at = CellPos(combo.at.x, combo.at.y); float u = board.CellSize;
            Pace.Move(MergeTime + 1.5f); sfx.Play("gust"); Haptics.Medium();
            board.Merge(combo.from, combo.at, MergeTime * 0.7f);
            for (int k = 0; k < 3; k++)
            {
                float reach = u * (2.6f - 0.5f * k);
                vfx.After(k * 0.05f, () => { vfx.Gather(at, Elem.Bright(combo.c), 10, reach); vfx.Gather(at, ComboColor(combo), 10, reach); });
            }
            vfx.After(MergeTime * 0.7f, () => { vfx.Glint(at, u * 1.6f); vfx.Puff(at, Color.white, u * 3, 0.2f); board.Bump(combo.at.x, combo.at.y); });
            return MergeTime;
        }

        static Color ComboColor(Combo combo) => combo.c2 >= 0 ? Elem.Bright(combo.c2) : Gold;

        /// <summary>Взрыв слившейся пары: форма у каждой своя, её дорисовывает волна по рунам (ComboDelay).</summary>
        void Unleash(Step st)
        {
            var combo = st.combo; var at = CellPos(combo.at.x, combo.at.y); float u = board.CellSize; var one = Elem.Bright(combo.c); var two = ComboColor(combo);
            sfx.Play("boom"); sfx.Play("whoosh"); Haptics.Heavy(); vfx.HitStop(0.09f); vfx.Shake(boardFrame, 22, 0.45f); vfx.Punch(boardFrame, 0.045f, 0.4f);
            switch (combo.kind)
            {
                case Combo.Cross: vfx.Shock(at, one, u * 4); Rays(combo, 0, u * 1.9f); break;
                case Combo.Wide: vfx.Blast(at, u * 4.2f, one); vfx.Shock(at, two, u * 7); Rays(combo, 1, u * 1.35f); break;
                case Combo.Quake:
                    vfx.Decal("Fx/cracks", at, u * 5.5f, 1.1f); vfx.Blast(at, u * 5.2f, one); vfx.Burst(at, Rune.Stone, 24, 1.8f);
                    vfx.After(0.1f, () => vfx.Shock(at, two, u * 6.5f)); vfx.After(0.2f, () => vfx.Shock(at, Gold, u * 9));
                    break;
                case Combo.Nova:
                    sfx.Play("star"); vfx.Flash(null, new Color(1, 0.97f, 0.82f, 0.75f), 0.55f);
                    for (int k = 0; k < 4; k++) { float size = u * (5 + 4 * k); var ring = k % 2 == 0 ? Gold : Color.white; vfx.After(k * 0.09f, () => vfx.Shock(at, ring, size)); }
                    vfx.Burst(at, Rune.Star, 34, 2.6f);
                    break;
                case Combo.Swarm:
                    sfx.Play("star"); vfx.Shock(at, Gold, u * 6); vfx.Burst(at, Rune.Star, 20, 2);
                    foreach (var f in st.fx) { var to = CellPos(f.x, f.y); vfx.Beam(at, to, at, Elem.Bright(f.c), u * 0.5f); }
                    break;
                case Combo.Flight: Flight(combo, at, u); break;
            }
        }

        /// <summary>Лучи крестом через всю доску: side — сколько рядов и столбцов по бокам. По каждому лучу от середины к краям катится вал.</summary>
        void Rays(Combo combo, int side, float width)
        {
            int cx = combo.at.x, cy = combo.at.y; var one = Elem.Bright(combo.c); var two = ComboColor(combo);
            for (int d = -side; d <= side; d++)
            {
                int x = cx + d, y = cy + d;
                if (y >= 0 && y < b.H) { vfx.Beam(CellPos(0, y), CellPos(b.W - 1, y), CellPos(cx, y), one, width); Roll(cx, y, 0, y, combo.c); Roll(cx, y, b.W - 1, y, combo.c); }
                if (x >= 0 && x < b.W) { vfx.Beam(CellPos(x, 0), CellPos(x, b.H - 1), CellPos(x, cy), two, width); Roll(x, cy, x, 0, combo.c2); Roll(x, cy, x, b.H - 1, combo.c2); }
            }
        }

        void Roll(int x, int y, int toX, int toY, int elem)
        {
            int steps = Mathf.Abs(toX - x) + Mathf.Abs(toY - y);
            if (steps > 0) vfx.Crest(CellPos(x, y), CellPos(toX, toY), Mathf.Max(0, elem), board.CellSize, ComboStep * steps);
        }

        /// <summary>Сокол проносится через доску полосой в три ряда. Два Сокола разлетаются в разные стороны.</summary>
        void Flight(Combo combo, Vector2 at, float u)
        {
            sfx.Play("falcon"); vfx.Shock(at, Color.white, u * 4);
            for (int d = -1; d <= 1; d++)
                for (int way = -1; way <= 1; way += 2)
                {
                    int x = combo.at.x + (combo.dy != 0 ? d : 0), y = combo.at.y + (combo.dx != 0 ? d : 0);
                    if (x < 0 || y < 0 || x >= b.W || y >= b.H) continue;
                    int toX = combo.dx * way > 0 ? b.W - 1 : combo.dx * way < 0 ? 0 : x, toY = combo.dy * way > 0 ? b.H - 1 : combo.dy * way < 0 ? 0 : y;
                    Roll(x, y, toX, toY, way > 0 ? combo.c : combo.c2);
                    if (d == 0) vfx.Shot(at, CellPos(toX, toY), Color.white, 80, 0.4f);
                }
        }

        /// <summary>Когда волна дойдёт до клетки. От креста она бежит вдоль лучей, от взрыва — кругом.</summary>
        static float ComboDelay(Combo combo, int x, int y)
        {
            int dx = Mathf.Abs(x - combo.at.x), dy = Mathf.Abs(y - combo.at.y);
            return ComboStep * (combo.kind == Combo.Cross || combo.kind == Combo.Wide || combo.kind == Combo.Flight ? Mathf.Max(dx, dy) : Mathf.Sqrt(dx * dx + dy * dy));
        }

        /// <summary>Волна накрыла клетку. Стихия вспыхивает через одну: на всей доске разом частиц было бы слишком много.</summary>
        void ComboHit(Combo combo, int x, int y, float delay)
        {
            if ((x + y) % 2 != 0) return;
            int elem = Mathf.Abs(x - combo.at.x) >= Mathf.Abs(y - combo.at.y) ? combo.c : combo.c2;
            vfx.Surge(CellPos(x, y), elem < 0 ? Rune.Star : elem, board.CellSize * 1.25f, SurgeLife, delay);
        }

        /* ---------- Прыжок Белки ---------- */
        /// <summary>Белка выпрыгивает из карточки на первую руну, хватает её и несёт ко второй: видно, что обмен сделала она сама.</summary>
        IEnumerator Leap(Step st)
        {
            var home = vfx.At(heroes[Hero.Charles].face); float size = board.CellSize * 1.5f;
            Vector2 first = CellPos(st.leap[0].x, st.leap[0].y), second = CellPos(st.leap[1].x, st.leap[1].y);
            var token = Token(b.Guest(Hero.Charles).art, home, size);
            Pace.Move(3 * HopTime + 2 * HopRest);
            yield return Hop(token, home, first); Land(st.leap[0], first);
            yield return new WaitForSeconds(HopRest);
            yield return Hop(token, first, second); Land(st.leap[1], second);
            yield return new WaitForSeconds(HopRest);
            vfx.Tween(token, HopTime, t => { token.anchoredPosition = Arc(second, home, t); token.localScale = Vector3.one * (1 - 0.6f * t); }, () => Destroy(token.gameObject));
        }

        /// <summary>Круглый портрет, который двигают поверх боя. Удаляет его тот, кто двигал.</summary>
        RectTransform Token(string art, Vector2 at, float size)
        {
            var face = Portrait(vfx.transform, out var holder); Art.Set(face, "Portraits/" + art, Ui.Circle, Color.white);
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f); holder.sizeDelta = Vector2.one * size; holder.anchoredPosition = at;
            return holder;
        }

        void Land(Cell cell, Vector2 at)
        {
            sfx.Play("swap"); Haptics.Light(); board.Bump(cell.x, cell.y);
            vfx.Shock(at, Gold, board.CellSize * 2); vfx.Burst(at, Rune.Leaf, 8);
        }

        IEnumerator Hop(RectTransform token, Vector2 from, Vector2 to) =>
            Over(HopTime, t => { token.anchoredPosition = Arc(from, to, t); token.localScale = Vector3.one * (1 + 0.25f * Mathf.Sin(t * Mathf.PI)); });

        static Vector2 Arc(Vector2 from, Vector2 to, float t) =>
            Vector2.Lerp(from, to, Ease.InOut(t)) + Vector2.up * (Mathf.Clamp((to - from).magnitude * 0.35f, 90, 260) * 4 * t * (1 - t));
    }
}
