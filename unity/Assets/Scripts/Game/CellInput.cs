using UnityEngine;
using UnityEngine.EventSystems;

namespace Keepers.Game
{
    /// <summary>Свайп, тап или прицел бустера по клетке доски. Свайп короче порога считается тапом.</summary>
    public sealed class CellInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        public int x, y;
        public BattleView view;
        bool swiped;

        public void OnPointerDown(PointerEventData e) { swiped = false; if (view.Aiming) view.OnAim(x, y); }

        public void OnDrag(PointerEventData e)
        {
            if (!view.Aiming) { Swipe(e); return; }
            var over = e.pointerCurrentRaycast.gameObject; // прицел идёт за пальцем
            if (over != null && over.TryGetComponent<CellInput>(out var cell)) view.OnAim(cell.x, cell.y); else view.OnAimOut();
        }

        void Swipe(PointerEventData e)
        {
            if (swiped) return;
            var d = e.position - e.pressPosition;
            float min = Screen.height * 0.025f;
            if (d.magnitude < min) return;
            swiped = true;
            int dx = 0, dy = 0;
            if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) dx = d.x > 0 ? 1 : -1; else dy = d.y > 0 ? -1 : 1; // y доски растёт вниз
            view.OnSwipe(x, y, dx, dy);
        }

        // Быстрый взмах на слабом телефоне может уместиться в один кадр: досчитываем его при отпускании.
        public void OnPointerUp(PointerEventData e) { if (view.Aiming) { view.OnAimEnd(); return; } Swipe(e); if (!swiped) view.OnTap(x, y); }
    }
}
