using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Мелкие помощники для UI, собранного из кода (без префабов, чтобы сцена жила в git как текст).</summary>
    public static class Ui
    {
        static Font font;
        static Sprite circle, rounded;

        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        /// <summary>Круг с мягким краем — заготовка для рун, пока нет нарисованного арта.</summary>
        public static Sprite Circle => circle != null ? circle : (circle = MakeSprite(64, (x, y, s) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f));
            return Mathf.Clamp01(s / 2f - 1 - d);
        }));

        /// <summary>Скруглённый прямоугольник для панелей и кнопок (9-slice).</summary>
        public static Sprite Rounded => rounded != null ? rounded : (rounded = MakeSprite(32, (x, y, s) =>
        {
            float r = 10, cx = Mathf.Clamp(x + 0.5f, r, s - r), cy = Mathf.Clamp(y + 0.5f, r, s - r);
            return Mathf.Clamp01(r - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) + 0.5f);
        }, new Vector4(12, 12, 12, 12)));

        static Sprite MakeSprite(int s, System.Func<int, int, int, float> alpha, Vector4 border = default)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) px[y * s + x] = new Color(1, 1, 1, alpha(x, y, s));
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Привязка к доле родителя: (x0,y0)–(x1,y1) от 0 до 1, низ-лево = 0.</summary>
        public static RectTransform Place(this RectTransform r, float x0, float y0, float x1, float y1)
        {
            r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1);
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        public static Image Img(string name, Transform parent, Color c, Sprite s = null)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.color = c; img.sprite = s;
            if (s == rounded && s != null) img.type = Image.Type.Sliced;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>();
            t.font = Font; t.fontSize = size; t.color = c; t.alignment = a; t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = size;
            return t;
        }

        public static Button Btn(string name, Transform parent, string text, Color bg, System.Action onClick, int size = 34)
        {
            var img = Img(name, parent, bg, Rounded);
            img.type = Image.Type.Sliced;
            var b = img.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => onClick());
            var l = Label("Text", img.transform, text, size, Color.white);
            l.rectTransform.Place(0.04f, 0.04f, 0.96f, 0.96f);
            return b;
        }
    }
}
