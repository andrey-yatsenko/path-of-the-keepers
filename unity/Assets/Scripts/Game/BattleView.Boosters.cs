using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Keepers.Core;
using UnityEngine;
using static Keepers.Game.Palette;

namespace Keepers.Game
{
    /// <summary>Бустеры: прицел и то, как предмет действует на доске, пока правила не показали итог.</summary>
    public sealed partial class BattleView
    {
        string aiming; Cell? aim; // бустер, который наводят, и клетка под пальцем

        public bool Aiming => aiming != null;

        void UseBooster(string id)
        {
            if (busy || b.status != "play") return;
            Deselect();
            if (Aiming) { bool same = aiming == id; StopAiming(); if (same) { ClearNotes(); return; } }
            if (run.Boost(id) <= 0) { sfx.Play("click"); BuyBoosters(); return; }
            if (!b.CanBoost(id)) return;
            if (!meta.seen.Contains(BoostSeen(id))) { sfx.Play("click"); BoostInfo(id); return; }
            if (Battle.Booster(id).aim != null) { aiming = id; sfx.Play("click"); Say(Loc.T("ui.aim." + id)); Hud(); return; }
            Clean(); var before = b.charge.ToArray();
            var r = b.UseBooster(id); if (r == null) return;
            meta.Add("boosters"); PlayTurn(Boost(id, r, Enumerable.Range(0, before.Length).Where(i => b.charge[i] > before[i]).DefaultIfEmpty(-1).First()));
        }

        void StopAiming() { aiming = null; OnAimOut(); Buttons(); }

        /// <summary>Палец на доске: рамка показывает, что заденет бустер.</summary>
        public void OnAim(int x, int y)
        {
            if (busy || !Aiming) return;
            var c = new Cell(x, y); if (aim is Cell old && old.Equals(c)) return;
            aim = c; board.Aim(c, Battle.Booster(aiming).aim ?? 0); Haptics.Light();
        }

        /// <summary>Палец ушёл с доски: отпустить здесь значит передумать.</summary>
        public void OnAimOut() { aim = null; board.Aim(null, 0); }

        /// <summary>Палец отпустили: бустер срабатывает там, где была рамка.</summary>
        public void OnAimEnd()
        {
            if (busy || !(aim is Cell c)) return;
            string id = aiming; var cells = b.AimCells(id, c); OnAimOut();
            if (cells.Count == 0) { sfx.Play("bad"); if (b.Inside(c.x, c.y)) board.Bump(c.x, c.y); Say(Loc.T("ui.aim." + id + ".miss")); return; }
            Clean(); var r = b.UseBooster(id, c); StopAiming(); if (r == null) return;
            ClearNotes(); meta.Add("boosters"); PlayTurn(Strike(id, c, cells, r));
        }

        IEnumerator Strike(string id, Cell c, List<Cell> cells, ActionResult r)
        {
            busy = true; Hud();
            if (id == "hammer") yield return HammerBlow(c, r.steps.Count > 0 && r.steps[0].cracked.Any(k => k.kind == Kind.Ice) ? Elem.Frost : Rune.Stone); else yield return Burn(c, cells);
            yield return PlayResult(r, null, false);
        }

        /// <param name="hero">Кого зарядило знамя; −1 — никого.</param>
        IEnumerator Boost(string id, ActionResult r, int hero)
        {
            busy = true; Buttons();
            switch (id)
            {
                case "banner": yield return RaiseBanner(hero); break;
                case "elixir": yield return PourElixir(); break;
                case "staff": yield return SpinStaff(); break;
            }
            yield return PlayResult(r, null, false);
        }

        Vector2 ButtonPos(string id) => vfx.At(boostRow.Boosts[id].button);
        Vector2 BoardCenter => vfx.At(boardFrame);

        /* ----- Молот: взлетает с кнопки, замахивается и бьёт по клетке ----- */
        /// <param name="debris">Что летит из-под бойка: лёд или камень.</param>
        IEnumerator HammerBlow(Cell c, int debris)
        {
            const float Size = 3.4f, Raised = -48, Hit = 74, FaceX = 0.27f, FaceY = 0.7f; // где у молота боёк: доли картинки от конца рукояти
            float u = board.CellSize, size = u * Size, side = c.x >= b.W / 2 ? -1 : 1; var at = CellPos(c.x, c.y);
            // Конец рукояти стоит так, чтобы в конце замаха боёк пришёл точно в клетку. У правого края молот бьёт слева.
            var grip = at - (Vector2)(Quaternion.Euler(0, 0, Hit * side) * new Vector2(-FaceX * side, FaceY)) * size;
            var from = ButtonPos("hammer"); var hammer = vfx.Prop("Fx/prop_hammer", from, size, new Vector2(0.5f, 0.03f)); hammer.localScale = new Vector3(side, 1, 1) * 0.3f;
            sfx.Play("whoosh", 0.8f);
            yield return Over(0.26f, t => { float e = Ease.Out(t); hammer.anchoredPosition = Vector2.Lerp(from, grip, e); hammer.localScale = new Vector3(side, 1, 1) * Mathf.Lerp(0.3f, 1, e); hammer.localRotation = Quaternion.Euler(0, 0, side * Raised * 0.8f * e); });
            yield return Over(0.12f, t => hammer.localRotation = Quaternion.Euler(0, 0, side * Mathf.Lerp(Raised * 0.8f, Raised, Ease.Out(t))));
            sfx.Play("smash"); // звук начинается со свиста замаха
            yield return Over(0.09f, t => hammer.localRotation = Quaternion.Euler(0, 0, side * Mathf.Lerp(Raised, Hit, t * t)));

            Haptics.Heavy(); vfx.HitStop(0.08f); vfx.Shake(boardFrame, 22, 0.32f); vfx.Punch(boardFrame, 0.035f);
            vfx.Decal("Fx/cracks", at, u * 2.4f, 0.9f); vfx.Shock(at, new Color(1, 0.93f, 0.75f), u * 2.8f); vfx.Burst(at, debris, 24, 1.6f); vfx.Burst(at, Rune.Star, 14, 1.1f); vfx.Dust(at, new Color(0.6f, 0.53f, 0.45f, 0.45f), u * 1.8f, 4);
            vfx.Tween(hammer, 0.34f, t => { hammer.localRotation = Quaternion.Euler(0, 0, side * (Hit - 26 * Mathf.Sin(t * Mathf.PI * 0.6f))); vfx.SetAlpha(hammer, 1 - Ease.In(t)); }, () => Destroy(hammer.gameObject), 0.06f);
            vfx.After(0.12f, Haptics.Light);
            yield return new WaitForSeconds(0.1f);
        }

        /* ----- Факел: летит к точке, огонь расходится от неё по квадрату ----- */
        IEnumerator Burn(Cell c, List<Cell> cells)
        {
            const float Spread = 0.09f, Life = 1f, Bite = 0.55f; // через сколько огонь перейдёт на соседа, сколько горит и когда съест руну
            float u = board.CellSize, size = u * 2.5f; var at = CellPos(c.x, c.y); var from = ButtonPos("torch");
            var torch = vfx.Prop("Fx/prop_torch", from, size, new Vector2(0.5f, 0.75f)); sfx.Play("whoosh", 1.2f); // держим за пламя: оно и придёт в клетку
            float ember = 0;
            yield return Over(0.34f, t =>
            {
                torch.anchoredPosition = Vector2.Lerp(from, at, Ease.InOut(t)) + Vector2.up * (u * 1.2f * Mathf.Sin(t * Mathf.PI)); torch.localRotation = Quaternion.Euler(0, 0, -35 * t); torch.localScale = Vector3.one * Mathf.Lerp(0.4f, 1, Ease.Out(t));
                if ((ember += Time.deltaTime) > 0.03f) { ember = 0; vfx.Torch(torch.anchoredPosition, u * 0.7f); }
            });
            sfx.Play("ignite"); sfx.Play("fire"); Haptics.Medium(); vfx.Shake(boardFrame, 7, 0.5f); vfx.Puff(at, new Color(1, 0.6f, 0.2f), u * 5, 0.6f);
            vfx.Tween(torch, 0.3f, t => vfx.SetAlpha(torch, 1 - t), () => Destroy(torch.gameObject));
            float last = 0;
            foreach (var k in cells)
            {
                float wait = Vector2.Distance(new Vector2(k.x, k.y), new Vector2(c.x, c.y)) * Spread; last = Mathf.Max(last, wait);
                vfx.Flame(CellPos(k.x, k.y), u * 1.25f, Life, wait);
            }
            for (int i = 1; i <= 4; i++) vfx.After(i * 0.11f, Haptics.Light); // огонь потрескивает в руке
            yield return new WaitForSeconds(last + Bite);
        }

        /* ----- Знамя: падает с неба к герою и заряжает его ----- */
        IEnumerator RaiseBanner(int hero)
        {
            float size = board.CellSize * 2.6f; var at = hero >= 0 ? vfx.At(heroes[hero].face) : BoardCenter; var from = ButtonPos("banner"); var top = at + Vector2.up * size * 1.1f;
            var flag = vfx.Prop("Fx/prop_banner", from, size, new Vector2(0.5f, 0.02f)); sfx.Play("whoosh");
            yield return Over(0.28f, t => { flag.anchoredPosition = Vector2.Lerp(from, top, Ease.Out(t)); flag.localScale = Vector3.one * Mathf.Lerp(0.3f, 1, Ease.Out(t)); flag.localRotation = Quaternion.Euler(0, 0, 14 * Mathf.Sin(t * Mathf.PI)); });
            yield return Over(0.11f, t => flag.anchoredPosition = Vector2.Lerp(top, at, t * t));
            sfx.Play("horn"); Haptics.Heavy(); vfx.Shake(heroRow.Root, 14); vfx.Shock(at, Gold, 460); vfx.Burst(at, Rune.Star, 20, 1.6f);
            if (hero >= 0) { heroes[hero].Pulse(); vfx.Gather(at, Elem.Bright(hero), 14, 240); }
            vfx.Tween(flag, 0.75f, t => { flag.localRotation = Quaternion.Euler(0, 0, 7 * Mathf.Sin(t * 14) * (1 - t)); vfx.SetAlpha(flag, Mathf.Min(1, (1 - t) * 3)); }, () => Destroy(flag.gameObject));
            yield return new WaitForSeconds(0.45f);
        }

        /* ----- Эликсир: колба опрокидывается над счётчиком ходов ----- */
        IEnumerator PourElixir()
        {
            float size = board.CellSize * 1.7f; var goal = vfx.At(movesText); var from = ButtonPos("elixir"); var over = goal + new Vector2(-size * 0.55f, -size * 0.75f); // счётчик у самого верха экрана: колба ниже, брызги летят вверх
            var flask = vfx.Prop("Fx/prop_elixir", from, size, new Vector2(0.5f, 0.5f)); sfx.Play("whoosh", 1.1f);
            yield return Over(0.42f, t => { flask.anchoredPosition = Vector2.Lerp(from, over, Ease.InOut(t)); flask.localScale = Vector3.one * Mathf.Lerp(0.4f, 1, Ease.Out(t)); flask.localRotation = Quaternion.Euler(0, 0, 20 * Mathf.Sin(t * Mathf.PI * 2)); });
            sfx.Play("potion"); Haptics.Medium();
            for (int i = 0; i < 6; i++) vfx.Shot(over + Vector2.up * size * 0.4f, goal, Elem.Bright(Rune.Water), 34, 0.26f, () => { vfx.Burst(goal, Rune.Water, 4, 0.7f); Haptics.Light(); }, i * 0.07f, false);
            yield return Over(0.55f, t => flask.localRotation = Quaternion.Euler(0, 0, -38 * Mathf.Sin(Mathf.Min(1, t * 1.6f) * Mathf.PI / 2)));
            vfx.Shock(goal, Elem.Bright(Rune.Water), 260); vfx.Punch(movesText.rectTransform, 0.5f, 0.35f);
            vfx.Tween(flask, 0.25f, t => vfx.SetAlpha(flask, 1 - t), () => Destroy(flask.gameObject));
        }

        /* ----- Посох: раскручивает ветер над доской ----- */
        IEnumerator SpinStaff()
        {
            float size = board.CellSize * 3.2f; var from = ButtonPos("staff"); var at = BoardCenter; float puff = 0;
            var staff = vfx.Prop("Fx/prop_staff", from, size, new Vector2(0.5f, 0.5f)); sfx.Play("gust"); Haptics.Medium();
            yield return Over(0.26f, t => { staff.anchoredPosition = Vector2.Lerp(from, at, Ease.Out(t)); staff.localScale = Vector3.one * Mathf.Lerp(0.35f, 1, Ease.Out(t)); });
            yield return Over(0.6f, t =>
            {
                staff.localRotation = Quaternion.Euler(0, 0, -900 * t * t); board.Whirl(t);
                if ((puff += Time.deltaTime) > 0.022f) { puff = 0; vfx.Gust(at, board.CellSize * Random.Range(1f, 3.8f)); }
                vfx.SetAlpha(staff, Mathf.Min(1, (1 - t) * 4));
            });
            Destroy(staff.gameObject); board.Whirl(0); Haptics.Medium(); vfx.Shock(at, new Color(0.8f, 0.95f, 1), 900);
        }

        /// <summary>Покадровое движение внутри хода.</summary>
        static IEnumerator Over(float dur, System.Action<float> f)
        {
            for (float t = 0; t < dur; t += Time.deltaTime) { f(t / dur); yield return null; }
            f(1);
        }
    }
}
