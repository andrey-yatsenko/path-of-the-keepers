using System;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>
    /// Знакомство с новым прямо на экране боя: всё темнеет, кроме одного места, внизу табличка с объяснением.
    /// Нажатие в любом месте закрывает.
    /// </summary>
    sealed class Spotlight
    {
        const float Glow = 10, TableHeight = 440, Bottom = 70;
        static readonly Color Dark = new Color(0.01f, 0.02f, 0.02f, 0.78f);

        readonly RectTransform root; readonly Image[] shades = new Image[4]; readonly Image frame, face; readonly Text title, text; readonly RectTransform table;
        Action done;

        public bool Open => root.gameObject.activeSelf;

        public Spotlight(Transform parent)
        {
            var back = Ui.Img("Spotlight", parent, Color.clear); root = back.rectTransform; root.Place(0, 0, 1, 1);
            Clickable(back, Close).transition = Selectable.Transition.None;
            for (int i = 0; i < shades.Length; i++) shades[i] = Ui.Img("Shade" + i, root, Dark);
            frame = Ui.Img("Frame", root, Gold, Ui.Outline); frame.pixelsPerUnitMultiplier = 0.55f;
            table = Ui.Kit("Table", root, "btn_wood_dark", 150).rectTransform; var r = table;
            r.anchorMin = new Vector2(0.03f, 0); r.anchorMax = new Vector2(0.97f, 0); r.pivot = new Vector2(0.5f, 0); r.sizeDelta = new Vector2(0, TableHeight);
            face = Portrait(r, out var holder); Square(holder, 0.14f, 0.55f, 210);
            title = Ui.Label("Title", r, "", 44, Gold, TextAnchor.MiddleLeft).Shade(); title.fontStyle = FontStyle.Bold; title.rectTransform.Place(0.27f, 0.76f, 0.95f, 0.94f);
            text = Ui.Label("Text", r, "", 34, Cream, TextAnchor.UpperLeft); text.rectTransform.Place(0.27f, 0.2f, 0.95f, 0.75f);
            var hint = Ui.Label("Hint", r, Loc.T("ui.tap.next"), 28, Soft); hint.rectTransform.Place(0.27f, 0.05f, 0.95f, 0.19f);
            root.gameObject.SetActive(false);
        }

        /// <param name="target">Что оставить светлым.</param>
        /// <param name="portrait">Чей портрет на табличке: кто говорит или угрожает.</param>
        public void Show(RectTransform target, Sprite portrait, string head, string body, Action onClose)
        {
            root.gameObject.SetActive(true); done = onClose; title.text = head; text.text = body; face.sprite = portrait;
            var full = root.rect; Vector2 a = root.InverseTransformPoint(target.TransformPoint(target.rect.min)), b = root.InverseTransformPoint(target.TransformPoint(target.rect.max));
            float x0 = (a.x - Glow - full.xMin) / full.width, x1 = (b.x + Glow - full.xMin) / full.width, y0 = (a.y - Glow - full.yMin) / full.height, y1 = (b.y + Glow - full.yMin) / full.height;
            shades[0].rectTransform.Place(0, y1, 1, 1); shades[1].rectTransform.Place(0, 0, 1, y0);
            shades[2].rectTransform.Place(0, y0, x0, y1); shades[3].rectTransform.Place(x1, y0, 1, y1);
            frame.rectTransform.Place(x0, y0, x1, y1);
            // Табличка внизу; если светлое место само внизу, то над ним.
            table.anchoredPosition = new Vector2(0, y1 * full.height < TableHeight + Bottom ? y1 * full.height + Bottom : Bottom);
        }

        void Close() { root.gameObject.SetActive(false); var f = done; done = null; f?.Invoke(); }
    }
}
