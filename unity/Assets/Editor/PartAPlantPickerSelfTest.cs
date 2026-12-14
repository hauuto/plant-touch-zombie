using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.Editor
{
    public static class PartAPlantPickerSelfTest
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== PART A: PLANT PICKER SELF TEST ===");
            sb.AppendLine("Case | Details | Result");
            int failures = 0;

            void Record(string name, string details, bool pass)
            {
                if (!pass) failures++;
                sb.AppendLine($"{name} | {details} | {(pass ? "PASS" : "FAIL")}");
            }

            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Resources/LevelCatalog.asset");
            var plantCatalog = Resources.Load<LevelCatalog>(LevelCatalog.PlantResourcePath);
            bool hasCatalog = catalog != null && plantCatalog != null && plantCatalog.allPlants.Count >= 9;

            // 1. Candidate lists for 1-6 (3), 3-5/3-6 (6), 5-5/5-6 (8)
            {
                var r16 = PlantPickerRules.GetRule(1, 6);
                var r35 = PlantPickerRules.GetRule(3, 5);
                var r55 = PlantPickerRules.GetRule(5, 5);
                bool pass = r16 != null && r16.candidates.Length == 3 && r16.requiredCount == 1
                    && r35 != null && r35.candidates.Length == 6 && r35.requiredCount == 2 && r35.requireStraightAndLobPair
                    && r55 != null && r55.candidates.Length == 8 && r55.requiredCount == 1 && !r55.candidates.Contains(PlantType.LobShroom);
                Record("1. Candidate pools match spec (1-6: 3, 3-5/3-6: 6 pair, 5-5/5-6: 8 excl LobShroom)",
                    $"c16={r16?.candidates.Length}, c35={r35?.candidates.Length}, c55={r55?.candidates.Length}", pass);
            }

            // 2. Map 3 pair rule rejects 2 Straight or 2 Lob, accepts 1 Straight + 1 Lob
            {
                var snow = catalog.FindPlant(PlantType.SnowPea);
                var fire = catalog.FindPlant(PlantType.FirePeashooter);
                var cab = catalog.FindPlant(PlantType.CabbagePult);
                var melon = catalog.FindPlant(PlantType.MelonPult);
                bool twoStraight = PlantPickerRules.ValidateSelection(3, 5, new[] { snow, fire });
                bool twoLob = PlantPickerRules.ValidateSelection(3, 5, new[] { cab, melon });
                bool validPair = PlantPickerRules.ValidateSelection(3, 5, new[] { fire, melon });
                bool pass = !twoStraight && !twoLob && validPair;
                Record("2. Map 3-5/3-6 requires exactly 1 Straight + 1 Lob",
                    $"2Straight={twoStraight}, 2Lob={twoLob}, validPair={validPair}", pass);
            }

            foreach (int stage in new[] { 5, 6 })
            {
                var level = catalog.FindLevel(3, stage);
                var candidates = PlantPickerRules.GetRule(3, stage).candidates.Select(t => catalog.FindPlant(t)).ToArray();
                int passed = 0;
                foreach (var straight in candidates.Where(p => p.projectileStyle == ProjectileStyle.Straight))
                foreach (var lob in candidates.Where(p => p.projectileStyle == ProjectileStyle.Lob))
                {
                    foreach (var picks in new[] { new[] { straight.plantType, lob.plantType }, new[] { lob.plantType, straight.plantType } })
                    {
                        var plants = GameManager.ResolveHeroPlantsForLevel(level, picks, catalog);
                        if (plants.Count == 2 && plants[0] == straight && plants[1] == lob) passed++;
                    }
                }
                Record($"Pool 3-{stage} bank first, lily pad second", $"{passed}/16 orders",
                    passed == 16 && level.laneTerrain[1] != LaneTerrain.Water && level.laneTerrain[3] == LaneTerrain.Water);
            }

            // 3. GameManager.ResolveHeroPlantsForLevel uses player's session override
            {
                var lv16 = catalog.FindLevel(1, 6);
                var origFirst = lv16.heroPlants[0];
                var resolved = GameManager.ResolveHeroPlantsForLevel(lv16, new[] { PlantType.Threepeater }, catalog);
                bool pass = resolved.Count == 1 && resolved[0].plantType == PlantType.Threepeater;
                Record("3. GameManager receives player's chosen plant for 1-6",
                    $"resolved={(resolved.Count > 0 ? resolved[0].plantType.ToString() : "none")}", pass);
                // 6. LevelData asset heroPlants NOT mutated
                bool untouched = lv16.heroPlants[0] == origFirst;
                Record("4. LevelData asset heroPlants is NOT mutated by player pick",
                    $"assetFirst={lv16.heroPlants[0]?.plantType}, origFirst={origFirst?.plantType}", untouched);
            }

            // 5. Non-picker stage (1-1) does NOT show picker
            {
                var lv11 = catalog.FindLevel(1, 1);
                var lv36 = catalog.FindLevel(3, 6);
                bool pass = !PlantPickerRules.ShouldShowPicker(lv11) && PlantPickerRules.ShouldShowPicker(lv36);
                Record("5. Non-picker stage (1-1) skips picker; picker stage (3-6) shows picker",
                    $"m1s1={PlantPickerRules.ShouldShowPicker(lv11)}, m3s6={PlantPickerRules.ShouldShowPicker(lv36)}", pass);
            }

            // 6. PlayerPrefs remembers last picked plants per (map, stage)
            {
                var expected = new List<PlantType> { PlantType.Repeater, PlantType.CabbagePult };
                MapProgress.SavePickedPlants(3, 6, expected);
                var loaded = MapProgress.LoadPickedPlants(3, 6);
                bool pass = loaded.SequenceEqual(expected);
                MapProgress.SavePickedPlants(3, 6, null); // clean up test key
                Record("6. PlayerPrefs saves & reloads picked plants for (3,6)",
                    $"loaded=[{string.Join(",", loaded)}]", pass);
            }

            if (!hasCatalog) failures++;
            sb.AppendLine($"=== PICKER_TEST_FAILURES={failures} ===");
            Debug.Log(sb.ToString());

            string outPath = ParseArg("-pickerTestOut");
            if (!string.IsNullOrEmpty(outPath))
            {
                string dir = Path.GetDirectoryName(outPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }
            if (failures > 0) UnityEditor.EditorApplication.Exit(1);
        }

        private static string ParseArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == flag) return args[i + 1];
            return null;
        }
    }
}
