using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Спрайты из Resources/Art. Если картинки нет, вызывающий код рисует заготовку.</summary>
    public static class Art
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>Картинки UI-кита вместо первых заготовок: код по-прежнему просит по старому имени.</summary>
        static readonly Dictionary<string, string> KitName = new Dictionary<string, string>
        {
            { "Gems/gem0", "Runes/rune_leaf" }, { "Gems/gem1", "Runes/rune_stone" }, { "Gems/gem2", "Runes/rune_flame" }, { "Gems/gem3", "Runes/rune_water" }, { "Gems/gem4", "Runes/rune_star" },
            { "Specials/row", "Specials/arrow_row" }, { "Specials/col", "Specials/arrow_col" }, { "Specials/bomb", "Specials/seal" }, { "Specials/falcon", "Specials/falcon" }, { "Specials/star", "Specials/star" },
            { "Obj/ice1", "Obj/ice1" }, { "Obj/ice2", "Obj/ice2" }, { "Obj/shadow", "Obj/shadow" }, { "Obj/web", "Obj/web" }, { "Obj/rock", "Obj/rock2" }, { "Obj/rock1", "Obj/rock1" }, { "Obj/pot", "Obj/pot" }, { "Obj/pot1", "Obj/pot_cracked" },
            { "Obj/heart", "Obj/heart" }, { "Obj/heart1", "Obj/heart_crack3" }, { "Obj/heart2", "Obj/heart_crack1" }, { "Obj/bone", "Obj/bone" }, { "Obj/fly", "Obj/fly" }, { "Obj/root", "Obj/roots" }, { "Obj/mine", "Obj/mine" },
            { "Obj/fog", "Obj/fog" }, { "Obj/dark", "Obj/dark" }, { "Obj/ghost", "Obj/ghost" }, { "Obj/rubble", "Obj/rubble" }, { "Obj/cinder", "Obj/cinder" }, { "Obj/ash", "Obj/ash" },
            { "Icons/copper", "Currency/copper" }, { "Icons/gold", "Currency/gold" }, { "Icons/life", "Currency/life" }, { "Icons/life_empty", "Currency/life_empty" },
            { "Icons/torch", "Icons/torch" }, { "Icons/banner", "Icons/banner" }, { "Icons/elixir", "Icons/elixir" }, { "Icons/hammer", "Icons/hammer" }, { "Icons/staff", "Icons/wind_staff" }, { "Icons/breath", "Icons/breath" }, { "Icons/moves5", "Icons/moves5" },
            { "Icons/star_on", "star_on" }, { "Icons/star_off", "star_off" },
        };

        /// <summary>Значки Даров, Убежища и достижений: номер файла Kit/Badges.</summary>
        static readonly Dictionary<string, int> Badges = new Dictionary<string, int>
        {
            { "forge", 43 }, { "eye", 46 }, { "shoulder", 49 }, { "blood", 52 }, { "hands", 54 }, { "songs", 55 }, { "bond", 57 }, { "aim", 60 }, { "skin", 88 }, { "dust", 61 },
            { "up:hp", 64 }, { "up:train", 67 }, { "up:moves", 70 }, { "up:pack", 85 }, { "up:lib", 105 },
        };
        public static string Badge(string id) => Badges.TryGetValue(id, out int n) ? $"Kit/Badges/badge_{n:000}" : "Icons/boon";

        public static Sprite Get(string path)
        {
            if (cache.TryGetValue(path, out var s) && s != null) return s;
            // Герои — картины с фоном в Heroes, враги и спутники — в Portraits.
            if (path.StartsWith("Portraits/")) s = Resources.Load<Sprite>("Art/Heroes/" + path.Substring(10));
            else if (KitName.TryGetValue(path, out var kit)) s = Resources.Load<Sprite>("Art/Kit/" + kit);
            if (s == null) s = Resources.Load<Sprite>("Art/" + path);
            if (s != null) cache[path] = s;
            return s;
        }

        /// <summary>Картинка больше не нужна. Память освободит ближайшая уборка (Sweep).</summary>
        public static void Forget(string path) => cache.Remove(path);

        /// <summary>Выгружает забытые картинки. Уборка занимает кадр-другой, поэтому её зовём только при смене главы.</summary>
        public static void Sweep() => Resources.UnloadUnusedAssets();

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
        /// <summary>Название цвета руны на текущем языке.</summary>
        /// <summary>Светлый оттенок цвета руны для разметки текста: &lt;color=#...&gt;.</summary>
        public static string Hex(int c) => ColorUtility.ToHtmlStringRGB(Color.Lerp(Main(c), Color.white, 0.25f));

        public static string Name(int c) => (string)Keepers.Core.Db.D.Raw["colors"][c]["name"];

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
        /// <summary>Густой оттенок стихии: им красят светящиеся клочья, светлый в них выгорает до белого.</summary>
        public static Color Deep(int c) => Ui.Hex(Cols[Ix(c)][1]);
        public static Color Main(int c) => c >= 0 && c < Mains.Length ? Ui.Hex(Mains[c]) : Ui.Hex("#73665a");
        public static Color Bright(int c) => Ui.Hex(Cols[Ix(c)][0]);
        public static Color Any(int c) => Ui.Hex(Cols[Ix(c)][Random.Range(0, 3)]);
    }
}
