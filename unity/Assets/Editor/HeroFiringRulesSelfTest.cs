using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.Editor
{
    public static class HeroFiringRulesSelfTest
    {
        public static void Run()
        {
            var straight = ScriptableObject.CreateInstance<PlantData>();
            straight.displayNameVi = "Straight";
            straight.projectileStyle = ProjectileStyle.Straight;

            var lob = ScriptableObject.CreateInstance<PlantData>();
            lob.displayNameVi = "Lob";
            lob.projectileStyle = ProjectileStyle.Lob;

            var cases = new List<(string name, PlantData[] heroes, (ZombieMovementTerrain, LaneTerrain)[] targets, int expectedIndex)>
            {
                ("1. Both can hit (Land zombie on Land lane) -> Straight wins",
                    new[] { straight, lob },
                    new[] { (ZombieMovementTerrain.Land, LaneTerrain.Land) },
                    0),
                ("2. Both can hit (Lob listed first, Land zombie) -> Straight still wins",
                    new[] { lob, straight },
                    new[] { (ZombieMovementTerrain.Land, LaneTerrain.Land) },
                    1),
                ("3. Only Straight present (Land zombie) -> Straight fires",
                    new[] { straight },
                    new[] { (ZombieMovementTerrain.Land, LaneTerrain.Land) },
                    0),
                ("4. Only Lob present (Land zombie) -> Lob fires",
                    new[] { lob },
                    new[] { (ZombieMovementTerrain.Land, LaneTerrain.Land) },
                    0),
                ("5. No plant can hit (Straight only vs Water zombie on Water lane) -> None (-1)",
                    new[] { straight },
                    new[] { (ZombieMovementTerrain.Water, LaneTerrain.Water) },
                    -1),
                ("6. No plant can hit (Lob only vs Flying zombie on Land lane) -> None (-1)",
                    new[] { lob },
                    new[] { (ZombieMovementTerrain.Flying, LaneTerrain.Land) },
                    -1),
                ("7. Water zombie on Water lane (Straight + Lob) -> Lob fires",
                    new[] { straight, lob },
                    new[] { (ZombieMovementTerrain.Water, LaneTerrain.Water) },
                    1),
                ("8. Flying zombie over Water lane (Straight + Lob) -> Straight fires",
                    new[] { straight, lob },
                    new[] { (ZombieMovementTerrain.Flying, LaneTerrain.Water) },
                    0),
            };

            var sb = new StringBuilder();
            sb.AppendLine("=== HERO FIRING RULES SELF TEST ===");
            sb.AppendLine("Case | Expected | Actual | Result");
            int failures = 0;

            foreach (var c in cases)
            {
                int actual = HeroFiringRules.SelectShooterIndex(c.heroes, c.targets, out var hitIndices);
                bool pass = (actual == c.expectedIndex);
                if (!pass) failures++;
                string shooterLabel = actual >= 0 ? $"{actual} ({c.heroes[actual].projectileStyle})" : "-1 (None)";
                string expectedLabel = c.expectedIndex >= 0 ? $"{c.expectedIndex} ({c.heroes[c.expectedIndex].projectileStyle})" : "-1 (None)";
                sb.AppendLine($"{c.name} | {expectedLabel} | {shooterLabel} | {(pass ? "PASS" : "FAIL")}");
            }

            sb.AppendLine($"=== FIRING_TEST_FAILURES={failures} ===");
            Debug.Log(sb.ToString());

            UnityEngine.Object.DestroyImmediate(straight);
            UnityEngine.Object.DestroyImmediate(lob);

            string outPath = ParseArg("-testOut");
            if (!string.IsNullOrEmpty(outPath))
            {
                string dir = Path.GetDirectoryName(outPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }

            if (failures > 0)
            {
                UnityEditor.EditorApplication.Exit(1);
            }
        }

        private static string ParseArg(string flag)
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
