using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Спрайты из Resources/Art. Если картинки нет, вызывающий код рисует заготовку.</summary>
    public static class Art
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string path)
        {
            if (cache.TryGetValue(path, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("Art/" + path);
            if (s != null) cache[path] = s;
            return s;
        }

        /// <summary>Ставит спрайт; если его нет — заготовку нужного цвета. Возвращает true, если арт нашёлся.</summary>
        public static bool Set(Image img, string path, Sprite fallback, Color fallbackColor)
        {
            var s = Get(path);
            img.sprite = s != null ? s : fallback;
            img.color = s != null ? Color.white : fallbackColor;
            return s != null;
        }

        public static bool Gem(Image img, int c) => Set(img, "Gems/gem" + c, Ui.Circle, Elem.Main(c));
    }

    /// <summary>Цвета и частицы стихий (как ELEM в прототипе).</summary>
    public static class Elem
    {
        static readonly string[][] Cols =
        {
            new[] { "#7fd86a", "#3f8f36", "#b6ea8a" },
            new[] { "#a3a9b1", "#6e737b", "#cfd3d8" },
            new[] { "#ffe17a", "#ff9a3a", "#ff5a2a" },
            new[] { "#9fdcff", "#3f9be0", "#e0f5ff" },
            new[] { "#fff6c0", "#ffd35a", "#ffffff" },
            new[] { "#e6f7ff", "#bfe6ff", "#ffffff" }, // 5 — иней
            new[] { "#b07ae0", "#5a2a7a", "#d58aff" }, // 6 — Тень
        };
        static readonly string[] Mains = { "#4f9a46", "#7d838d", "#d9502e", "#2f7fc9", "#d6a52c" };

        public const int Frost = 5, Shade = 6;
        static int Ix(int c) => c >= 0 && c < Cols.Length ? c : 1;
        public static Color Main(int c) => c >= 0 && c < Mains.Length ? Ui.Hex(Mains[c]) : Ui.Hex("#73665a");
        public static Color Bright(int c) => Ui.Hex(Cols[Ix(c)][0]);
        public static Color Any(int c) => Ui.Hex(Cols[Ix(c)][Random.Range(0, 3)]);

        public static Sprite Shape(int c)
        {
            switch (c)
            {
                case 0: return Ui.Leaf;
                case 2: return Ui.Glow;
                case 3: return Ui.Circle;
                case 4: case 6: return Ui.Spark;
                default: return Ui.Shard;
            }
        }
    }
}
