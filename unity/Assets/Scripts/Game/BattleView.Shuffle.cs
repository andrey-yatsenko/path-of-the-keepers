using System;
using System.Collections;
using UnityEngine;
using static Keepers.Game.Palette;

namespace Keepers.Game
{
    /// <summary>Показ перемешивания доски: ветер, воронка, вспышка и новый расклад.</summary>
    public sealed partial class BattleView
    {
        const float GatherTime = 0.8f, ScatterTime = 0.75f, WindStep = 0.022f;
        static readonly Color Wind = new Color(0.8f, 0.95f, 1);

        /// <param name="along">Что ещё движется, пока руны слетаются (Посох крутится над доской).</param>
        IEnumerator Reshuffle(Action<float> along = null)
        {
            shuffles = b.shuffles;
            var next = b.TakeSnapshot(); var at = BoardCenter; float cell = board.CellSize, puff = 0;
            void Blow(float widest)
            {
                if ((puff += Time.deltaTime) < WindStep) return;
                puff = 0; vfx.Gust(at, cell * UnityEngine.Random.Range(0.6f, widest));
            }

            Pace.Move(GatherTime + ScatterTime); Deselect();
            board.Loosen(next); sfx.Play("gust"); Haptics.Medium();
            yield return Over(GatherTime, t => { board.Vortex(t, false); Blow(Mathf.Lerp(4.2f, 1.4f, t)); along?.Invoke(t); });

            sfx.Play("star"); Haptics.Heavy(); vfx.Shake(boardFrame, 10);
            vfx.Shock(at, Gold, 700); vfx.Shock(at, Wind, 1150); vfx.Glint(at, cell * 3);
            for (int element = 0; element < Core.Rune.Count; element++) vfx.Burst(at, element, 6, 1.6f);
            board.Show(next, BoardView.Move.Scatter);
            yield return Over(ScatterTime, t => { board.Vortex(1 - t, true); Blow(Mathf.Lerp(1.4f, 4.2f, t)); });
            board.Vortex(0, true); sfx.Play("land"); Haptics.Light();
        }
    }
}
