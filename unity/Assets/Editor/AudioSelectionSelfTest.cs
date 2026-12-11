using System;
using System.IO;
using System.Text;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for B5 map/stage BGM selection, night ambient detection, and groan scaling.
    /// Run via: -executeMethod PlantTouchZombie.Editor.AudioSelectionSelfTest.Run -audioTestOut path
    /// </summary>
    public static class AudioSelectionSelfTest
    {
        [MenuItem("PlantTouchZombie/Run Audio Selection Self-Test")]
        public static void Run()
        {
            var sb = new StringBuilder();
            int pass = 0;
            int total = 0;

            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string line = $"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                sb.AppendLine(line);
                if (ok) Debug.Log(line);
                else Debug.LogError(line);
            }

            var gameplayClip = AudioClip.Create("test_gameplay", 64, 1, 22050, false);
            var menuClip = AudioClip.Create("test_menu", 64, 1, 22050, false);
            var bossClip = AudioClip.Create("test_boss", 64, 1, 22050, false);
            var customClip = AudioClip.Create("test_custom", 64, 1, 22050, false);

            try
            {
                // C1: Explicit level.bgm override takes priority
                var lvOverride = ScriptableObject.CreateInstance<LevelData>();
                lvOverride.mapIndex = 1; lvOverride.stageIndex = 6; lvOverride.bgm = customClip;
                var r1 = AudioManager.ResolveBgmForLevel(lvOverride, gameplayClip, menuClip, bossClip);
                Check("C1_ExplicitLevelBgmOverride", r1 == customClip, $"got={(r1 != null ? r1.name : "null")}");
                UnityEngine.Object.DestroyImmediate(lvOverride);

                // C2: Boss stage (stageIndex == 6) uses bossBgm when available
                var lvBoss = ScriptableObject.CreateInstance<LevelData>();
                lvBoss.mapIndex = 3; lvBoss.stageIndex = 6; lvBoss.bgm = null;
                var r2 = AudioManager.ResolveBgmForLevel(lvBoss, gameplayClip, menuClip, bossClip);
                Check("C2_BossStageUsesBossBgm", r2 == bossClip, $"got={(r2 != null ? r2.name : "null")}");

                // C3: Boss stage falls back to gameplayBgm when bossBgm is null
                var r3 = AudioManager.ResolveBgmForLevel(lvBoss, gameplayClip, menuClip, null);
                Check("C3_BossFallbackToGameplayBgm", r3 == gameplayClip, $"got={(r3 != null ? r3.name : "null")}");
                UnityEngine.Object.DestroyImmediate(lvBoss);

                // C4: Normal stages across Maps 1..5 fall back to gameplayBgm
                bool allOk = true;
                for (int m = 1; m <= 5; m++)
                {
                    var lv = ScriptableObject.CreateInstance<LevelData>();
                    lv.mapIndex = m; lv.stageIndex = 2; lv.bgm = null;
                    if (AudioManager.ResolveBgmForLevel(lv, gameplayClip, menuClip, bossClip) != gameplayClip) allOk = false;
                    UnityEngine.Object.DestroyImmediate(lv);
                }
                Check("C4_NormalMapsUseGameplayBgm", allOk, "Maps 1..5 stage 2 -> gameplayBgm");

                // C5: Night ambient detection (Maps 2 and 4 = true; Maps 1, 3, 5 = false)
                bool nightOk = true;
                for (int m = 1; m <= 5; m++)
                {
                    var lv = ScriptableObject.CreateInstance<LevelData>();
                    lv.mapIndex = m; lv.isNight = (m == 2 || m == 4);
                    bool expected = (m == 2 || m == 4);
                    if (LevelAmbientAudio.IsNightAmbientMap(lv) != expected) nightOk = false;
                    UnityEngine.Object.DestroyImmediate(lv);
                }
                Check("C5_NightAmbientMapDetection", nightOk, "Map 2 & 4 = night, Map 1/3/5 = day");

                // C6: Groan interval scales down slightly with higher alive count and stays >= 2.5s
                float t0 = LevelAmbientAudio.ScaleGroanInterval(10f, 0);
                float t10 = LevelAmbientAudio.ScaleGroanInterval(10f, 10);
                float tLow = LevelAmbientAudio.ScaleGroanInterval(1f, 10);
                bool scaleOk = t10 < t0 && t10 > 5f && tLow >= 2.5f;
                Check("C6_GroanIntervalScaling", scaleOk, $"alive0={t0:F2}s, alive10={t10:F2}s, clampedMin={tLow:F2}s");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameplayClip);
                UnityEngine.Object.DestroyImmediate(menuClip);
                UnityEngine.Object.DestroyImmediate(bossClip);
                UnityEngine.Object.DestroyImmediate(customClip);
            }

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[AudioSelectionSelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-audioTestOut");
            if (!string.IsNullOrEmpty(outPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }

            if (pass != total && Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }

        private static string GetArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == flag) return args[i + 1];
            }
            return null;
        }
    }
}
