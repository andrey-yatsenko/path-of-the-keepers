using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Повторяющиеся куски интерфейса: кнопка, круглый портрет, квадрат по центру точки.</summary>
    static class Widgets
    {
        public static Button Clickable(Image im, System.Action a)
        {
            im.raycastTarget = true; var bt = im.gameObject.AddComponent<Button>(); bt.targetGraphic = im; im.gameObject.AddComponent<TouchArea>();
            var cs = bt.colors; cs.disabledColor = Color.white; cs.pressedColor = new Color(0.75f, 0.75f, 0.75f); cs.fadeDuration = 0.06f; bt.colors = cs;
            bt.onClick.AddListener(() => a());
            return bt;
        }

        /// <summary>Круглый портрет: маска режет квадратную картинку, кольцо прикрывает край.</summary>
        public static Image Portrait(Transform parent, out RectTransform holder)
        {
            holder = Ui.Rect("Portrait", parent);
            var mask = Ui.Img("Mask", holder, Color.white, Ui.Circle); mask.rectTransform.Place(0.05f, 0.05f, 0.95f, 0.95f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var face = Ui.Img("Face", mask.transform, Color.white); face.rectTransform.Place(0, 0, 1, 1);
            return face;
        }

        /// <summary>Прозрачная подложка поверх портрета: её масштабируют, когда портрет «дышит».</summary>
        public static Image Wrap(RectTransform holder)
        {
            var anchor = Ui.Img("Anchor", holder, Color.clear); anchor.rectTransform.Place(0, 0, 1, 1);
            return anchor;
        }

        public static void Square(RectTransform r, float cx, float cy, float size)
        {
            r.anchorMin = r.anchorMax = new Vector2(cx, cy); r.sizeDelta = Vector2.one * size; r.anchoredPosition = Vector2.zero;
        }
    }
}
