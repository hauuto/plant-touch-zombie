using System;
using System.IO;
using System.Text;
using PlantTouchZombie.Data;
using PlantTouchZombie.UI;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for AG-15 B2:
    /// Verifies PlantStatsFormatter produces accurate stats matching every one of the 9 PlantData assets.
    /// Run via: -executeMethod PlantTouchZombie.Editor.PlantStatsTextSelfTest.Run
    /// </summary>
    public static class PlantStatsTextSelfTest
    {
        private static readonly string[] AllPlantAssets =
        {
            "Peashooter", "SnowPea", "Threepeater", "FirePeashooter",
            "Repeater", "CabbagePult", "MelonPult", "StraightShroom", "LobShroom"
        };

        [MenuItem("PlantTouchZombie/Run Plant Stats Text Self-Test")]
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

            for (int i = 0; i < AllPlantAssets.Length; i++)
            {
                string assetName = AllPlantAssets[i];
                var pd = AssetDatabase.LoadAssetAtPath<PlantData>($"Assets/Data/Plants/{assetName}.asset");
                if (pd == null)
                {
                    Check($"Plant_{assetName}", false, "asset not found");
                    continue;
                }

                string stats = PlantStatsFormatter.FormatStatsLine(pd);
                string desc = PlantStatsFormatter.FormatShortDescription(pd);
                string full = PlantStatsFormatter.FormatFullPanelText(pd);

                bool dmgOk = stats.Contains($"Sát thương: {pd.damage}");
                string expectedStyle = pd.projectileStyle == ProjectileStyle.Lob ? "Đạn: Ném vòng cung" : "Đạn: Bắn thẳng";
                bool styleOk = stats.Contains(expectedStyle);
                bool targetsOk = pd.maxMatchingTargets > 1
                    ? stats.Contains($"Mục tiêu: {pd.maxMatchingTargets}")
                    : !stats.Contains("Mục tiêu:");
                bool slowOk = !pd.slowNearestOnKill || stats.Contains("Làm chậm");
                bool splashOk = pd.extraSplashTargets <= 0 || stats.Contains($"+{pd.extraSplashTargets} mục tiêu ({pd.splashDamage} ST)");
                bool adjOk = pd.adjacentLaneSplash <= 0 || stats.Contains($"Lan sang 2 hàng bên cạnh ({pd.adjacentLaneSplash} ST)");
                bool laneOk = pd.laneBound
                    ? stats.Contains("Phạm vi: Chỉ cùng hàng") && desc.Contains("Vẽ I hoặc số từ 2 đến 5 để đổi hàng")
                    : stats.Contains("Phạm vi: Mọi hàng");
                bool descOk = !string.IsNullOrWhiteSpace(desc) && !desc.Contains("\n");
                bool nameOk = full.StartsWith(pd.displayNameVi);

                bool allOk = dmgOk && styleOk && targetsOk && slowOk && splashOk && adjOk && laneOk && descOk && nameOk;
                Check($"Plant_{assetName}", allOk, $"{stats} || {desc}");
            }

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[PlantStatsTextSelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-plantStatsOut");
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
