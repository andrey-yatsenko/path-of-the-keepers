using UnityEngine;

namespace Keepers.Game
{
    /// <summary>Тропа, нарисованная на карте главы: ломаная по её середине. Уровни стоят на ней через равные отрезки.</summary>
    public sealed class Trail
    {
        const float FirstLevel = 475; // от начала тропы до первого уровня: здесь стоит дом

        readonly Vector2[] points;
        readonly float[] reach; // длина тропы от начала до точки

        /// <param name="shares">Точки тропы в долях картинки: x слева, y снизу.</param>
        /// <param name="toMap">Доли картинки в координаты карты.</param>
        public Trail(float[][] shares, System.Func<Vector2, Vector2> toMap)
        {
            points = System.Array.ConvertAll(shares, s => toMap(new Vector2(s[0], s[1])));
            reach = new float[points.Length];
            for (int i = 1; i < points.Length; i++) reach[i] = reach[i - 1] + Vector2.Distance(points[i - 1], points[i]);
        }

        public Vector2 Start => points[0];

        public Vector2 Level(int i, int count) => At(Mathf.Lerp(FirstLevel, reach[reach.Length - 1], (float)i / Mathf.Max(1, count - 1)));

        Vector2 At(float d)
        {
            int k = 1; while (k < points.Length - 1 && reach[k] < d) k++;
            return Vector2.Lerp(points[k - 1], points[k], Mathf.InverseLerp(reach[k - 1], reach[k], d));
        }
    }
}
