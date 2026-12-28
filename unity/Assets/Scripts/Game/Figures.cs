using UnityEngine;

namespace Keepers.Game
{
    /// <summary>Фигуры для сцены боя (Tools~/art/cut_figures.py): враг справа, герои слева.</summary>
    static class Figures
    {
        static Shader living;

        /// <summary>Шкура, которая дышит. У каждой фигуры своя: белая вспышка у всех в разное время. Удаляет её тот, кто просил.</summary>
        public static Material Skin()
        {
            if (living == null) living = Resources.Load<Shader>("Art/Fx/Figure");
            return new Material(living);
        }

        /// <param name="mood">"" — спокоен, "_rage" — злой, "_hurt" — больно.</param>
        public static string Foe(string art, string mood) => "Foes/" + art + mood;

        public static string Hero(string art) => "Heroes/" + art;
    }
}
