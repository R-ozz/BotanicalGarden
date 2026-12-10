using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BotanicalGarden.EditorTools
{
    /// <summary>
    /// One-click setup + builds. Command line (Windows):
    /// Unity.exe -batchmode -quit -projectPath "C:\...\BotanicalGarden" -executeMethod BotanicalGarden.EditorTools.BuildScript.SetupAndBuildWindows -logFile build.log
    /// </summary>
    public static class BuildScript
    {
        const string WindowsExe = "Builds/Windows/BotanicalGarden.exe";

        [MenuItem("Botanical Garden/1. Setup Everything (import, data, prefabs, scenes, NavMesh)", priority = 1)]
        public static void SetupEverything()
        {
            AssetImportSetup.Run();
            DataAssetBuilder.Run();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            SceneBuilder.Run();
            Debug.Log("[Botanical] SETUP COMPLETE. Open Assets/Scenes/Garden.unity and press Play.");
        }

        [MenuItem("Botanical Garden/2. Build Windows (x86_64)", priority = 2)]
        public static void BuildWindows()
        {
            ConfigurePlayer();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new Exception("No scenes in Build Settings. Run 'Botanical Garden/1. Setup Everything' first.");
            Directory.CreateDirectory(Path.GetDirectoryName(WindowsExe));
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = WindowsExe,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.Development   // keeps Player.log NavMesh/customer diagnostics; remove for release
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[Botanical] Windows build: {s.result}, {s.totalErrors} errors, {s.totalSize / (1024 * 1024)} MB -> {Path.GetFullPath(WindowsExe)}");
            if (s.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        [MenuItem("Botanical Garden/3. Build Android APK (test)", priority = 3)]
        public static void BuildAndroid()
        {
            ConfigurePlayer();
            var scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray();
            Directory.CreateDirectory("Builds/Android");
            var report = BuildPipeline.BuildPlayer(scenes, "Builds/Android/BotanicalGarden.apk", BuildTarget.Android, BuildOptions.Development);
            Debug.Log($"[Botanical] Android build: {report.summary.result}");
        }

        /// <summary>Batch-mode entry: full setup, then Windows build.</summary>
        public static void SetupAndBuildWindows()
        {
            SetupEverything();
            BuildWindows();
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "BotanicalGarden";
            PlayerSettings.companyName = "Bobo";
            // PC: windowed 1600x900, resizable, landscape 16:9
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;   // growth pauses when the window loses focus
            // Mobile: landscape only
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }
    }
}
