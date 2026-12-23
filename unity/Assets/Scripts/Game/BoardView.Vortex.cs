using System.Collections.Generic;
using Keepers.Core;
using UnityEngine;

namespace Keepers.Game
{
    /// <summary>Перемешивание: руны срываются с мест, закручиваются воронкой в середину доски, и оттуда вылетает новый расклад.</summary>
    public sealed partial class BoardView
    {
        /// <summary>Середина не ждёт край: дальние руны срываются первыми, а на места садятся последними.</summary>
        const float VortexLag = 0.7f;
        const float VortexTurn = 300, VortexPull = 0.94f, VortexShrink = 0.62f, VortexLift = 0.22f, RuneTilt = 0.6f;

        float vortex, vortexSide = 1;

        /// <summary>Отрывает от доски руны, которых нет в новом раскладе. Спецруны и помехи остаются на местах.</summary>
        public void Loosen(Snapshot next)
        {
            var stay = new HashSet<int>();
            foreach (var t in next.board) if (t != null) stay.Add(t.id);
            foreach (var v in tiles.Values)
            {
                v.loose = !stay.Contains(v.id);
                if (v.loose) v.rt.SetAsLastSibling();
            }
        }

        /// <param name="power">0 — руны на местах, 1 — все в середине воронки.</param>
        /// <param name="opening">Воронка раскрывается: крутится в ту же сторону, но наружу.</param>
        public void Vortex(float power, bool opening) { vortex = power; vortexSide = opening ? 1 : -1; }

        void Spin(TileView v, ref Vector2 off, ref Vector3 size, ref float tilt)
        {
            var arm = new Vector2(v.x - (W - 1) / 2f, (H - 1) / 2f - v.y);
            float far = arm.magnitude / (new Vector2(W - 1, H - 1).magnitude / 2);
            float k = Mathf.Clamp01(vortex * (1 + VortexLag) - VortexLag * (1 - far)), pull = Ease.InOut(k);
            if (k <= 0 && vortexSide > 0) { v.loose = false; v.land = 0; return; } // села на место: приседает, как после падения
            float turn = vortexSide * VortexTurn * pull;
            off += (Vector2)(Quaternion.Euler(0, 0, turn) * arm) * (1 - VortexPull * pull) - arm;
            size *= 1 - VortexShrink * pull + VortexLift * Mathf.Sin(k * Mathf.PI);
            tilt = turn * RuneTilt;
        }
    }
}
