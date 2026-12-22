using UnityEngine;

namespace Keepers.Game
{
    /// <summary>Настройки удобства, которые помнит само устройство, а не прохождение.</summary>
    static class Options
    {
        /// <summary>Вибрация в руке.</summary>
        public static readonly Flag Haptics = new Flag("keepers.haptics", true);
        /// <summary>Полная тряска и вспышки. Выключено — экран стоит спокойно: для тех, кого укачивает или кому режет глаза.</summary>
        public static readonly Flag Shaking = new Flag("keepers.shaking", true);

        public sealed class Flag
        {
            readonly string key; readonly bool first; bool? on;
            public Flag(string key, bool first) { this.key = key; this.first = first; }
            public bool On
            {
                get => on ?? (on = PlayerPrefs.GetInt(key, first ? 1 : 0) == 1).Value;
                set { on = value; PlayerPrefs.SetInt(key, value ? 1 : 0); PlayerPrefs.Save(); }
            }
        }
    }
}
