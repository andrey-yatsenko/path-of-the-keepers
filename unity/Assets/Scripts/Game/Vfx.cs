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
    /// Эффекты поверх экрана: частицы, лучи, волны, снаряды, цифры. Координаты — локальные точки слоя,
    /// At() переводит в них любой элемент интерфейса. Частицы берутся из запаса и не создаются каждый раз.
    /// </summary>
    public sealed class Vfx : MonoBehaviour
    {
        sealed class P { public Image im; public Vector2 pos, vel; public float g, drag, life, t, size, vr; public Color c; public bool grow; }

        const int MaxParticles = 340;
        readonly List<P> live = new List<P>(); readonly Stack<P> free = new Stack<P>();
        RectTransform layer;

        void Awake() => layer = (RectTransform)transform;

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

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i]; p.t += dt;
                float k = p.t / p.life;
                if (k >= 1) { p.im.enabled = false; free.Push(p); live[i] = live[live.Count - 1]; live.RemoveAt(live.Count - 1); continue; }
                p.vel += Vector2.down * (p.g * dt); p.vel *= Mathf.Exp(-p.drag * dt); p.pos += p.vel * dt;
                var r = p.im.rectTransform; r.anchoredPosition = p.pos; r.Rotate(0, 0, p.vr * dt);
                r.localScale = Vector3.one * (p.grow ? 0.5f + k : 1 - k * k * 0.7f);
                var c = p.c; c.a *= k < 0.55f ? 1 : (1 - k) / 0.45f; p.im.color = c;
            }
        }

        void Emit(Sprite s, Color c, Vector2 pos, Vector2 vel, float size, float life, float g = 0, float drag = 0, float vr = 0, bool grow = false)
        {
            if (live.Count >= MaxParticles) return;
            P p;
            if (free.Count > 0) p = free.Pop();
            else { p = new P { im = Ui.Img("P", layer, c) }; }
            p.im.sprite = s; p.im.color = c; p.im.enabled = true; p.im.transform.SetAsLastSibling();
            var r = p.im.rectTransform; r.sizeDelta = Vector2.one * size; r.anchoredPosition = pos; r.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f)); r.localScale = Vector3.one;
            p.pos = pos; p.vel = vel; p.g = g; p.drag = drag; p.life = life; p.t = 0; p.size = size; p.vr = vr; p.c = c; p.grow = grow;
            live.Add(p);
        }

        /// <summary>Руна разлетается по-своему: листья кружатся, камни падают, искры летят вверх, вода брызжет, звёзды мерцают.</summary>
        public void Burst(Vector2 at, int elem, int n, float power = 1)
        {
            var shape = Elem.Shape(elem);
            for (int i = 0; i < n; i++)
            {
                var dir = Random.insideUnitCircle.normalized; float v = Random.Range(120f, 330f) * power; var col = Elem.Any(elem);
                switch (elem)
                {
                    case 0: Emit(shape, col, at, dir * v, Random.Range(22f, 34f), Random.Range(0.6f, 0.95f), 220, 2.2f, Random.Range(-420f, 420f)); break;
                    case 2: Emit(shape, col, at + dir * 20, new Vector2(dir.x * v * 0.5f, Random.Range(160f, 420f) * power), Random.Range(18f, 40f), Random.Range(0.4f, 0.75f), -120, 1.5f); break;
                    case 3: Emit(shape, col, at, new Vector2(dir.x * v, Mathf.Abs(dir.y) * v + 90), Random.Range(10f, 20f), Random.Range(0.45f, 0.7f), 1100); break;
                    case 4: case 6: Emit(shape, col, at, dir * v * 0.8f, Random.Range(24f, 46f), Random.Range(0.45f, 0.8f), 0, 3, 160); break;
                    default: Emit(shape, col, at, new Vector2(dir.x * v, dir.y * v * 0.7f + 130), Random.Range(14f, 28f), Random.Range(0.45f, 0.75f), 1300, 0, Random.Range(-500f, 500f)); break;
                }
            }
        }

        /// <summary>Искры слетаются в точку: здесь рождается спецруна.</summary>
        public void Gather(Vector2 at, Color c, int n, float radius)
        {
            const float life = 0.3f;
            for (int i = 0; i < n; i++)
            {
                var dir = (Vector2)(Quaternion.Euler(0, 0, 360f * i / n + Random.Range(-14f, 14f)) * Vector2.right);
                Emit(Ui.Spark, c, at + dir * radius, -dir * (radius / life), Random.Range(30f, 46f), life);
            }
        }

        /// <summary>Блик на руне, пока игрок думает.</summary>
        public void Glint(Vector2 at, float size) => Emit(Ui.Spark, new Color(1, 1, 0.92f, 0.9f), at, Vector2.zero, size, 0.5f, vr: 220, grow: true);

        /// <summary>Сделать через delay секунд игры.</summary>
        public void After(float delay, Action act) { if (delay <= 0) act(); else Tween(this, 0, _ => { }, act, delay); }

        /// <summary>Толчок размера: элемент вздрагивает и возвращается.</summary>
        public void Punch(RectTransform r, float amount, float dur = 0.26f) => Tween(r, dur, t => r.localScale = Vector3.one * (1 + amount * Mathf.Sin(t * Mathf.PI) * (1 - t)));

        Coroutine stop;
        /// <summary>Мир замирает на миг в момент сильного удара, поэтому удар чувствуется тяжелее.</summary>
        public void HitStop(float seconds) { if (stop != null) StopCoroutine(stop); stop = StartCoroutine(Hold(seconds)); }
        static IEnumerator Hold(float seconds)
        {
            Time.timeScale = 0.05f; yield return new WaitForSecondsRealtime(seconds); Time.timeScale = GameBoot.AnimSpeed;
        }
        void OnDestroy() => Time.timeScale = GameBoot.AnimSpeed; // экран пересобрали посреди удара

        public void Puff(Vector2 at, Color c, float size, float life = 0.35f) { c.a *= 0.8f; Emit(Ui.Glow, c, at, Vector2.zero, size, life, grow: true); }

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
            var sp = Art.Get("Kit/Icons/w_arrow");
            var im = Temp("Arrow", sp ?? Ui.Shard, Color.Lerp(c, Color.white, 0.3f), a, Vector2.one * size, 0, spareArrows); im.enabled = false;
            var glow = im.transform.childCount > 0 ? im.transform.GetChild(0).GetComponent<Image>() : Ui.Img("Glow", im.transform, Color.clear, Ui.Glow);
            glow.color = Fade(c, 0.8f); glow.rectTransform.Place(-0.2f, -0.2f, 1.2f, 1.2f); glow.transform.SetAsFirstSibling(); glow.enabled = false;
            var lift = Vector2.up * Mathf.Min(220, (b - a).magnitude * 0.25f); var last = a; float acc = 0;
            Tween(im, dur, t =>
            {
                im.enabled = glow.enabled = true;
                var p = Vector2.Lerp(a, b, t) + lift * (4 * t * (1 - t));
                var d = p - last; if (d.sqrMagnitude > 0.01f) im.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 45);
                last = p; im.rectTransform.anchoredPosition = p;
                acc += Time.deltaTime; if (acc > 0.025f) { acc = 0; Emit(Ui.Glow, c, p, Random.insideUnitCircle * 30, size * 0.4f, 0.22f); }
            }, () => { Give(spareArrows, im); hit?.Invoke(); }, delay);
        }

        public void Shock(Vector2 at, Color c, float size)
        {
            var im = Temp("Shock", Ui.Shock, c, at, Vector2.one * size);
            Tween(im, 0.42f, t => { im.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1.1f, Ease.Out(t)); im.color = Fade(c, 1 - t); }, () => Give(spareFlat, im));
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

        /// <summary>Снаряд по дуге со шлейфом искр.</summary>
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
                if (trail && acc > 0.022f) { acc = 0; Emit(Ui.Glow, c, p, Random.insideUnitCircle * 40, size * 0.7f, 0.28f); }
            }, () => { Give(spareShots, im); hit?.Invoke(); }, delay);
        }

        /// <summary>Всплывающая надпись; возвращает её, чтобы следующую такую же можно было поставить на её место.</summary>
        public Text Number(Vector2 at, string text, Color c, int size, float dur = 0.95f)
        {
            var t = Take(spareNumbers);
            if (t == null)
            {
                t = Ui.Label("Num", layer, text, size, c); t.Bold(); t.resizeTextForBestFit = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.9f); o.effectDistance = new Vector2(3, -3);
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
            var im = Temp("Flash", s, c, Vector2.zero, Vector2.zero); im.rectTransform.Place(-0.2f, -0.1f, 1.2f, 1.1f);
            Tween(im, dur, t => im.color = Fade(c, 1 - t), () => Give(spareFlat, im));
        }

        public void Confetti()
        {
            var r = layer.rect;
            for (int i = 0; i < 90; i++)
                Emit(i % 3 == 0 ? Ui.Spark : Ui.Shard, Elem.Any(i % 5), new Vector2(Random.Range(r.xMin, r.xMax), r.yMax + Random.Range(0f, 500f)), new Vector2(Random.Range(-90f, 90f), -Random.Range(200f, 520f)), Random.Range(18f, 38f), Random.Range(1.8f, 3.2f), 160, 0.2f, Random.Range(-360f, 360f));
        }

        /// <summary>Тряска: элемент возвращается ровно на место.</summary>
        public void Shake(RectTransform r, float amp, float dur = 0.3f) => StartCoroutine(DoShake(r, amp, dur));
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
            var im = Temp("Decal", Art.Get(path) ?? Ui.Shock, Color.white, at, Vector2.one * size, Random.Range(0f, 360f));
            Tween(im, life, t => { im.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1, Ease.Out(Mathf.Min(1, t * 6))); im.color = Fade(Color.white, Mathf.Min(1, (1 - t) * 2)); }, () => Give(spareFlat, im));
        }

        static readonly string[] Tongues = { "Kit/Fx/flame1", "Kit/Fx/flame2" };

        /// <summary>Клетка горит: два языка пламени пляшут вразнобой, вверх летят искры и дым.</summary>
        public void Flame(Vector2 at, float size, float life, float delay)
        {
            for (int i = 0; i < Tongues.Length; i++)
            {
                var im = Temp("Flame", Art.Get(Tongues[i]) ?? Ui.Glow, Color.clear, at, Vector2.one * size * (i == 0 ? 1 : 0.78f)); var r = im.rectTransform;
                float phase = Random.Range(0f, 6f), side = i == 0 ? -0.08f : 0.16f, acc = 0; bool sparks = i == 0;
                Tween(im, life, t =>
                {
                    float grow = Ease.Out(Mathf.Min(1, t * 5)) * Mathf.Min(1, (1 - t) * 3.5f), beat = Mathf.Sin(phase + t * life * 23);
                    r.localScale = new Vector3((1 - 0.1f * beat) * Mathf.Lerp(0.6f, 1, grow), (1 + 0.16f * beat) * grow, 1); r.localRotation = Quaternion.Euler(0, 0, 7 * Mathf.Sin(phase * 2 + t * life * 15));
                    r.anchoredPosition = at + new Vector2(side * size, (grow - 1) * size * 0.4f); im.color = Fade(Color.white, Mathf.Min(1, (1 - t) * 4));
                    if (sparks && (acc += Time.deltaTime) > 0.07f) { acc = 0; Ember(at, size * 0.4f); if (t > 0.5f) Emit(Ui.Glow, new Color(0.16f, 0.13f, 0.12f, 0.5f), at + Vector2.up * size * 0.3f, new Vector2(Random.Range(-30f, 30f), 150), size * 0.6f, 0.6f, grow: true); }
                }, () => Give(spareFlat, im), delay);
            }
        }

        static readonly string[] Surges = { "Kit/Fx/vine", "Kit/Fx/spikes", null, "Kit/Fx/wave", "Kit/Fx/nova" }; // по стихиям; огонь горит языками

        /// <summary>Волна стихии прошла через клетку: из неё вырастают побеги, каменные шипы, пламя, гребень воды или звёздная вспышка.</summary>
        public void Surge(Vector2 at, int elem, float size, float life, float delay)
        {
            if (elem == Rune.Flame) { Flame(at, size, life, delay); return; }
            if (elem < 0 || elem >= Surges.Length) return;
            var im = Temp("Surge", Art.Get(Surges[elem]) ?? Ui.Glow, Color.clear, at, Vector2.one * size); var r = im.rectTransform; bool star = elem == Rune.Star, water = elem == Rune.Water;
            Tween(im, life, t =>
            {
                float rise = t < 0.3f ? Ease.Out(t / 0.3f) * 1.12f : Mathf.Lerp(1.12f, 1, (t - 0.3f) * 4), fall = Mathf.Clamp01((t - 0.6f) / 0.4f), k = rise * (1 - 0.7f * fall * fall);
                r.localScale = star ? Vector3.one * k : new Vector3(Mathf.Lerp(0.7f, 1, rise), k, 1);
                r.localRotation = Quaternion.Euler(0, 0, star ? 110 * t : elem == Rune.Leaf ? 9 * Mathf.Sin(t * 12) : 0);
                r.anchoredPosition = at + new Vector2(water ? size * 0.35f * (t - 0.3f) : 0, star ? 0 : (k - 1) * size * 0.42f); // растёт от низа клетки
                im.color = Fade(Color.white, 1 - fall);
            }, () => Give(spareFlat, im), delay);
        }

        public void Ember(Vector2 at, float spread) =>
            Emit(Ui.Spark, Color.Lerp(new Color(1, 0.45f, 0.1f), new Color(1, 0.9f, 0.4f), Random.value), at + Random.insideUnitCircle * spread, new Vector2(Random.Range(-70f, 70f), Random.Range(160f, 380f)), Random.Range(14f, 30f), Random.Range(0.35f, 0.7f), -80, 1);

        /// <summary>Порыв ветра: светлая полоска и листок летят по кругу.</summary>
        public void Gust(Vector2 center, float radius)
        {
            var arm = Random.insideUnitCircle.normalized; var along = new Vector2(arm.y, -arm.x);
            Emit(Ui.Glow, new Color(0.8f, 0.95f, 1, 0.55f), center + arm * radius, along * 520 - arm * 160, Random.Range(26f, 60f), 0.4f);
            Emit(Elem.Shape(Rune.Leaf), Elem.Any(Rune.Leaf), center + arm * radius * 0.8f, along * 430 - arm * 120, Random.Range(18f, 28f), 0.55f, 0, 0.6f, 500);
        }

        public static Color Fade(Color c, float a) { c.a *= a; return c; }
    }
}
