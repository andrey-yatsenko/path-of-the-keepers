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
    /// Показывает кадры истории по очереди: картинка оживает, камера доезжает до главного, и появляется фраза.
    /// Нажатие, пока камера едет, сразу ставит её на место; следующее — новый кадр.
    /// </summary>
    sealed class StoryScene
    {
        const float FadeTime = 0.5f, TapPause = 0.25f;
        const int TextSize = 60;

        readonly RectTransform stage; readonly List<StoryFrame> frames; readonly Vfx vfx; readonly Action click, done; readonly Action<string> greet;
        readonly Text caption, hint;
        StoryPicture picture; int at = -1; float tapped; bool told, over;

        /// <param name="stage">Весь экран: на нём картинки.</param>
        /// <param name="column">Безопасная зона: на ней фраза и кнопка.</param>
        /// <param name="greet">Подать голос героя.</param>
        public StoryScene(RectTransform stage, RectTransform column, List<StoryFrame> frames, Vfx vfx, Action click, Action<string> greet, Action done)
        {
            this.stage = stage; this.frames = frames; this.vfx = vfx; this.click = click; this.greet = greet; this.done = done;
            Ui.Img("Back", stage, StoryPicture.Backdrop).rectTransform.Place(0, 0, 1, 1);
            float side = StoryPicture.WidthOn(stage) / stage.rect.width / 2; // приблизившись, картинка шире своей колонки: лишнее закрывают поля
            if (side < 0.5f) { Curtain(0, 0.5f - side); Curtain(0.5f + side, 1); }
            Ui.Img("Dusk", column.parent, new Color(0.02f, 0.03f, 0.05f, 0.9f), Ui.FadeUp).rectTransform.Place(0, -0.05f, 1, 0.34f);
            var touch = Ui.Img("Touch", column.parent, Color.clear); touch.rectTransform.Place(0, 0, 1, 1);
            Clickable(touch, Tap).transition = Selectable.Transition.None;
            column.SetAsLastSibling();

            caption = Ui.Label("Caption", column, "", TextSize, Cream).Shade(4); caption.Bold(); caption.rectTransform.Place(0.07f, 0.085f, 0.93f, 0.215f);
            hint = Ui.Label("Hint", column, Loc.T("ui.tap.next"), 28, Soft).Shade(); hint.rectTransform.Place(0.1f, 0.03f, 0.9f, 0.075f);

            var skip = Ui.Kit("Skip", column, "btn_wood", 84); skip.rectTransform.Place(0.66f, 0.925f, 0.97f, 0.97f); Clickable(skip, Finish);
            var label = Ui.Label("T", skip.transform, Loc.T("ui.skip"), 32, Cream).Shade(); label.Bold(); label.rectTransform.Place(0, 0, 1, 1); label.Inside();
            Next();
        }

        void Curtain(float x0, float x1) => Ui.Img("Curtain", stage.parent, StoryPicture.Backdrop).rectTransform.Place(x0, 0, x1, 1);

        void Tap()
        {
            if (Time.unscaledTime - tapped < TapPause) return; // случайное двойное касание не съедает кадр
            tapped = Time.unscaledTime; click();
            if (told) Next(); else picture.Arrive();
        }

        void Next()
        {
            if (++at >= frames.Count) { Finish(); return; }
            var last = picture; told = false; caption.enabled = hint.enabled = false;
            picture = new StoryPicture(stage, frames[at], vfx, Tell);
            picture.FadeIn(FadeTime, () => last?.Drop());
            if (frames[at].voice != null) greet(frames[at].voice);
        }

        /// <summary>Камера на месте: появляется фраза.</summary>
        void Tell()
        {
            told = true; caption.text = frames[at].text ?? ""; caption.enabled = hint.enabled = true;
            vfx.Tween(caption, FadeTime, t => { caption.color = Vfx.Fade(Cream, t); hint.color = Vfx.Fade(Soft, t); });
        }

        void Finish()
        {
            if (over) return;
            over = true; done();
            foreach (var frame in frames) Art.Forget(StoryPicture.Path(frame));
            vfx.After(0.01f, Art.Sweep); // сам экран Unity удалит в конце кадра
        }
    }
}
