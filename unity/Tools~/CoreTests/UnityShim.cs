using System.IO;
using System.Runtime.CompilerServices;

namespace UnityEngine
{
    /// <summary>Минимум UnityEngine для тестов вне Unity: ресурсы читаются прямо из Assets/Resources.</summary>
    public class TextAsset { public string text; }

    public static class Application
    {
        public static string dataPath => Path.GetFullPath(Path.Combine(Here(), "../../Assets"));
        static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file);
    }

    public static class Resources
    {
        public static T Load<T>(string path) where T : TextAsset, new()
        {
            string full = Path.Combine(Application.dataPath, "Resources", path);
            foreach (var ext in new[] { ".json", ".csv", ".txt" }) if (File.Exists(full + ext)) return new T { text = File.ReadAllText(full + ext) };
            return null;
        }
    }
}
