using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    public static class BuildAndroid
    {
        [MenuItem("PlantTouchZombie/Build Android APK")]
        public static void BuildDevelopmentApk()
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();

            bool hasMainMenu = scenes.Any(p => p.EndsWith("MainMenu.unity", StringComparison.OrdinalIgnoreCase));
            bool hasGameplay = scenes.Any(p => p.EndsWith("Gameplay.unity", StringComparison.OrdinalIgnoreCase));
            if (!hasMainMenu || !hasGameplay)
            {
                Debug.LogError($"[BuildAndroid] Missing required scenes in EditorBuildSettings (MainMenu={hasMainMenu}, Gameplay={hasGameplay}).");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            string pkgId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            Debug.Log($"[BuildAndroid] PackageId={pkgId}, Scenes={string.Join(", ", scenes)}");

            string buildsDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds"));
            Directory.CreateDirectory(buildsDir);
            string dateTag = DateTime.Now.ToString("yyyy-MM-dd");
            string apkPath = Path.Combine(buildsDir, $"plant-touch-zombie-{dateTag}.apk");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log($"[BuildAndroid] Result={summary.result}, Size={summary.totalSize} bytes, Errors={summary.totalErrors}, Warnings={summary.totalWarnings}, Output={summary.outputPath}");

            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[BuildAndroid] Build failed with {summary.totalErrors} errors.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
    }
}
