using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PlantTouchZombie.Data;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for AG-15 B1:
    /// Verifies 'I' and digits are excluded from zombie symbol pools on all laneBound stages
    /// (both static mushroom stages 2-1..2-6, 4-1..4-6, 5-4 and player-picked StraightShroom on 5-5/5-6).
    /// Run via: -executeMethod PlantTouchZombie.Editor.NoIOnLaneBoundSelfTest.Run
    /// </summary>
    public static class NoIOnLaneBoundSelfTest
    {
        [MenuItem("PlantTouchZombie/Run No-I On LaneBound Self-Test")]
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

            var db = AssetDatabase.LoadAssetAtPath<SymbolDatabase>("Assets/Data/SymbolDatabase.asset");
            if (db == null)
            {
                Check("LoadSymbolDatabase", false, "SymbolDatabase.asset missing");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            // C1: All 13 static IsMushroomStage levels exclude 'I' and digits, and retain >= 6 symbols (symbolLevel 2 has 7 - 1 = 6)
            {
                var mushroomStages = new List<string>();
                bool allOk = true;
                int minPool = int.MaxValue;
                for (int m = 1; m <= 5; m++)
                {
                    for (int s = 1; s <= 6; s++)
                    {
                        var lv = AssetDatabase.LoadAssetAtPath<LevelData>($"Assets/Data/Levels/Map{m}/M{m}S{s}.asset");
                        if (lv == null || !lv.IsMushroomStage) continue;
                        mushroomStages.Add($"{m}-{s}");
                        var ids = db.GetPoolForLevel(lv).Select(x => x.id).ToList();
                        if (ids.Count < minPool) minPool = ids.Count;
                        if (ids.Any(SymbolDatabase.IsLaneCommandI) || ids.Any(SymbolDatabase.IsLaneCommandDigit) || ids.Count < 6)
                        {
                            allOk = false;
                        }
                    }
                }
                Check("C1_StaticMushroomStagesExcludeI", allOk && mushroomStages.Count == 13,
                    $"count={mushroomStages.Count} ({string.Join(",", mushroomStages)}), minPool={minPool}");
            }

            // C2: Player-picked StraightShroom on 5-5 and 5-6 excludes 'I' and digits
            {
                var m5s5 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map5/M5S5.asset");
                var m5s6 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map5/M5S6.asset");
                var pool55 = db.GetPoolForLevel(m5s5, hasLaneBoundHero: true).Select(x => x.id).ToList();
                var pool56 = db.GetPoolForLevel(m5s6, hasLaneBoundHero: true).Select(x => x.id).ToList();
                bool ok55 = !pool55.Any(SymbolDatabase.IsLaneCommandI) && !pool55.Any(SymbolDatabase.IsLaneCommandDigit) && pool55.Count == 14;
                bool ok56 = !pool56.Any(SymbolDatabase.IsLaneCommandI) && !pool56.Any(SymbolDatabase.IsLaneCommandDigit) && pool56.Count == 14;
                Check("C2_PlayerPickedShroomOn5_5And5_6ExcludesI", ok55 && ok56,
                    $"5-5 count={pool55.Count}, 5-6 count={pool56.Count}");
            }

            // C3: Non-laneBound stages (1-1, 3-1, 5-5 with Peashooter) keep 'I' and have no digits
            {
                var m1s1 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map1/M1S1.asset");
                var m3s1 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map3/M3S1.asset");
                var m5s5 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map5/M5S5.asset");
                bool ok11 = db.GetPoolForLevel(m1s1, false).Any(x => SymbolDatabase.IsLaneCommandI(x.id));
                bool ok31 = db.GetPoolForLevel(m3s1, false).Any(x => SymbolDatabase.IsLaneCommandI(x.id));
                bool ok55 = db.GetPoolForLevel(m5s5, false).Any(x => SymbolDatabase.IsLaneCommandI(x.id));
                Check("C3_NonLaneBoundStagesKeepI", ok11 && ok31 && ok55,
                    $"1-1={ok11}, 3-1={ok31}, 5-5(non-shroom)={ok55}");
            }

            // C4: Zero digits in ANY of the 30 stages
            {
                bool zeroDigits = true;
                for (int m = 1; m <= 5; m++)
                {
                    for (int s = 1; s <= 6; s++)
                    {
                        var lv = AssetDatabase.LoadAssetAtPath<LevelData>($"Assets/Data/Levels/Map{m}/M{m}S{s}.asset");
                        if (lv == null) { zeroDigits = false; continue; }
                        if (db.GetPoolForLevel(lv).Any(x => SymbolDatabase.IsLaneCommandDigit(x.id)))
                        {
                            zeroDigits = false;
                        }
                    }
                }
                Check("C4_All30StagesHaveZeroDigits", zeroDigits, $"zeroDigits={zeroDigits}");
            }

            // C5: FilterPoolForStage strips digits always and strips 'I' (case-insensitive) only when requested
            {
                var sample = new List<SymbolEntry>
                {
                    new SymbolEntry { id = "dash" },
                    new SymbolEntry { id = "I" },
                    new SymbolEntry { id = "i" },
                    new SymbolEntry { id = "2" },
                    new SymbolEntry { id = "five" },
                    new SymbolEntry { id = "circle" }
                };
                var filteredTrue = SymbolDatabase.FilterPoolForStage(new List<SymbolEntry>(sample), excludeLaneCommandI: true);
                var filteredFalse = SymbolDatabase.FilterPoolForStage(new List<SymbolEntry>(sample), excludeLaneCommandI: false);
                bool okTrue = filteredTrue.Count == 2 && filteredTrue.All(x => x.id == "dash" || x.id == "circle");
                bool okFalse = filteredFalse.Count == 4 && !filteredFalse.Any(x => SymbolDatabase.IsLaneCommandDigit(x.id));
                Check("C5_FilterPoolHelperStripsCorrectly", okTrue && okFalse,
                    $"excludeI=true->{filteredTrue.Count}, excludeI=false->{filteredFalse.Count}");
            }

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[NoIOnLaneBoundSelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-noIOut");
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
