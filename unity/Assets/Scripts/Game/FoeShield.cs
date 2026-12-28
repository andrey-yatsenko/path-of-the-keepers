using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>Щит врага на уровнях с целью: купол вокруг врага и щиток с предметом цели. Трескается, пока цель тает, и разбивается в конце.</summary>
    sealed class FoeShield
    {
        /// <summary>Доля оставшейся цели, при которой появляется очередная трещина.</summary>
        static readonly float[] CrackAt = { 0.75f, 0.5f, 0.25f };
        static readonly Color Dome = new Color(0.55f, 0.82f, 1, 0.26f), CrackInk = new Color(0.12f, 0.2f, 0.3f, 0.9f);
        const float PlateW = 150, PlateH = 180, IconSize = 84;

        readonly RectTransform root, plate; readonly Image dome, icon; readonly Image[] cracks = new Image[CrackAt.Length];
        float flash;

        public bool Up => root.gameObject.activeSelf;
        /// <summary>Куда летят осколки цели.</summary>
        public Component Target => plate;

        public FoeShield(RectTransform body)
        {
            root = Ui.Rect("Shield", body); root.Place(0, 0, 1, 1);
            dome = Ui.Img("Dome", root, Dome, Ui.Circle); dome.rectTransform.Place(-0.06f, -0.06f, 1.06f, 1.06f);
            var im = Ui.Kit("Plate", root, "shield"); plate = im.rectTransform;
            plate.anchorMin = plate.anchorMax = new Vector2(0.02f, 0.56f); plate.sizeDelta = new Vector2(PlateW, PlateH);
            icon = Ui.Img("Goal", plate, Color.white); icon.preserveAspect = true; Square(icon.rectTransform, 0.5f, 0.54f, IconSize);
            for (int k = 0; k < cracks.Length; k++)
            {
                cracks[k] = Ui.Img("Crack" + k, plate, CrackInk, Ui.Claw); var r = cracks[k].rectTransform;
                Square(r, 0.36f + 0.16f * k, 0.66f - 0.14f * k, PlateW * 0.95f); r.localRotation = Quaternion.Euler(0, 0, 65 - 55 * k);
            }
        }

        public void Show(Level L)
        {
            root.gameObject.SetActive(L.goal != null); if (L.goal == null) return;
            flash = 0; Art.Set(icon, GoalIcon(L), Ui.Circle, Gold); Wear(1);
        }

        /// <summary>share — сколько цели осталось, от 1 до 0.</summary>
        public void Wear(float share) { for (int k = 0; k < cracks.Length; k++) cracks[k].enabled = share <= CrackAt[k]; }

        public void Flash() => flash = 1;

        public void Break() => root.gameObject.SetActive(false);

        public void Tick(float dt, float now)
        {
            if (!Up) return;
            flash = Mathf.MoveTowards(flash, 0, dt * 4);
            var c = Dome; c.a += 0.05f * Mathf.Sin(now * 2.2f) + 0.4f * flash; dome.color = c;
            plate.localScale = Vector3.one * (1 + 0.2f * flash);
        }

        static string GoalIcon(Level L)
        {
            switch (L.goal)
            {
                case Goal.Ice: return "Obj/ice1";
                case Goal.Shadow: return "Obj/shadow";
                case Goal.Ghosts: return "Obj/ghost";
                case Goal.Collect: return "Gems/gem" + L.collect;
                default: return "Obj/rock";
            }
        }
    }
}
