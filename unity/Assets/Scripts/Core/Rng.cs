using System;
using System.Collections.Generic;

namespace Keepers.Core
{
    /// <summary>
    /// Детерминированный генератор mulberry32 — бит в бит как Rng в prototype/core.js,
    /// чтобы бои с одним сидом шли одинаково в браузере и в Unity (на этом стоят тесты паритета).
    /// </summary>
    public sealed class Rng
    {
        int a;

        public Rng(long seed)
        {
            uint s = unchecked((uint)seed);
            a = unchecked((int)(s == 0 ? 1u : s));
        }

        public static Rng FromTime() => new Rng(DateTime.UtcNow.Ticks / 10000);

        public double Next()
        {
            unchecked
            {
                a = a + 0x6D2B79F5;
                int t = Imul(a ^ (int)((uint)a >> 15), 1 | a);
                t = (t + Imul(t ^ (int)((uint)t >> 7), 61 | t)) ^ t;
                uint r = (uint)(t ^ (int)((uint)t >> 14));
                return r / 4294967296.0;
            }
        }

        static int Imul(int x, int y) => unchecked(x * y);

        public int Int(int n) => (int)Math.Floor(Next() * n);

        public T Pick<T>(IList<T> list) => list[Int(list.Count)];

        public List<T> Shuffle<T>(IList<T> list)
        {
            var b = new List<T>(list);
            for (int i = b.Count - 1; i > 0; i--)
            {
                int j = Int(i + 1);
                (b[i], b[j]) = (b[j], b[i]);
            }
            return b;
        }
    }

    /// <summary>Округление как Math.round в JS (половина — вверх), а не банковское из .NET.</summary>
    public static class JsMath
    {
        public static int Round(double x) => (int)Math.Floor(x + 0.5);
        public static int Ceil(double x) => (int)Math.Ceiling(x);
    }
}
