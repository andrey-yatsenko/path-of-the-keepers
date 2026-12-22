using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Мелкие помощники для UI, собранного из кода (без префабов, чтобы сцена жила в git как текст).</summary>
    public static class Ui
    {
        static Font font, bold;
        static readonly System.Collections.Generic.Dictionary<string, Sprite> made = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>Шрифт лежит в проекте: встроенный берёт кириллицу из системы, а в браузере её нет. Собран из Alegreya (Tools~/fonts). Чего в нём нет, берётся из LiberationSans, это указано в настройках импорта.</summary>
        public static Font Font => font != null ? font : (font = Resources.Load<Font>("Fonts/Keepers-Regular"));

        /// <summary>Настоящий жирный начертанием, а не утолщённый движком обычный.</summary>
        public static Font BoldFont => bold != null ? bold : (bold = Resources.Load<Font>("Fonts/Keepers-Bold"));

        /// <summary>Жирная надпись: шрифт Keepers-Bold, стиль обычный, чтобы движок не утолщал его ещё раз.</summary>
        public static Text Bold(this Text t) { t.font = BoldFont; t.fontStyle = FontStyle.Normal; return t; }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        /* ---------- Фигуры, нарисованные кодом: белые, цвет задаёт Image.color ---------- */
        static Sprite Once(string key, int size, System.Func<float, float, float> alpha, float border = 0)
        {
            if (made.TryGetValue(key, out var s) && s != null) return s;
            return made[key] = MakeSprite(size, (x, y, n) => alpha((x + 0.5f) / n * 2 - 1, (y + 0.5f) / n * 2 - 1), Vector4.one * border);
        }

        static float Edge(float d, float px) => Mathf.Clamp01(d * px); // d — расстояние внутрь фигуры, px — пикселей на единицу

        public static Sprite Circle => Once("circle", 128, (x, y) => Edge(0.97f - Mathf.Sqrt(x * x + y * y), 64));
        public static Sprite Glow => Once("glow", 128, (x, y) => { float k = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y)); return k * k; });
        public static Sprite Ring => Once("ring", 256, (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return Mathf.Min(Edge(0.98f - r, 128), Edge(r - 0.84f, 128)); });
        public static Sprite Shock => Once("shock", 128, (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return Mathf.Clamp01(1 - Mathf.Abs(r - 0.8f) / 0.18f); });
        public static Sprite Leaf => Once("leaf", 64, (x, y) => Edge(0.42f * (1 - y * y) - Mathf.Abs(x), 32));
        public static Sprite Shard => Once("shard", 64, (x, y) => Edge(Mathf.Min(0.85f - Mathf.Abs(x) * 1.3f - Mathf.Abs(y + x * 0.35f), 0.6f), 32));
        public static Sprite Spark => Once("spark", 64, (x, y) => Mathf.Clamp01((0.16f - Mathf.Abs(x * y)) * 9 - (x * x + y * y) * 1.45f));
        public static Sprite Star => Once("star", 128, (x, y) =>
        {
            float a = Mathf.Repeat(Mathf.Atan2(x, y) / (2 * Mathf.PI) * 5 + 0.5f, 1) - 0.5f, r = Mathf.Sqrt(x * x + y * y);
            return Edge(Mathf.Lerp(0.96f, 0.44f, Mathf.Abs(a) * 2) - r, 40);
        });
        /// <summary>Шестерёнка настроек.</summary>
        public static Sprite Gear => Once("gear", 128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y), tooth = Mathf.Clamp01(Mathf.Cos(Mathf.Atan2(y, x) * 8) * 2.5f + 0.5f);
            return Mathf.Min(Edge(Mathf.Lerp(0.68f, 0.94f, tooth) - r, 40), Edge(r - 0.32f, 40));
        });
        /// <summary>Луч: ярче к середине по высоте, мягкие концы.</summary>
        public static Sprite Beam => Once("beam", 128, (x, y) => Mathf.Pow(1 - Mathf.Abs(y), 2) * Mathf.Clamp01((1 - Mathf.Abs(x)) * 8));
        /// <summary>Затемнение (или покраснение) краёв экрана.</summary>
        public static Sprite Vignette => Once("vignette", 128, (x, y) => Mathf.Clamp01(Mathf.Pow(Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)), 5) * 0.7f + (x * x + y * y) * 0.15f));
        /// <summary>След когтя: тонкий, с острыми концами.</summary>
        public static Sprite Claw => Once("claw", 128, (x, y) => Edge(0.13f * (1 - x * x) - Mathf.Abs(y - 0.18f * (1 - x * x)), 64));
        public static Sprite FadeUp => Once("fadeup", 64, (x, y) => (1 - y) / 2);

        static float RoundBox(float x, float y, float r) // на квадрате 96 px, радиус в px
        {
            float dx = Mathf.Max(Mathf.Abs(x) * 48 - (48 - r), 0), dy = Mathf.Max(Mathf.Abs(y) * 48 - (48 - r), 0);
            return r - Mathf.Sqrt(dx * dx + dy * dy);
        }
        /// <summary>Скруглённый прямоугольник для панелей и кнопок (9-slice).</summary>
        public static Sprite Rounded => Once("rounded", 96, (x, y) => Mathf.Clamp01(RoundBox(x, y, 26)), 30);
        /// <summary>Рамка той же формы.</summary>
        public static Sprite Outline => Once("outline", 96, (x, y) => { float d = RoundBox(x, y, 26); return Mathf.Min(Mathf.Clamp01(d), Mathf.Clamp01(4 - d)); }, 30);

        /// <summary>Гладкая доска: середина деревянной кнопки из UI-кита, без рамки и заклёпок.</summary>
        public static Sprite Plank
        {
            get
            {
                if (made.TryGetValue("plank", out var s) && s != null) return s;
                var b = Art.Get("Kit/btn_wood"); if (b == null) return null; var r = b.rect;
                return made["plank"] = Sprite.Create(b.texture, new Rect(r.x + r.width * 0.16f, r.y + r.height * 0.24f, r.width * 0.68f, r.height * 0.52f), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            }
        }

        static Sprite MakeSprite(int s, System.Func<int, int, int, float> alpha, Vector4 border = default)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.hideFlags = HideFlags.HideAndDontSave;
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

        /// <summary>
        /// Свой холст внутри общего. Когда на холсте что-то шевельнулось, Unity заново собирает его весь,
        /// поэтому то, что движется каждый кадр, живёт отдельно от неподвижного. Порядок рисования не меняется.
        /// </summary>
        /// <param name="touch">Внутри есть что нажимать.</param>
        public static T Alone<T>(this T c, bool touch = false) where T : Component
        {
            c.gameObject.AddComponent<Canvas>();
            if (touch) c.gameObject.AddComponent<GraphicRaycaster>();
            return c;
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
            img.raycastTarget = false;
            if (s != null && s.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Деталь из UI-кита (Art/Kit). Кнопки и панели тянутся по 9-slice; h — высота на экране, чтобы рамка была в масштабе.</summary>
        public static Image Kit(string name, Transform parent, string kit, float h = 0)
        {
            var img = Img(name, parent, Color.white, Art.Get("Kit/" + kit)); if (img.sprite == null) { img.sprite = Rounded; img.type = Image.Type.Sliced; img.color = new Color(0.25f, 0.17f, 0.1f); return img; }
            if (h > 0 && img.type == Image.Type.Sliced) img.pixelsPerUnitMultiplier = img.sprite.rect.height / h;
            return img;
        }

        /// <summary>Крупный шрифт: на iPhone не мельче ~15 pt (40 единиц при ширине 1080), заголовки как были.</summary>
        public static int Big(int size) => size >= 60 ? size : Mathf.Max(40, Mathf.RoundToInt(size * 1.25f));

        public static Text Label(string name, Transform parent, string text, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>(); size = Big(size);
            t.font = Font; t.fontSize = size; t.color = c; t.alignment = a; t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Min(size, 30); t.resizeTextMaxSize = size;
            // Строку ниже минимума Unity не рисует вовсе: такие строки делаем выше, а не уменьшаем предел.
            return t;
        }

        /// <summary>Видимая рамка деревянной плашки в долях её 9-slice бордюра (замерено по скриншоту): сбоку мешают ещё заклёпки, сверху и снизу — только край.</summary>
        const float FrameSide = 0.8f, FrameEdge = 0.42f;
        static readonly Vector2 Air = new Vector2(12, 3);

        /// <summary>Надпись внутри плашки-родителя: те края, что прижаты к краю плашки, отступают за её рамку и ещё на воздух. Отступы больше уже заданных не уменьшаются.</summary>
        public static Text Inside(this Text t)
        {
            var plate = t.transform.parent.GetComponent<Image>(); if (plate == null || plate.sprite == null || plate.type != Image.Type.Sliced) return t;
            var b = Vector4.Scale(plate.sprite.border, new Vector4(FrameSide, FrameEdge, FrameSide, FrameEdge)) / (plate.pixelsPerUnit * plate.pixelsPerUnitMultiplier); var r = t.rectTransform;
            Vector2 mn = r.offsetMin, mx = r.offsetMax;
            if (r.anchorMin.x <= 0) mn.x = Mathf.Max(mn.x, b.x + Air.x);
            if (r.anchorMin.y <= 0) mn.y = Mathf.Max(mn.y, b.y + Air.y);
            if (r.anchorMax.x >= 1) mx.x = Mathf.Min(mx.x, -(b.z + Air.x));
            if (r.anchorMax.y >= 1) mx.y = Mathf.Min(mx.y, -(b.w + Air.y));
            r.offsetMin = mn; r.offsetMax = mx; return t;
        }

        /// <summary>Одна строка на всех: подписи в ряду одного размера, по самой длинной.</summary>
        /// <param name="width">Сколько места у каждой подписи.</param>
        public static void SameSize(System.Collections.Generic.IEnumerable<Text> row, float width, int max)
        {
            float widest = 1;
            foreach (var t in row) { t.resizeTextForBestFit = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.fontSize = max; widest = Mathf.Max(widest, t.preferredWidth); }
            int size = Mathf.FloorToInt(max * Mathf.Min(1, width / widest));
            foreach (var t in row) t.fontSize = size;
        }

        /// <summary>Тень под текстом: читается на любом фоне.</summary>
        public static Text Shade(this Text t, float d = 2)
        {
            var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.7f); s.effectDistance = new Vector2(d, -d);
            return t;
        }

        /// <summary>Буквы как отлитые: сверху свет, книзу цвет гуще. Ставится до тени и обводки, чтобы те остались ровными.</summary>
        public static Text Gild(this Text t) { t.gameObject.AddComponent<Gilt>(); return t; }

        /// <summary>Рамка поверх панели.</summary>
        public static Image Frame(this Image panel, Color c)
        {
            var f = Img("Frame", panel.transform, c, Outline); f.rectTransform.Place(0, 0, 1, 1); return f;
        }

        public static Button Btn(string name, Transform parent, string text, string kit, float h, System.Action onClick, int size = 34)
        {
            var img = Kit(name, parent, kit, h);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => onClick()); img.gameObject.AddComponent<TouchArea>();
            var l = Label("Text", img.transform, text, size, Color.white);
            l.rectTransform.Place(0, 0, 1, 1); l.Inside(); l.Bold();
            l.Shade();
            return b;
        }
    }
}
