using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Полоска: значение едет плавно, светлый «хвост» догоняет позже и показывает размер удара.</summary>
    sealed class Bar
    {
        public Image root, fill, lag; public float target, v, tail, hold; bool fresh = true; float fillAt = -1, lagAt = -1;
        public Bar(string name, Transform parent, Color c, Color lagColor, float h)
        {
            root = Ui.Kit(name, parent, "btn_wood_dark", h);
            var clip = Ui.Rect("Clip", root.transform); clip.Place(0, 0, 1, 1); float e = h * 0.16f; clip.offsetMin = Vector2.one * e; clip.offsetMax = Vector2.one * -e;
            lag = Ui.Img("Lag", clip, lagColor, Ui.Rounded); fill = Ui.Img("Fill", clip, c, Ui.Rounded);
            var shine = Ui.Img("Shine", fill.transform, new Color(1, 1, 1, 0.16f), Ui.Rounded); shine.rectTransform.Place(0, 0.5f, 1, 1);
        }
        public void Reset() => fresh = true;
        public void Set(float k)
        {
            k = Mathf.Clamp01(k);
            if (fresh) { v = tail = k; fresh = false; } else if (k < target - 0.001f) hold = 0.35f;
            target = k;
        }
        public void Tick(float dt)
        {
            v = Mathf.Lerp(v, target, 1 - Mathf.Exp(-14 * dt)); if (Mathf.Abs(v - target) < 0.0005f) v = target;
            if ((hold -= dt) <= 0) tail = Mathf.MoveTowards(tail, v, dt * 0.7f);
            if (tail < v) tail = v;
            One(fill, v, ref fillAt); One(lag, tail, ref lagAt);
        }
        static void One(Image im, float k, ref float at)
        {
            if (k == at) return; // стоячая полоска не заставляет Unity пересобирать холст
            at = k; im.enabled = k > 0.004f; im.rectTransform.Place(0, 0, k, 1); for (int i = 0; i < im.transform.childCount; i++) im.transform.GetChild(i).gameObject.SetActive(k > 0.004f);
        }
    }
}
