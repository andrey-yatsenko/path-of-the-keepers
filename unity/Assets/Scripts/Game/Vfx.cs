using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;
using Rune = Keepers.Core.Rune;

namespace Keepers.Game
{
    public static class Ease
    {
        public static float Out(float t) => 1 - (1 - t) * (1 - t) * (1 - t);
        public static float In(float t) => t * t;
        public static float InOut(float t) => t * t * (3 - 2 * t);
        /// <summary>С перелётом: выскакивает чуть дальше и возвращается.</summary>
        public static float Back(float t) { t -= 1; return 1 + t * t * (2.7f * t + 1.7f); }
    }

    /// <summary>
    /// Эффекты поверх экрана: взрывы рун, волны стихий, лучи, снаряды, цифры. Координаты — локальные точки слоя,
    /// At() переводит в них любой элемент интерфейса. Огонь, вода, осколки и искры — частицы Unity (Particles).
    /// </summary>
    public sealed class Vfx : MonoBehaviour
    {
        RectTransform layer; Particles bits;

        void Awake() { layer = (RectTransform)transform; bits = Ui.Rect("Particles", layer).gameObject.AddComponent<Particles>(); }

        public Vector2 At(Component c) { var r = (RectTransform)c.transform; return layer.InverseTransformPoint(r.TransformPoint(r.rect.center)); }

        /// <summary>Плавное изменение за dur секунд. Останавливается, если owner уничтожен.</summary>
        public Coroutine Tween(UnityEngine.Object owner, float dur, Action<float> f, Action done = null, float delay = 0) => StartCoroutine(Run(owner, dur, f, done, delay));

        static IEnumerator Run(UnityEngine.Object owner, float dur, Action<float> f, Action done, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            for (float t = 0; t < dur; t += Time.deltaTime) { if (owner == null) yield break; f(t / dur); yield return null; }
            if (owner == null) yield break;
            f(1); done?.Invoke();
        }

        static Vector2 Any(float from, float to) => Random.insideUnitCircle.normalized * Random.Range(from, to);
        static Vector2 Up(float side, float from, float to) => new Vector2(Random.Range(-side, side), Random.Range(from, to));

        /// <summary>Руна разлетается по-своему: листья кружатся, камни падают, огонь пыхает, вода лопается пузырём, звёзды сверкают, лёд колется.</summary>
        public void Burst(Vector2 at, int elem, int n, float power = 1)
        {
            float big = 70 * power;
            switch (elem)
            {
                case Rune.Leaf: Repeat(n, () => Leaf(at, power)); break;
                case Rune.Flame: bits.Emit(Bit.Fire, Color.white, at + Vector2.up * big * 0.4f, Vector2.up * 60, big * 2.4f, 0.55f); Repeat(n, () => Ember(at, big * 0.4f)); Dust(at, new Color(0.2f, 0.17f, 0.15f, 0.45f), big * 1.4f, 1); break;
                case Rune.Water: Splash(at, big * 2.7f, 0.55f); Repeat(n, () => Drop(at, power)); break;
                case Rune.Star: bits.Emit(Bit.Flare, new Color(1, 0.9f, 0.6f), at, Vector2.zero, big * 3.2f, 0.4f); Repeat(n, () => Spark(at, Elem.Any(Rune.Star), power)); break;
                case Elem.Frost: Repeat(n, () => Ice(at, power)); Dust(at, new Color(0.85f, 0.95f, 1, 0.5f), big * 1.7f, 2); break;
                case Elem.Shade: Dust(at, new Color(0.35f, 0.12f, 0.5f, 0.75f), big * 1.6f, 3); Repeat(n, () => Spark(at, Elem.Any(Elem.Shade), power)); break;
                default: Repeat(n, () => Stone(at, power)); Dust(at, new Color(0.62f, 0.55f, 0.47f, 0.6f), big * 1.5f, 2); break;
            }
        }

        /// <summary>Удар по врагу: сгусток стихии рвётся о него клочьями, летят осколки самой стихии и пыль. Без вспышек-звёзд.</summary>
        public void Strike(Vector2 at, int elem, bool strong)
        {
            float size = strong ? 430 : 300; var c = Elem.Bright(elem);
            Puff(at, c, size * 0.8f, 0.2f);
            for (int i = 0; i < (strong ? 3 : 2); i++) bits.Emit(Bit.Impact, Color.Lerp(Elem.Deep(elem), c, 0.3f * i), at + Any(0, size * 0.06f), Vector2.zero, size * (1 - 0.22f * i), 0.42f + 0.08f * i, Particles.Turn);
            Dust(at, new Color(0.55f, 0.5f, 0.45f, 0.45f), size * 0.42f, strong ? 3 : 2);
            Repeat(strong ? 18 : 9, () => Debris(at, elem, strong ? 1.6f : 1.25f));
            if (strong) bits.Emit(Bit.Ring, c, at, Vector2.zero, size * 0.95f, 0.42f, Particles.Turn);
        }

        /// <summary>Один осколок стихии.</summary>
        void Debris(Vector2 at, int elem, float power)
        {
            switch (elem)
            {
                case Rune.Leaf: Leaf(at, power); break;
                case Rune.Stone: Stone(at, power); break;
                case Rune.Flame: Ember(at, 30 * power); break;
                case Rune.Water: Drop(at, power); break;
                case Elem.Frost: Ice(at, power); break;
                default: bits.Emit(Bit.Impact, Elem.Bright(elem), at, Any(160, 520) * power, Random.Range(36f, 70f) * power, Random.Range(0.3f, 0.55f), Particles.Turn); break;
            }
        }

        static void Repeat(int n, Action one) { for (int i = 0; i < n; i++) one(); }

        void Leaf(Vector2 at, float power) => bits.Emit(Bit.Leaf, Color.Lerp(Color.white, new Color(0.8f, 1, 0.5f), Random.value), at + Any(0, 24), Any(160, 520) * power + Vector2.up * 140, Random.Range(34f, 62f), Random.Range(0.7f, 1.2f), Particles.Turn);
        void Stone(Vector2 at, float power) => bits.Emit(Bit.Rock, Color.Lerp(new Color(0.8f, 0.78f, 0.75f), Color.white, Random.value), at + Any(0, 22), Any(90, 380) * power + Up(0, 180, 480) * power, Random.Range(18f, 48f), Random.Range(0.5f, 0.85f), Particles.Turn);
        void Drop(Vector2 at, float power) => bits.Emit(Bit.Drop, Color.Lerp(new Color(0.35f, 0.72f, 1), new Color(0.85f, 0.97f, 1), Random.value), at + Any(0, 20), Any(60, 300) * power + Up(0, 200, 560) * power, Random.Range(16f, 38f), Random.Range(0.4f, 0.7f));
        void Ice(Vector2 at, float power) => bits.Emit(Bit.Ice, Color.white, at + Any(0, 20), Any(120, 430) * power + Vector2.up * 260, Random.Range(26f, 58f), Random.Range(0.45f, 0.8f), Particles.Turn);
        /// <summary>Водяной шар лопнул: рваная корона во все стороны, под ней лёгкая водяная пыль.</summary>
        void Splash(Vector2 at, float size, float life) { Dust(at, new Color(0.7f, 0.9f, 1, 0.35f), size * 0.5f, 2); bits.Emit(Bit.Splash, Color.white, at, Vector2.zero, size, life, Particles.Turn); }
        void Spark(Vector2 at, Color c, float power) => bits.Emit(Bit.Streak, c, at, Any(260, 980) * power, Random.Range(18f, 36f), Random.Range(0.3f, 0.6f));

        /// <summary>Взрыв: огненный шар чернеет и рвётся, бежит кольцо удара, разлетаются угли и камни.</summary>
        public void Blast(Vector2 at, float size, Color ring)
        {
            Puff(at, new Color(1, 0.6f, 0.25f), size * 1.5f, 0.3f); bits.Emit(Bit.Ring, ring, at, Vector2.zero, size * 1.25f, 0.5f, Particles.Turn);
            for (int i = 0; i < 3; i++) bits.Emit(Bit.Blast, Color.white, at + Any(0, size * 0.12f), Any(0, 60), size * Random.Range(0.6f, 0.95f), Random.Range(0.7f, 0.95f), Particles.Turn);
            Repeat(26, () => Spark(at, Color.Lerp(new Color(1, 0.4f, 0.08f), new Color(1, 0.85f, 0.4f), Random.value), 1.2f)); Repeat(8, () => Stone(at, 1.3f));
        }

        /// <summary>Клубы пыли, дыма или мороза: раздуваются и тают.</summary>
        public void Dust(Vector2 at, Color c, float size, int n) => Repeat(n, () => bits.Emit(Bit.Smoke, c, at + Any(0, size * 0.25f), Any(20, size * 1.4f) + Vector2.up * 40, size * Random.Range(0.8f, 1.2f), Random.Range(0.55f, 0.95f), Particles.Turn));

        /// <summary>Искры слетаются в точку: здесь рождается спецруна.</summary>
        public void Gather(Vector2 at, Color c, int n, float radius)
        {
            const float life = 0.3f;
            for (int i = 0; i < n; i++)
            {
                var dir = (Vector2)(Quaternion.Euler(0, 0, 360f * i / n + Random.Range(-14f, 14f)) * Vector2.right);
                bits.Emit(Bit.Streak, c, at + dir * radius, -dir * (radius / life), Random.Range(14f, 24f), life);
            }
        }

        /// <summary>Лечение: из-под героя поднимаются светлые капли и искры.</summary>
        public void Heal(Vector2 at, float width)
        {
            Puff(at, new Color(0.45f, 1, 0.6f), width * 1.7f, 0.7f);
            Repeat(9, () => bits.Emit(Bit.Glow, new Color(0.5f, 1, 0.65f), at + new Vector2(Random.Range(-0.45f, 0.45f), Random.Range(-0.6f, 0.1f)) * width, Up(12, 160, 340), Random.Range(18f, 40f), Random.Range(0.6f, 1.1f)));
            Repeat(3, () => bits.Emit(Bit.Flare, new Color(0.85f, 1, 0.8f), at + new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(-0.4f, 0.3f)) * width, Up(8, 90, 200), Random.Range(50f, 90f), Random.Range(0.5f, 0.9f)));
        }

        /// <summary>Блик на руне, пока игрок думает.</summary>
        public void Glint(Vector2 at, float size) => bits.Emit(Bit.Flare, new Color(1, 1, 0.92f, 0.9f), at, Vector2.zero, size * 2.2f, 0.5f);

        /// <summary>Сделать через delay секунд игры.</summary>
        public void After(float delay, Action act) { if (delay <= 0) act(); else Tween(this, 0, _ => { }, act, delay); }

        /// <summary>Толчок размера: элемент вздрагивает и возвращается.</summary>
        public void Punch(RectTransform r, float amount, float dur = 0.26f) => Tween(r, dur, t => r.localScale = Vector3.one * (1 + amount * Mathf.Sin(t * Mathf.PI) * (1 - t)));

        Coroutine stop;
        /// <summary>Мир замирает на миг в момент сильного удара, поэтому удар чувствуется тяжелее.</summary>
        public void HitStop(float seconds) { if (!Options.Shaking.On) return; if (stop != null) StopCoroutine(stop); stop = StartCoroutine(Hold(seconds)); }
        /// <summary>Время тянется: последний удар по боссу видно целиком.</summary>
        public void SlowMotion(float seconds) { if (stop != null) StopCoroutine(stop); stop = StartCoroutine(Hold(seconds, 0.22f)); }

        static IEnumerator Hold(float seconds, float pace = 0.05f)
        {
            Time.timeScale = pace; yield return new WaitForSecondsRealtime(seconds); Time.timeScale = GameBoot.AnimSpeed;
        }
        void OnDestroy() => Time.timeScale = GameBoot.AnimSpeed; // экран пересобрали посреди удара

        public void Puff(Vector2 at, Color c, float size, float life = 0.35f) { c.a *= 0.6f; bits.Emit(Bit.Glow, c, at, Vector2.zero, size, life); }

        // Запасы: вспышки, лучи, снаряды, стрелы и цифры не создаются и не удаляются на каждом ходу, а гаснут и ждут следующего раза.
        readonly Stack<Image> spareFlat = new Stack<Image>(), spareShots = new Stack<Image>(), spareArrows = new Stack<Image>();
        readonly Stack<Text> spareNumbers = new Stack<Text>();

        static T Take<T>(Stack<T> spare) where T : Component
        {
            if (spare.Count == 0) return null;
            var x = spare.Pop(); x.gameObject.SetActive(true); x.transform.SetAsLastSibling();
            return x;
        }

        static void Give<T>(Stack<T> spare, T x) where T : Component { x.gameObject.SetActive(false); spare.Push(x); }

        static void Reset(RectTransform r, Vector2 at, Vector2 size, float rot)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.localScale = Vector3.one;
            r.sizeDelta = size; r.anchoredPosition = at; r.localRotation = Quaternion.Euler(0, 0, rot);
        }

        Image Temp(string name, Sprite s, Color c, Vector2 at, Vector2 size, float rot = 0, Stack<Image> spare = null)
        {
            var im = Take(spare ?? spareFlat) ?? Ui.Img(name, layer, c, s);
            im.sprite = s; im.color = c; im.enabled = true; im.type = Image.Type.Simple;
            Reset(im.rectTransform, at, size, rot);
            return im;
        }

        /// <summary>Стрела Джефа: летит остриём вперёд по дуге и попадает в клетку.</summary>
        public void Arrow(Vector2 a, Vector2 b, Color c, float size, float dur, Action hit, float delay)
        {
            var sp = Art.Get("Fx/prop_arrow");
            var im = Temp("Arrow", sp ?? Ui.Shard, Color.white, a, Vector2.one * size, 0, spareArrows); im.enabled = false;
            var glow = im.transform.childCount > 0 ? im.transform.GetChild(0).GetComponent<Image>() : Ui.Img("Glow", im.transform, Color.clear, Ui.Glow);
            glow.color = Fade(c, 0.8f); glow.rectTransform.Place(-0.2f, -0.2f, 1.2f, 1.2f); glow.transform.SetAsFirstSibling(); glow.enabled = false;
            var lift = Vector2.up * Mathf.Min(220, (b - a).magnitude * 0.25f); var last = a; float acc = 0;
            Tween(im, dur, t =>
            {
                im.enabled = glow.enabled = true;
                var p = Vector2.Lerp(a, b, t) + lift * (4 * t * (1 - t));
                var d = p - last; if (d.sqrMagnitude > 0.01f) im.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90);
                last = p; im.rectTransform.anchoredPosition = p;
                acc += Time.deltaTime; if (acc > 0.025f) { acc = 0; bits.Emit(Bit.Streak, c, p, d * 2 + Any(0, 60), size * 0.16f, 0.3f); }
            }, () => { Give(spareArrows, im); hit?.Invoke(); }, delay);
        }

        public void Shock(Vector2 at, Color c, float size)
        {
            bits.Emit(Bit.Ring, c, at, Vector2.zero, size, 0.42f, Particles.Turn);
            Puff(at, c, size * 0.8f);
        }

        /// <summary>Луч стрелы: вспыхивает от точки пуска в обе стороны, внутри белая сердцевина.</summary>
        public void Beam(Vector2 a, Vector2 b, Vector2 from, Color c, float width)
        {
            var d = b - a; float rot = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            void One(Color col, float w)
            {
                var im = Temp("Beam", Ui.Beam, col, a, new Vector2(d.magnitude, w), rot);
                Tween(im, 0.38f, t =>
                {
                    float k = Ease.Out(Mathf.Clamp01(t * 2.4f)); var p0 = Vector2.Lerp(from, a, k); var p1 = Vector2.Lerp(from, b, k);
                    im.rectTransform.anchoredPosition = (p0 + p1) / 2; im.rectTransform.sizeDelta = new Vector2((p1 - p0).magnitude, w * (1 - 0.6f * t));
                    im.color = Fade(col, Mathf.Clamp01((1 - t) * 2));
                }, () => Give(spareFlat, im));
            }
            One(c, width); One(Color.white, width * 0.35f);
        }

        /// <summary>Снаряд по дуге, за ним рвутся клочья той же силы.</summary>
        public void Shot(Vector2 a, Vector2 b, Color c, float size, float dur, Action hit = null, float delay = 0, bool trail = true)
        {
            var im = Temp("Shot", Ui.Glow, c, a, Vector2.one * size * 1.8f, 0, spareShots); im.enabled = false;
            var core = im.transform.childCount > 0 ? im.transform.GetChild(0).GetComponent<Image>() : Ui.Img("Core", im.transform, Color.white, Ui.Circle);
            core.rectTransform.Place(0.36f, 0.36f, 0.64f, 0.64f); core.enabled = false;
            var side = Vector2.Perpendicular(b - a).normalized * Random.Range(-160f, 160f); float acc = 0;
            Tween(im, dur, t =>
            {
                im.enabled = core.enabled = true;
                float k = Mathf.Pow(t, 1.5f); var p = Vector2.Lerp(a, b, k) + side * (4 * k * (1 - k));
                im.rectTransform.anchoredPosition = p;
                acc += Time.deltaTime;
                if (trail && acc > 0.022f) { acc = 0; bits.Emit(Bit.Glow, c, p, Any(0, 40), size * 0.9f, 0.28f); bits.Emit(Bit.Impact, c, p, Any(20, 110), size * Random.Range(0.9f, 1.5f), 0.34f, Particles.Turn); }
            }, () => { Give(spareShots, im); hit?.Invoke(); }, delay);
        }

        /// <summary>Всплывающая надпись; возвращает её, чтобы следующую такую же можно было поставить на её место.</summary>
        public Text Number(Vector2 at, string text, Color c, int size, float dur = 0.95f)
        {
            var t = Take(spareNumbers);
            if (t == null)
            {
                t = Ui.Label("Num", layer, text, size, c); t.Bold(); t.resizeTextForBestFit = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.Gild();
                var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.14f, 0.06f, 0.02f, 0.95f); o.effectDistance = new Vector2(4, -4);
            }
            t.text = text; t.fontSize = Ui.Big(size); t.color = c;
            Reset(t.rectTransform, at, new Vector2(700, 120), 0);
            Tween(t, dur, k =>
            {
                t.rectTransform.anchoredPosition = at + Vector2.up * (90 * Ease.Out(k));
                t.rectTransform.localScale = Vector3.one * (k < 0.22f ? Ease.Back(k / 0.22f) : 1);
                t.color = Fade(c, Mathf.Clamp01((1 - k) * 3));
            }, () => Give(spareNumbers, t));
            return t;
        }

        public void Claws(Vector2 at, float size)
        {
            for (int i = 0; i < 3; i++)
            {
                var im = Temp("Claw", Ui.Claw, new Color(1, 0.93f, 0.85f), at + new Vector2((i - 1) * size * 0.24f, (1 - i) * size * 0.05f), new Vector2(size, size * 0.6f), -58);
                im.color = Color.clear;
                Tween(im, 0.34f, t => { im.rectTransform.localScale = new Vector3(Ease.Out(Mathf.Clamp01(t * 3)), 1, 1); im.color = new Color(1, 0.93f - t * 0.6f, 0.85f - t * 0.7f, 1 - t * t); }, () => Give(spareFlat, im), i * 0.045f);
            }
        }

        public void Flash(Sprite s, Color c, float dur)
        {
            if (!Options.Shaking.On) c.a *= 0.35f;
            var im = Temp("Flash", s, c, Vector2.zero, Vector2.zero); im.rectTransform.Place(-0.2f, -0.1f, 1.2f, 1.1f);
            Tween(im, dur, t => im.color = Fade(c, 1 - t), () => Give(spareFlat, im));
        }

        public void Confetti()
        {
            var r = layer.rect;
            for (int i = 0; i < 90; i++)
                bits.Emit(i % 3 == 0 ? Bit.Flare : Bit.Leaf, i % 3 == 0 ? Elem.Any(i % 5) : Color.Lerp(Color.white, Elem.Bright(i % 5), 0.6f), new Vector2(Random.Range(r.xMin, r.xMax), r.yMax + Random.Range(0f, 500f)), new Vector2(Random.Range(-90f, 90f), -Random.Range(200f, 520f)), Random.Range(40f, 80f), Random.Range(1.8f, 3.2f), Particles.Turn);
        }

        /// <summary>Тряска: элемент возвращается ровно на место.</summary>
        public void Shake(RectTransform r, float amp, float dur = 0.3f) { if (Options.Shaking.On) StartCoroutine(DoShake(r, amp, dur)); }
        readonly Dictionary<RectTransform, Vector2> rest = new Dictionary<RectTransform, Vector2>();
        readonly Dictionary<RectTransform, int> shaking = new Dictionary<RectTransform, int>();
        IEnumerator DoShake(RectTransform r, float amp, float dur)
        {
            if (!shaking.TryGetValue(r, out var n) || n == 0) rest[r] = r.anchoredPosition;
            shaking[r] = n + 1;
            for (float t = 0; t < dur; t += Time.deltaTime) { r.anchoredPosition = rest[r] + Random.insideUnitCircle * (amp * (1 - t / dur)); yield return null; }
            if (--shaking[r] == 0) r.anchoredPosition = rest[r];
        }

        /* ----- Предметы бустеров и огонь ----- */
        /// <summary>Предмет, которым двигает вызывающий: он же его и удаляет.</summary>
        public RectTransform Prop(string path, Vector2 at, float size, Vector2 pivot)
        {
            var im = Ui.Img("Prop", layer, Color.white); Art.Set(im, path, Ui.Rounded, Color.white); im.preserveAspect = true;
            Reset(im.rectTransform, at, Vector2.one * size, 0); im.rectTransform.pivot = pivot; im.rectTransform.anchoredPosition = at; return im.rectTransform;
        }

        public void SetAlpha(RectTransform prop, float a) { var im = prop.GetComponent<Image>(); im.color = new Color(1, 1, 1, a); }

        /// <summary>След на доске, который держится и гаснет.</summary>
        public void Decal(string path, Vector2 at, float size, float life)
        {
            var im = Temp("Decal", Art.Get(path) ?? Ui.Glow, Color.white, at, Vector2.one * size, Random.Range(0f, 360f));
            Tween(im, life, t => { im.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1, Ease.Out(Mathf.Min(1, t * 6))); im.color = Fade(Color.white, Mathf.Min(1, (1 - t) * 2)); }, () => Give(spareFlat, im));
        }

        /// <summary>Клетка горит: живое пламя, под ним отсвет жара, вверх летят искры, в конце остаётся дым и гарь.</summary>
        public void Flame(Vector2 at, float size, float life, float delay) => After(delay, () =>
        {
            Puff(at, new Color(1, 0.42f, 0.1f), size * 2.4f, life); Decal("Fx/scorch", at, size * 1.15f, life * 1.6f);
            for (int i = 0; i < 3; i++) // три языка вразнобой: повтор раскадровки не заметен
                bits.Emit(Bit.Fire, Color.Lerp(Color.white, new Color(1, 0.8f, 0.6f), Random.value), at + new Vector2(Random.Range(-0.2f, 0.2f), 0.32f - 0.08f * i) * size, Vector2.up * 30, size * Random.Range(1.35f, 1.8f) * (1 - 0.15f * i), life * Random.Range(0.8f, 1.1f));
            Repeat(4, () => Ember(at, size * 0.4f));
            After(life * 0.35f, () => Repeat(4, () => Ember(at + Vector2.up * size * 0.2f, size * 0.4f)));
            After(life * 0.55f, () => Dust(at + Vector2.up * size * 0.35f, new Color(0.16f, 0.13f, 0.12f, 0.5f), size * 0.95f, 2));
        });

        /// <summary>Волна стихии прошла через клетку: пламя, всплеск, вихрь листьев, каменный выброс или звёздная вспышка.</summary>
        public void Surge(Vector2 at, int elem, float size, float life, float delay)
        {
            if (elem == Rune.Flame) { Flame(at, size, life * 1.2f, delay); return; }
            After(delay, () =>
            {
                Puff(at, Elem.Bright(elem), size * 2, life * 0.7f);
                switch (elem)
                {
                    case Rune.Water: Splash(at, size * 2.1f, life * 1.1f); Repeat(10, () => Drop(at, 1)); break;
                    case Rune.Leaf: bits.Emit(Bit.Swirl, new Color(0.6f, 1, 0.4f, 0.9f), at, Vector2.zero, size * 1.7f, life, Particles.Turn); Repeat(9, () => Leaf(at, 0.8f)); Repeat(5, () => Spark(at, Elem.Bright(Rune.Leaf), 0.6f)); break;
                    case Rune.Star: bits.Emit(Bit.Flare, new Color(1, 0.92f, 0.65f), at, Vector2.zero, size * 4, life * 0.9f, Particles.Turn); Repeat(12, () => Spark(at, Elem.Any(Rune.Star), 0.9f)); Repeat(4, () => bits.Emit(Bit.Flare, new Color(1, 0.95f, 0.75f), at + Any(0, size * 0.3f), Any(60, 260), size * Random.Range(0.6f, 1.1f), life * Random.Range(0.7f, 1.2f))); break;
                    default: Decal("Fx/cracks", at, size * 1.3f, life * 1.3f); Repeat(9, () => Stone(at, 1.1f)); Dust(at, new Color(0.66f, 0.59f, 0.5f, 0.7f), size * 1.25f, 3); break;
                }
            });
        }

        /// <summary>Гребень волны: светящийся вал катится по ряду от первой клетки к последней, руны рвутся у него за спиной.</summary>
        public void Crest(Vector2 a, Vector2 b, int elem, float size, float dur)
        {
            var c = Elem.Bright(elem); var way = (b - a).normalized; var across = Vector2.Perpendicular(way); a -= way * size * 0.5f; b += way * size * 0.5f; float acc = 0;
            Tween(this, dur, t =>
            {
                acc += Time.deltaTime; if (acc < 0.03f && t < 1) return;
                acc = 0; var at = Vector2.Lerp(a, b, t);
                bits.Emit(Bit.Glow, Fade(c, 0.7f), at, Vector2.zero, size * 1.7f, 0.16f);
                bits.Emit(Bit.Impact, Elem.Deep(elem), at + across * Random.Range(-0.3f, 0.3f) * size, way * 160, size * Random.Range(0.9f, 1.4f), 0.32f, Particles.Turn);
                Debris(at + across * Random.Range(-0.45f, 0.45f) * size, elem, 0.7f);
            });
        }

        /// <summary>Пламя факела: язык держится у головы, искры остаются позади.</summary>
        public void Torch(Vector2 at, float size)
        {
            bits.Emit(Bit.Fire, Color.white, at + Vector2.up * size * 0.35f, Vector2.up * 90, size * Random.Range(1.3f, 1.7f), 0.4f); Puff(at, new Color(1, 0.5f, 0.15f), size * 2.2f, 0.2f); Ember(at, size * 0.25f);
        }

        /// <summary>Искра от огня: яркий росчерк, который несёт вверх.</summary>
        public void Ember(Vector2 at, float spread) =>
            bits.Emit(Bit.Streak, Color.Lerp(new Color(1, 0.38f, 0.08f), new Color(1, 0.85f, 0.35f), Random.value), at + Random.insideUnitCircle * spread, Up(200, 260, 820), Random.Range(16f, 32f), Random.Range(0.4f, 0.9f));

        /// <summary>Искорка над спокойным огнём: медленно всплывает и гаснет.</summary>
        public void Cinder(Vector2 at, float spread) =>
            bits.Emit(Bit.Glow, Color.Lerp(new Color(1, 0.45f, 0.1f), new Color(1, 0.8f, 0.35f), Random.value), at + Random.insideUnitCircle * spread, Up(28, 60, 170), Random.Range(9f, 18f), Random.Range(0.9f, 1.8f));

        /// <summary>Порыв ветра: вихрь, светлые росчерки и листья летят по кругу.</summary>
        public void Gust(Vector2 center, float radius)
        {
            var arm = Random.insideUnitCircle.normalized; var along = new Vector2(arm.y, -arm.x);
            bits.Emit(Bit.Streak, new Color(0.75f, 0.93f, 1, 0.8f), center + arm * radius, along * 1100 - arm * 260, Random.Range(12f, 22f), 0.45f);
            bits.Emit(Bit.Leaf, Color.white, center + arm * radius * 0.8f, along * 900 - arm * 240, Random.Range(34f, 56f), 0.7f, Particles.Turn);
            if (Random.value < 0.35f) bits.Emit(Bit.Swirl, new Color(0.75f, 0.93f, 1, 0.5f), center, Vector2.zero, radius * 2.6f, 0.5f, Particles.Turn);
        }

        public static Color Fade(Color c, float a) { c.a *= a; return c; }
    }
}
