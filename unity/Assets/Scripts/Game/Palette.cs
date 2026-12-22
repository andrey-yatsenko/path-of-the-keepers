using UnityEngine;

namespace Keepers.Game
{
    /// <summary>Цвета интерфейса в одном месте: экран боя, окна и ряды берут их отсюда.</summary>
    static class Palette
    {
        public static readonly Color Gold = new Color(0.89f, 0.7f, 0.23f), Cream = new Color(0.95f, 0.92f, 0.84f), Soft = new Color(0.85f, 0.83f, 0.74f);
        public static readonly Color PanelColor = new Color(0.085f, 0.165f, 0.125f, 0.93f), Line = new Color(0.24f, 0.36f, 0.29f);
        public static readonly Color Pit = new Color(0.02f, 0.045f, 0.035f), Ink = new Color(0.23f, 0.14f, 0.06f);
    }
}
