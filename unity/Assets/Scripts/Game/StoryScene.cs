using System;
using System.Collections.Generic;
using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;
using static Keepers.Game.Widgets;

namespace Keepers.Game
{
    /// <summary>
    /// Разговор на фоне места главы: портреты в ряд, под ними табличка с репликой.
    /// Герой появляется с первой своей репликой, говорящий крупнее и ярче остальных. Нажатие в любом месте — дальше.
    /// </summary>
    sealed class StoryScene
    {
        const float CastY = 0.53f, RowWidth = 1040, FaceSize = 420, Spread = FaceSize, Quiet = 0.78f, MoveTime = 0.3f, TapPause = 0.25f, LeaveTime = 1.6f, LeaveRise = 220;
        const int TextSize = 42;
        static readonly Color Dimmed = new Color(0.45f, 0.45f, 0.5f);

        sealed class Actor
        {
            public string who; public RectTransform holder; public Image face, ring;
        }

        readonly RectTransform column; readonly List<SceneLine> lines; readonly Func<string, string> nameOf; readonly Vfx vfx; readonly Action click, done; readonly Action<string> greet;
        readonly List<Actor> cast = new List<Actor>();
        readonly RectTransform table; readonly Text name, speech, narration;
        int at = -1; float shownAt; bool over;

        /// <param name="greet">Кто-то появился в сцене: подаёт голос.</param>
        public StoryScene(RectTransform column, List<SceneLine> lines, Func<string, string> nameOf, Vfx vfx, Action click, Action<string> greet, Action done)
        {
            this.column = column; this.lines = lines; this.nameOf = nameOf; this.vfx = vfx; this.click = click; this.greet = greet; this.done = done;
            var touch = Ui.Img("Touch", column.parent, Color.clear); touch.rectTransform.Place(0, 0, 1, 1); touch.transform.SetAsFirstSibling();
            Clickable(touch, Tap).transition = Selectable.Transition.None;

            table = Ui.Kit("Table", column, "btn_wood_dark", 150).rectTransform; table.Place(0.03f, 0.09f, 0.97f, 0.36f);
            name = Ui.Label("Name", table, "", 60, Gold).Shade(); name.Bold(); name.rectTransform.Place(0.08f, 0.74f, 0.92f, 0.93f);
            speech = Ui.Label("Speech", table, "", TextSize, Cream); speech.rectTransform.Place(0.08f, 0.2f, 0.92f, 0.73f);
            narration = Ui.Label("Narration", table, "", TextSize, Cream); narration.rectTransform.Place(0.08f, 0.2f, 0.92f, 0.92f);
            var hint = Ui.Label("Hint", table, Loc.T("ui.tap.next"), 28, Soft); hint.rectTransform.Place(0.08f, 0.06f, 0.92f, 0.2f);

            var skip = Ui.Kit("Skip", column, "btn_wood", 84); skip.rectTransform.Place(0.66f, 0.925f, 0.97f, 0.97f); Clickable(skip, Finish);
            var label = Ui.Label("T", skip.transform, Loc.T("ui.skip"), 32, Cream).Shade(); label.Bold(); label.rectTransform.Place(0, 0, 1, 1); label.Inside();
            Next();
        }

        /// <summary>Место главы во весь экран, книзу темнее, чтобы табличка не спорила с картинкой.</summary>
        public static void Backdrop(Transform parent, string art)
        {
            var back = Ui.Img("Bg", parent, Color.white); back.rectTransform.Place(0, 0, 1, 1); Art.Set(back, art, null, new Color(0.07f, 0.12f, 0.09f));
            var fit = back.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 1080f / 1920;
            Ui.Img("Dusk", parent, new Color(0.02f, 0.03f, 0.05f, 0.85f), Ui.FadeUp).rectTransform.Place(0, 0, 1, 0.75f);
        }

        void Tap()
        {
            if (Time.unscaledTime - shownAt < TapPause) return; // случайное двойное касание не съедает реплику
            click(); Next();
        }

        void Next()
        {
            if (++at >= lines.Count) { Finish(); return; }
            shownAt = Time.unscaledTime;
            var line = lines[at]; bool told = line.who == null;
            name.text = told ? "" : nameOf(line.who); speech.text = told ? "" : line.text; narration.text = told ? line.text : "";
            var shown = told ? narration : speech; var color = shown.color;
            vfx.Tween(shown, MoveTime, t => { color.a = t; shown.color = color; });
            if (cast.Find(a => a.who == line.leaves) is Actor gone) Leave(gone);
            if (!told && !cast.Exists(a => a.who == line.who)) cast.Add(Enter(line.who));
            Arrange(line.who);
        }

        Actor Enter(string who)
        {
            var actor = new Actor { who = who, face = Portrait(column, out var holder), holder = holder };
            Art.Set(actor.face, "Portraits/" + who, Ui.Circle, Gold);
            actor.ring = Ui.Img("Ring", holder, Gold, Ui.Ring); actor.ring.rectTransform.Place(0, 0, 1, 1);
            Square(holder, 0.5f, CastY, FaceSize); holder.localScale = Vector3.zero;
            greet(who);
            return actor;
        }

        /// <summary>Уходящий поднимается к свету и тает.</summary>
        void Leave(Actor actor)
        {
            cast.Remove(actor);
            var holder = actor.holder; var from = holder.anchoredPosition; var fade = holder.gameObject.AddComponent<CanvasGroup>();
            Pace.Move(LeaveTime);
            vfx.Tween(holder, LeaveTime, t => { holder.anchoredPosition = from + Vector2.up * (LeaveRise * Ease.InOut(t)); fade.alpha = 1 - t; }, () => UnityEngine.Object.Destroy(holder.gameObject));
        }

        /// <summary>Портреты расходятся по ряду; говорящий вырастает, остальные уходят в тень.</summary>
        void Arrange(string speaker)
        {
            Pace.Move(MoveTime);
            float step = Mathf.Min(Spread, RowWidth / Mathf.Max(1, cast.Count)), fit = step / Spread;
            for (int i = 0; i < cast.Count; i++)
            {
                var actor = cast[i]; var holder = actor.holder; bool speaks = actor.who == speaker;
                bool entering = holder.localScale == Vector3.zero;
                var to = new Vector2((i - (cast.Count - 1) / 2f) * step, 0); var from = entering ? to : holder.anchoredPosition;
                float size0 = holder.localScale.x, size1 = fit * (speaks ? 1 : Quiet);
                Color tint0 = actor.face.color, tint1 = speaks ? Color.white : Dimmed;
                vfx.Tween(holder, MoveTime, t =>
                {
                    float k = Ease.Out(t);
                    holder.anchoredPosition = Vector2.Lerp(from, to, k);
                    holder.localScale = Vector3.one * Mathf.LerpUnclamped(size0, size1, entering ? Ease.Back(t) : k);
                    actor.face.color = Color.Lerp(tint0, tint1, k); actor.ring.color = Gold * actor.face.color;
                });
            }
        }

        void Finish()
        {
            if (over) return;
            over = true; done();
        }
    }
}
