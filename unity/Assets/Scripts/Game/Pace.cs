using UnityEngine;

namespace Keepers.Game
{
    /// <summary>
    /// Частота кадров на телефоне. Пока что-то движется или экран трогают — 120 (экран на 60 Гц сам ограничит до 60),
    /// в покое 60, а если игрок задумался — 30: картинка почти стоит, и батарея отдыхает.
    /// </summary>
    public sealed class Pace : MonoBehaviour
    {
        const int Fast = 120, Calm = 60, Slow = 30;
        const float Tail = 1.2f, Thinking = 8; // столько секунд после касания ещё едет прокрутка; через столько покоя частота падает

        static float until; int asked;

        /// <summary>Ближайшие секунды на экране будет движение.</summary>
        public static void Move(float seconds = Tail) => until = Mathf.Max(until, Time.unscaledTime + seconds);

        void Update()
        {
            if (Input.GetMouseButton(0) || Input.touchCount > 0) Move();
            float still = Time.unscaledTime - until;
            int want = still < 0 ? Fast : still < Thinking ? Calm : Slow;
            // Сравниваем со своим прошлым выбором, а не с targetFrameRate: его снижает сама Unity, когда телефон горячий.
            if (asked != want) Application.targetFrameRate = asked = want;
        }
    }
}
