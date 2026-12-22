using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>
    /// Картины глав на карте пути. Картинка главы загружается, когда до неё остаётся меньше экрана, и отпускается, когда она далеко:
    /// на экране видно одну-две главы, а в игре их восемь.
    /// </summary>
    sealed class MapZones
    {
        sealed class Zone { public Image image; public string art; public Color tint; public float bottom, top; public bool shown; }

        static readonly Color Empty = new Color(0.12f, 0.24f, 0.16f);

        readonly List<Zone> zones = new List<Zone>();
        readonly RectTransform body; readonly float screen;

        /// <param name="screen">Высота экрана в единицах холста.</param>
        public MapZones(RectTransform body, float screen) { this.body = body; this.screen = screen; }

        public void Add(Image image, string chapter, Color tint, float bottom, float height)
        {
            image.color = Empty * tint;
            zones.Add(new Zone { image = image, art = "Bg/map_" + chapter, tint = tint, bottom = bottom, top = bottom + height });
        }

        /// <summary>Каждый кадр, пока открыта карта.</summary>
        public void Tick()
        {
            float low = -body.anchoredPosition.y, high = low + screen;
            foreach (var z in zones)
            {
                float far = Mathf.Max(z.bottom - high, low - z.top); // отрицательное — глава на экране
                if (!z.shown && far < screen) Show(z);
                else if (z.shown && far > screen * 2) Hide(z);
            }
        }

        static void Show(Zone z)
        {
            z.shown = true;
            Art.Set(z.image, z.art, null, Empty);
            z.image.color *= z.tint;
        }

        static void Hide(Zone z)
        {
            z.shown = false; z.image.sprite = null; z.image.color = Empty * z.tint;
            Art.Forget(z.art);
        }
    }
}
