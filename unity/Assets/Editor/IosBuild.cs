using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Keepers.EditorTools
{
    /// <summary>
    /// Проект Xcode для iPhone. Нужен модуль iOS Build Support для этой версии Unity. Из консоли:
    /// Unity -batchmode -quit -projectPath … -buildTarget iOS -executeMethod Keepers.EditorTools.IosBuild.Run -out папка [-device] [-speedtest]
    /// -speedtest — отдельное приложение, которое само играет и меряет скорость (BattleView.SpeedTest.cs).
    /// Без -device собирает для симулятора: там не нужна подпись Apple. Команду разработчика в проект не пишем: репозиторий открытый.
    /// </summary>
    public static class IosBuild
    {
        const string Scene = "Assets/Scenes/Main.unity", BundleId = "com.keepers.path", ShortName = "Keepers", SpeedSuffix = ".speed", SpeedDefine = "KEEPERS_SPEEDTEST", Icon = "Assets/AppIcon/icon.png"; // ShortName — имя под иконкой: длинное iOS обрезает

        [MenuItem("Keepers/Build iOS (Simulator)")]
        static void Menu() => Build("Builds/iOS", false, false);

        public static void Run()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-out");
            bool Has(string key) => System.Array.IndexOf(a, key) >= 0;
            bool ok = Build(i >= 0 && i + 1 < a.Length ? a[i + 1] : "Builds/iOS", Has("-device"), Has("-speedtest"));
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Build(string dir, bool device, bool speedTest)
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
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, speedTest ? BundleId + SpeedSuffix : BundleId);
            PlayerSettings.enableFrameTimingStats = speedTest;
            PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.iOS.sdkVersion = device ? iOSSdkVersion.DeviceSDK : iOSSdkVersion.SimulatorSDK;
            PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Icon); // временная, рисует Tools~/art/app_icon.py
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any); else Debug.LogError("IOSBUILD нет иконки " + Icon);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene }, locationPathName = dir, target = BuildTarget.iOS, targetGroup = BuildTargetGroup.iOS, options = BuildOptions.None,
                extraScriptingDefines = speedTest ? new[] { SpeedDefine } : new string[0],
            });
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId); PlayerSettings.enableFrameTimingStats = false; // замер не должен остаться в настройках проекта
#if UNITY_IOS
            if (r.summary.result == BuildResult.Succeeded) Name(dir, speedTest ? ShortName + " тест" : ShortName);
#endif
            Debug.Log($"IOSBUILD {r.summary.result}, ошибок {r.summary.totalErrors}, {r.summary.totalTime:mm\\:ss}");
            return r.summary.result == BuildResult.Succeeded;
        }

#if UNITY_IOS
        /// <summary>Имя под иконкой, одно на всех языках, и список языков игры из strings.csv.</summary>
        static void Name(string dir, string name)
        {
            string path = Path.Combine(dir, "Info.plist");
            var plist = new UnityEditor.iOS.Xcode.PlistDocument(); plist.ReadFromFile(path);
            plist.root.SetString("CFBundleDisplayName", name);
            var langs = plist.root.CreateArray("CFBundleLocalizations");
            var head = File.ReadLines("Assets/Resources/Localization/strings.csv").First().TrimStart('\uFEFF').Split(';');
            foreach (var lang in head.Skip(1)) if (lang != "" && lang != "note") langs.AddString(lang);
            plist.WriteToFile(path);
        }
#endif
    }
}
