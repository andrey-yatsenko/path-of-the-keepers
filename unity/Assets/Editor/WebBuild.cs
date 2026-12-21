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
            // Gzip с распаковкой в загрузчике работает на любом хостинге, даже без настройки заголовков.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);

            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = dir, target = BuildTarget.WebGL, options = BuildOptions.None });
            AssetDatabase.SaveAssets();
            Debug.Log($"WEBBUILD {r.summary.result}, ошибок {r.summary.totalErrors}, {r.summary.totalSize / 1048576f:0.0} МБ, {r.summary.totalTime:mm\\:ss}");
            return r.summary.result == BuildResult.Succeeded;
        }
    }
}
