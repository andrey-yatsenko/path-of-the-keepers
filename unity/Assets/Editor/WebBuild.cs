using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Keepers.EditorTools
{
    /// <summary>
    /// Сборка для браузера: меню Keepers → Build Web или из консоли
    /// Unity -batchmode -quit -projectPath … -buildTarget WebGL -executeMethod Keepers.EditorTools.WebBuild.Run -out папка
    /// Для публикации собираем из копии проекта с Packages/manifest.json из Tools~/web-manifest.json: без пакета MCP,
    /// который нужен только редактору, но добавляет в игру модули на несколько мегабайт.
    /// </summary>
    public static class WebBuild
    {
        const string Scene = "Assets/Scenes/Main.unity";

        [MenuItem("Keepers/Build Web")]
        static void Menu() => Build("Builds/Web");

        public static void Run()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-out");
            bool ok = Build(i >= 0 && i + 1 < a.Length ? a[i + 1] : "Builds/Web");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Вписывает в страницу размеры файлов, чтобы полоса загрузки показывала честные проценты.</summary>
        static void WriteSizes(string dir)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var f in Directory.GetFiles(Path.Combine(dir, "Build"))) parts.Add($"'Build/{Path.GetFileName(f)}': {new FileInfo(f).Length}");
            string page = Path.Combine(dir, "index.html"), html = File.ReadAllText(page);
            File.WriteAllText(page, html.Replace("/*SIZES*/{}", "{ " + string.Join(", ", parts) + " }"));
        }

        static bool Build(string dir)
        {
            if (!File.Exists(Scene))
            {
                Directory.CreateDirectory("Assets/Scenes");
                // Сцена пустая: игру собирает GameBoot.
                EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), Scene);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            PlayerSettings.productName = "Path of the Keepers";
            PlayerSettings.SplashScreen.show = false; // меньше ждать до игры
            PlayerSettings.WebGL.template = "PROJECT:Keepers";
            PlayerSettings.SplashScreen.showUnityLogo = false; // иначе в игру попадает картинка логотипа на 2,7 МБ
            // Замеры в режиме «телефон, 4G»: Brotli с распаковкой на JavaScript — 8,9 с до титула, несжатые файлы со сжатием
            // самого GitHub Pages — 10,3 с. Свои заголовки GitHub Pages ставить не даёт, поэтому распаковщик вшит в загрузчик.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.dataCaching = true;
            // Меньше кода — быстрее загрузка: вырезаем всё неиспользуемое и оптимизируем на размер.
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.WebGL, Il2CppCompilerConfiguration.Master);
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);

            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = dir, target = BuildTarget.WebGL, options = BuildOptions.None });
            AssetDatabase.SaveAssets();
            Debug.Log($"WEBBUILD {r.summary.result}, ошибок {r.summary.totalErrors}, {r.summary.totalSize / 1048576f:0.0} МБ, {r.summary.totalTime:mm\\:ss}");
            if (r.summary.result == BuildResult.Succeeded) WriteSizes(dir);
            return r.summary.result == BuildResult.Succeeded;
        }
    }
}
