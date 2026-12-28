using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>Щит перед отрядом: пока он держится, карточки героев за голубой стеной; при ударе перед ними встаёт сам щит.</summary>
    sealed class PartyGuard
    {
        const float ShowTime = 0.55f, ShieldSize = 300;
        static readonly Color Wall = new Color(0.5f, 0.78f, 1, 0.16f), Edge = new Color(0.7f, 0.9f, 1, 0.75f);

        readonly RectTransform root; readonly Image wall, edge, shield;
        float seen, big = 1; bool up;

        public PartyGuard(Transform heroRow)
        {
            root = Ui.Rect("Guard", heroRow).Alone(); root.Place(0, 0, 1, 1); root.offsetMin = new Vector2(-6, -4);
            root.offsetMax = new Vector2(6, 14);
            wall = Ui.Img("Wall", root, Color.clear, Ui.Rounded); wall.rectTransform.Place(0, 0, 1, 1);
            edge = Ui.Img("Edge", root, Color.clear, Ui.Outline); edge.rectTransform.Place(0, 0, 1, 1);
            shield = Ui.Kit("Shield", root, "shield"); shield.preserveAspect = true; Square(shield.rectTransform, 0.5f, 0.55f, ShieldSize);
            shield.color = Color.clear;
            root.gameObject.SetActive(false);
        }

        /// <param name="points">Сколько урона щит ещё примет.</param>
        public void Set(int points)
        {
            if (points > 0 == up) return;
            up = points > 0; if (up) Block();
        }

        /// <summary>Щит поднялся или принял удар: он крупно встаёт перед отрядом.</summary>
        public void Block() { big = 0; root.gameObject.SetActive(true); }

        public void Tick(float dt, float now)
        {
            if (!root.gameObject.activeSelf) return;
            seen = Mathf.MoveTowards(seen, up ? 1 : 0, dt * 3); big = Mathf.Min(1, big + dt / ShowTime);
            if (seen <= 0 && big >= 1) { root.gameObject.SetActive(false); return; }
            float hit = 1 - big;
            wall.color = Vfx.Fade(Wall, seen + 2 * hit);
            edge.color = Vfx.Fade(Edge, seen * (0.7f + 0.2f * Mathf.Sin(now * 2.4f)) + hit * 0.4f);
            shield.color = new Color(1, 1, 1, Mathf.Clamp01(hit * 2.2f));
            shield.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(0.55f, 1, Ease.Back(Mathf.Min(1, big * 3)));
        }
    }
}
