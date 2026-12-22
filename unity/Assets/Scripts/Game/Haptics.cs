namespace Keepers.Game
{
    /// <summary>Отклик в руке на iPhone. На других платформах ничего не делает.</summary>
    static class Haptics
    {
        public static void Light() => Play(0);
        public static void Medium() => Play(1);
        public static void Heavy() => Play(2);

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void KeepersHaptic(int style);
        public static readonly bool Supported = true;
        static void Play(int style) { if (Options.Haptics.On) KeepersHaptic(style); }
#else
        public static readonly bool Supported = false;
        static void Play(int style) { }
#endif
    }
}
