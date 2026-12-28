using Keepers.Core;
using UnityEngine;
using UnityEngine.UI;
using static Keepers.Game.Palette;

namespace Keepers.Game
{
    /// <summary>Обучение без окон: лапа показывает ход прямо на доске или стучит по герою, на сцене — одна короткая фраза.</summary>
    public sealed partial class BattleView
    {
        const float PawLoop = 1.5f, PawSize = 1.15f, PhraseTime = 14; // PawSize — в клетках доски
        const int FirstLessonMoves = 2; // самый первый ход показываем дважды: второй раз игрок уже повторяет сам

        string lesson; int lessonMoves; Image paw; Component pawFrom, pawTo; float pawT;

        /// <summary>Уровень учит новому короткой фразой, а не окном. Полный текст остаётся по нажатию на врага.</summary>
        void StartLesson(JObject teach)
        {
            lesson = (string)teach["hand"]; lessonMoves = lesson == Lesson.Match ? FirstLessonMoves : 1;
            Later(0.5f, () => Say((string)teach["short"], PhraseTime));
        }

        void StopLesson() { lesson = null; HidePaw(); }

        /// <summary>Доска ждёт хода: если урок не окончен, лапа показывает, что сделать.</summary>
        void ShowLesson()
        {
            if (lesson == null || b.status != "play") return;
            if (lesson == Lesson.Hero && heroes.Find(h => h.ready) is HeroCard ready) { ShowPaw(ready.card, ready.card); return; }
            if (lessonMoves > 0 && Lesson.Move(b, lesson) is (Cell from, Cell to)) ShowPaw(board.CellAt(from.x, from.y), board.CellAt(to.x, to.y));
        }

        /// <summary>Игрок сделал ход сам.</summary>
        void LessonMoved()
        {
            if (lesson == null) return;
            HidePaw(); lessonMoves--;
            if (lessonMoves <= 0 && lesson != Lesson.Hero) { lesson = null; ClearNotes(); }
        }

        void ShowPaw(Component from, Component to)
        {
            if (paw == null) { paw = Ui.Img("Paw", vfx.transform, Color.white).Alone(); Art.Set(paw, "Icons/paw", Ui.Circle, Gold); paw.preserveAspect = true; paw.rectTransform.pivot = new Vector2(0.4f, 0.85f); }
            pawFrom = from; pawTo = to; pawT = 0; paw.gameObject.SetActive(true); TickPaw(0);
        }

        void HidePaw() { if (paw != null) paw.gameObject.SetActive(false); }

        /// <summary>Лапа опускается на руну, ведёт её к соседней и поднимается. На карточке героя просто нажимает.</summary>
        void TickPaw(float dt)
        {
            if (paw == null || !paw.gameObject.activeSelf) return;
            paw.enabled = !Overlay; // поверх открытого окна лапе делать нечего
            pawT = Mathf.Repeat(pawT + dt / PawLoop, 1);
            float press = Mathf.Clamp01(pawT * 5) * Mathf.Clamp01((1 - pawT) * 5), slide = Ease.InOut(Mathf.Clamp01((pawT - 0.25f) / 0.4f));
            var r = paw.rectTransform; r.sizeDelta = Vector2.one * (board.CellSize * PawSize);
            r.anchoredPosition = Vector2.Lerp(vfx.At(pawFrom), vfx.At(pawTo), slide);
            r.localScale = Vector3.one * Mathf.Lerp(1.3f, 1, press); paw.color = new Color(1, 1, 1, press);
        }
    }
}
