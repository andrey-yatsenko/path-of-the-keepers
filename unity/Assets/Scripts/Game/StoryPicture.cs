using System;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using Random = UnityEngine.Random;

namespace Keepers.Game
{
    /// <summary>
    /// Один кадр истории. По картинке едет камера, а дыхание, хвосты, свет огня и туман рисует шейдер Art/Fx/Living:
    /// процессору остаётся только камера и искры.
    /// </summary>
    sealed class StoryPicture
    {
        const float Width = 1080, Height = 1920, WidestShare = 0.75f, HoldTime = 0.9f, ReadTime = 2.6f, PanTime = 2.8f, Endless = 600, CinderStep = 0.16f;
        const int MaxMoves = 6, MaxFires = 3; // столько же в шейдере
        const int NoteSize = 100;
        const float NoteSide = 500; // записка верстается крупно и уменьшается вместе с картинкой
        static readonly int Area = Shader.PropertyToID("_Area"), Push = Shader.PropertyToID("_Push"), Fire = Shader.PropertyToID("_Fire"), Mist = Shader.PropertyToID("_Mist");
        public static readonly Color Backdrop = new Color(0.02f, 0.03f, 0.05f);
        static Shader living;

        readonly Image image; readonly RectTransform rect; readonly CanvasGroup group; readonly Material material; readonly StoryFrame frame; readonly Vfx vfx; readonly Action arrived;
        readonly Vector2 view; float cinders; bool there;

        /// <summary>Ширина кадра на этом экране. На широком он остаётся колонкой: иначе от высокой картинки видна только полоса.</summary>
        public static float WidthOn(RectTransform stage) => Mathf.Min(stage.rect.width, stage.rect.height * WidestShare);
        public static string Path(StoryFrame frame) => "Story/" + frame.art;

        /// <param name="arrived">Камера доехала.</param>
        public StoryPicture(RectTransform stage, StoryFrame frame, Vfx vfx, Action arrived)
        {
            this.frame = frame; this.vfx = vfx; this.arrived = arrived;
            var window = Ui.Rect("Window", stage).Place(0, 0, 1, 1); view = new Vector2(WidthOn(stage), stage.rect.height);
            group = window.gameObject.AddComponent<CanvasGroup>();

            image = Ui.Img("Picture", window, Color.white).Alone(); rect = image.rectTransform;
            Art.Set(image, Path(frame), null, new Color(0.07f, 0.12f, 0.09f));
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one / 2; rect.sizeDelta = new Vector2(Width, Height) * (view.x / Width);
            Ui.Img("Edge", rect, Backdrop, Ui.FadeUp).rectTransform.Place(0, -0.002f, 1, 0.14f); // низ картинки растворяется в тёмном поле под фразой
            if (living == null) living = Resources.Load<Shader>("Art/Fx/Living");
            image.material = material = new Material(living); Paint();
            if (frame.note != null) Note();
            Move();
        }

        void Paint()
        {
            Vector4[] area = new Vector4[MaxMoves], push = new Vector4[MaxMoves], fire = new Vector4[MaxFires];
            for (int i = 0; i < MaxMoves; i++) area[i] = new Vector4(0, 0, 1, 1);
            for (int i = 0; i < MaxFires; i++) fire[i] = new Vector4(0, 0, 1, 0);
            for (int i = 0; i < frame.moves.Length; i++)
            {
                var m = frame.moves[i];
                area[i] = new Vector4(m[0], m[1], m[2], m[3]); push[i] = new Vector4(m[4], m[5], m[6], i * 1.7f); // у каждого своя фаза
            }
            for (int i = 0; i < frame.fires.Length; i++) { var f = frame.fires[i]; fire[i] = new Vector4(f[0], f[1], f[2], 1); }
            material.SetVectorArray(Area, area); material.SetVectorArray(Push, push); material.SetVectorArray(Fire, fire);
            material.SetVector(Mist, frame.mist == null ? new Vector4(0, 1, 0, 0) : new Vector4(frame.mist[0], frame.mist[1], frame.mist[2], 0));
        }

        /// <summary>Текст записки живой: на каждом языке свой.</summary>
        void Note()
        {
            var at = frame.noteAt; var text = Ui.Label("Note", rect, frame.note, NoteSize, Ink); text.Bold(); Ui.SameSize(new[] { text }, NoteSide, NoteSize);
            var r = text.rectTransform; r.anchorMin = r.anchorMax = new Vector2(at[0], at[1]); r.sizeDelta = Vector2.one * NoteSide;
            r.localRotation = Quaternion.Euler(0, 0, at[3]); r.localScale = Vector3.one * (at[2] * rect.sizeDelta.x / NoteSide);
        }

        void Move()
        {
            float hold = frame.note != null ? ReadTime : HoldTime;
            Look(0); Pace.Move(hold + PanTime);
            vfx.Tween(rect, PanTime, t => { if (!there) Look(Ease.InOut(t)); }, Arrive, hold);
            if (frame.fires.Length > 0) vfx.Tween(rect, Endless, _ => Cinders());
        }

        /// <summary>Камера сразу на месте.</summary>
        public void Arrive()
        {
            if (there) return;
            there = true; Look(1); arrived();
        }

        /// <summary>
        /// Ставит точку картинки в середину экрана, но не показывает её край. Экран телефона выше картинки:
        /// когда она видна целиком, она прижата к верху, а фраза стоит под ней и никого не закрывает.
        /// </summary>
        void Look(float k)
        {
            float zoom = Mathf.Lerp(frame.from[2], frame.to[2], k); var size = rect.sizeDelta * zoom; var room = (size - view) / 2;
            var to = new Vector2((0.5f - Mathf.Lerp(frame.from[0], frame.to[0], k)) * size.x, (0.5f - Mathf.Lerp(frame.from[1], frame.to[1], k)) * size.y);
            rect.localScale = Vector3.one * zoom;
            rect.anchoredPosition = new Vector2(Mathf.Clamp(to.x, -room.x, room.x), room.y < 0 ? -room.y : Mathf.Clamp(to.y, -room.y, room.y));
        }

        /// <summary>Первый огонь кадра — настоящий: над ним летят искры. Остальные только светят.</summary>
        void Cinders()
        {
            if ((cinders += Time.deltaTime) < CinderStep) return;
            cinders = 0; var fire = frame.fires[0]; var size = rect.rect.size;
            vfx.Cinder(vfx.At(rect) + Vector2.Scale(new Vector2(fire[0] - 0.5f, fire[1] - 0.5f), size) * rect.localScale.x, fire[2] * size.x * rect.localScale.x * 0.12f);
        }

        public void FadeIn(float time, Action done) => vfx.Tween(rect, time, t => group.alpha = t, done);

        public void Drop() => UnityEngine.Object.Destroy(rect.parent.gameObject);
    }
}
