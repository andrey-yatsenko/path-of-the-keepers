using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Keepers.EditorTools
{
    /// <summary>
    /// Проект Xcode для iPhone. Нужен модуль iOS Build Support для этой версии Unity. Из консоли:
    /// Unity -batchmode -quit -projectPath … -buildTarget iOS -executeMethod Keepers.EditorTools.IosBuild.Run -out папка [-device]
    /// Без -device собирает для симулятора: там не нужна подпись Apple. Команду разработчика в проект не пишем: репозиторий открытый.
    /// </summary>
    public static class IosBuild
    {
        const string Scene = "Assets/Scenes/Main.unity", BundleId = "com.keepers.path";

        [MenuItem("Keepers/Build iOS (Simulator)")]
        static void Menu() => Build("Builds/iOS", false);

        public static void Run()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-out");
            bool ok = Build(i >= 0 && i + 1 < a.Length ? a[i + 1] : "Builds/iOS", System.Array.IndexOf(a, "-device") >= 0);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Build(string dir, bool device)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                Debug.LogError("IOSBUILD нет модуля iOS Build Support: Unity Hub → Installs → Add modules");
                return false;
            }
            if (!File.Exists(Scene))
            {
                Directory.CreateDirectory("Assets/Scenes");
                EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), Scene);
            }
            PlayerSettings.productName = "Path of the Keepers";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.iOS.sdkVersion = device ? iOSSdkVersion.DeviceSDK : iOSSdkVersion.SimulatorSDK;
            PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = dir, target = BuildTarget.iOS, targetGroup = BuildTargetGroup.iOS, options = BuildOptions.None });
            Debug.Log($"IOSBUILD {r.summary.result}, ошибок {r.summary.totalErrors}, {r.summary.totalTime:mm\\:ss}");
            return r.summary.result == BuildResult.Succeeded;
        }
    }
}
