using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Editor
{
    public static class LevelTableGenerator
    {
        private const string TablePath = "Assets/Data/LevelTable/levels.json";
        private const string LevelsRoot = "Assets/Data/Levels";
        private const string CatalogPath = "Assets/Resources/LevelCatalog.asset";
        private const string PlantsRoot = "Assets/Data/Plants";
        private const string ZombiesRoot = "Assets/Data/Zombies";
        private const string SymbolDbPath = "Assets/Data/SymbolDatabase.asset";

        [Serializable]
        private class LevelTableFile
        {
            public List<LevelRow> levels = new List<LevelRow>();
        }

        [Serializable]
        private class LevelRow
        {
            public int map;
            public int stage;
            public string title;
            public bool isNight;
            public int symbolLevel;
            public int startingSun;
            public List<string> heroPlants = new List<string>();
            public bool playerPicksPlants;
            public List<string> laneTerrain = new List<string>();
            public bool fogEnabled;
            public List<string> excludedSymbols = new List<string>();
            public float duplicateSymbolBias;
            public string mapTheme;
            public int expectedTotalZombies;
            public List<WaveRow> waves = new List<WaveRow>();
        }

        [Serializable]
        private class WaveRow
        {
            public float delayBeforeWave;
            public bool isHuge;
            public bool isFinal;
            public List<WaveEntryRow> entries = new List<WaveEntryRow>();
        }

        [Serializable]
        private class WaveEntryRow
        {
            public string zombie;
            public int count;
            public float interval;
        }

        private static readonly Dictionary<string, string> PlantAssetMap = new Dictionary<string, string>
        {
            { "Peashooter", "Peashooter" },
            { "SnowPea", "SnowPea" },
            { "Threepeater", "Threepeater" },
            { "FirePeashooter", "FirePeashooter" },
            // Placeholders documented in docs/level-placeholders.md
            { "Repeater", "FirePeashooter" },
            { "CabbagePult", "Peashooter" },
            { "MelonPult", "FirePeashooter" },
            { "StraightShroom", "Peashooter" },
            { "LobShroom", "FirePeashooter" }
        };

        private static readonly Dictionary<string, string> ZombieAssetMap = new Dictionary<string, string>
        {
            { "Imp", "Imp" },
            { "Basic", "Basic" },
            { "Pogo", "Pogo" },
            { "Conehead", "Conehead" },
            { "Buckethead", "Buckethead" },
            { "Football", "Football" },
            { "Gargantuar", "Gargantuar" },
            // Placeholders documented in docs/level-placeholders.md
            { "Newspaper", "Conehead" },
            { "DuckyTube", "Basic" },
            { "Snorkel", "Conehead" },
            { "Balloon", "Pogo" },
            { "ScreenDoor", "Buckethead" },
            { "Bungee", "Imp" },
            { "BombCart", "Buckethead" },
            { "BossShroomGargantuar", "Gargantuar" },
            { "BossShark", "Gargantuar" },
            { "BossFogGargantuar", "Gargantuar" },
            { "BossZomboss", "Gargantuar" }
        };

        [MenuItem("PlantTouchZombie/Generate Levels From Table")]
        public static void GenerateLevelsFromTable()
        {
            string fullTablePath = Path.GetFullPath(TablePath);
            if (!File.Exists(fullTablePath))
            {
                Debug.LogError($"[LevelTableGenerator] Missing table file: {TablePath}");
                return;
            }

            string json = File.ReadAllText(fullTablePath, Encoding.UTF8);
            var table = JsonUtility.FromJson<LevelTableFile>(json);
            if (table == null || table.levels == null || table.levels.Count == 0)
            {
                Debug.LogError("[LevelTableGenerator] Parsed 0 levels from table.");
                return;
            }

            int created = 0;
            int updated = 0;
            int errors = 0;
            var catalogLevels = new List<LevelData>();

            for (int i = 0; i < table.levels.Count; i++)
            {
                LevelRow row = table.levels[i];
                try
                {
                    string mapFolder = $"{LevelsRoot}/Map{row.map}";
                    EnsureFolder(mapFolder);

                    string assetPath = $"{mapFolder}/M{row.map}S{row.stage}.asset";
                    LevelData asset = AssetDatabase.LoadAssetAtPath<LevelData>(assetPath);
                    bool isNew = asset == null;
                    if (isNew)
                    {
                        asset = ScriptableObject.CreateInstance<LevelData>();
                    }

                    asset.mapIndex = Mathf.Clamp(row.map, 1, 5);
                    asset.stageIndex = Mathf.Clamp(row.stage, 1, 6);
                    asset.levelNumber = (asset.mapIndex - 1) * 6 + asset.stageIndex;
                    asset.levelTitle = row.title;
                    asset.isNight = row.isNight;
                    asset.symbolLevel = Mathf.Clamp(row.symbolLevel, 1, 6);
                    asset.startingSun = row.startingSun;
                    asset.playerPicksPlants = row.playerPicksPlants;
                    asset.fogEnabled = row.fogEnabled;
                    asset.cumulativeSymbols = true;
                    asset.duplicateSymbolBias = row.duplicateSymbolBias;

                    asset.excludedSymbols = row.excludedSymbols != null
                        ? new List<string>(row.excludedSymbols)
                        : new List<string>();

                    asset.laneTerrain = new LaneTerrain[5];
                    for (int lane = 0; lane < 5; lane++)
                    {
                        string tName = (row.laneTerrain != null && lane < row.laneTerrain.Count)
                            ? row.laneTerrain[lane]
                            : "Land";
                        if (Enum.TryParse(tName, true, out LaneTerrain parsed))
                        {
                            asset.laneTerrain[lane] = parsed;
                        }
                        else
                        {
                            asset.laneTerrain[lane] = LaneTerrain.Land;
                        }
                    }

                    asset.heroPlants = new List<PlantData>();
                    if (row.heroPlants != null)
                    {
                        for (int p = 0; p < row.heroPlants.Count; p++)
                        {
                            PlantData pd = ResolvePlant(row.heroPlants[p]);
                            if (pd == null)
                            {
                                Debug.LogError($"[LevelTableGenerator] M{row.map}S{row.stage}: could not resolve plant '{row.heroPlants[p]}'");
                                errors++;
                            }
                            else
                            {
                                asset.heroPlants.Add(pd);
                            }
                        }
                    }
                    asset.plant = asset.heroPlants.Count > 0 ? asset.heroPlants[0] : null;

                    if (!string.IsNullOrEmpty(row.mapTheme))
                    {
                        asset.mapTheme = AssetDatabase.LoadAssetAtPath<Sprite>(row.mapTheme);
                        if (asset.mapTheme == null)
                        {
                            Debug.LogWarning($"[LevelTableGenerator] M{row.map}S{row.stage}: mapTheme sprite not found at '{row.mapTheme}'");
                        }
                    }

                    asset.waves = new List<WaveDefinition>();
                    if (row.waves != null)
                    {
                        for (int w = 0; w < row.waves.Count; w++)
                        {
                            WaveRow wr = row.waves[w];
                            var wd = new WaveDefinition
                            {
                                delayBeforeWave = wr.delayBeforeWave,
                                isHugeWave = wr.isHuge,
                                isFinalWave = wr.isFinal,
                                entries = new List<WaveSpawnEntry>()
                            };
                            if (wr.entries != null)
                            {
                                for (int e = 0; e < wr.entries.Count; e++)
                                {
                                    WaveEntryRow er = wr.entries[e];
                                    ZombieData zd = ResolveZombie(er.zombie);
                                    if (zd == null)
                                    {
                                        Debug.LogError($"[LevelTableGenerator] M{row.map}S{row.stage}: could not resolve zombie '{er.zombie}'");
                                        errors++;
                                        continue;
                                    }
                                    wd.entries.Add(new WaveSpawnEntry
                                    {
                                        zombie = zd,
                                        count = er.count,
                                        interval = er.interval
                                    });
                                }
                            }
                            asset.waves.Add(wd);
                        }
                    }

                    if (isNew)
                    {
                        AssetDatabase.CreateAsset(asset, assetPath);
                        created++;
                    }
                    else
                    {
                        EditorUtility.SetDirty(asset);
                        updated++;
                    }
                    catalogLevels.Add(asset);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[LevelTableGenerator] Error generating M{row.map}S{row.stage}: {ex.Message}");
                    errors++;
                }
            }

            SaveLevelCatalog(catalogLevels);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[LevelTableGenerator] Done: created={created}, updated={updated}, errors={errors}, catalog={catalogLevels.Count}");
        }

        private static void SaveLevelCatalog(List<LevelData> orderedLevels)
        {
            EnsureFolder("Assets/Resources");
            var sorted = orderedLevels
                .Where(lv => lv != null)
                .OrderBy(lv => lv.mapIndex)
                .ThenBy(lv => lv.stageIndex)
                .ToList();

            LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<LevelCatalog>();
                catalog.levels = sorted;
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            else
            {
                catalog.levels = sorted;
                EditorUtility.SetDirty(catalog);
            }
        }

        public static void GenerateAndAuditBatch()
        {
            GenerateLevelsFromTable();
            AuditGeneratedLevelsAndSymbolPools();
        }

        public static void AuditGeneratedLevelsAndSymbolPools()
        {
            var sb = new StringBuilder();
            string fullTablePath = Path.GetFullPath(TablePath);
            var table = JsonUtility.FromJson<LevelTableFile>(File.ReadAllText(fullTablePath, Encoding.UTF8));

            sb.AppendLine("=== AUDIT 30 GENERATED LEVELS ===");
            sb.AppendLine("Stage | Waves | FinalOk | HasPlant | Actual | Expected | Match");
            int failures = 0;

            foreach (var row in table.levels)
            {
                string assetPath = $"{LevelsRoot}/Map{row.map}/M{row.map}S{row.stage}.asset";
                LevelData asset = AssetDatabase.LoadAssetAtPath<LevelData>(assetPath);
                if (asset == null)
                {
                    sb.AppendLine($"M{row.map}S{row.stage} | MISSING ASSET");
                    failures++;
                    continue;
                }

                int waveCount = asset.waves != null ? asset.waves.Count : 0;
                int finalCount = 0;
                bool lastIsFinal = false;
                int totalZombies = 0;
                if (asset.waves != null)
                {
                    for (int i = 0; i < asset.waves.Count; i++)
                    {
                        var w = asset.waves[i];
                        if (w.isFinalWave) finalCount++;
                        if (i == asset.waves.Count - 1) lastIsFinal = w.isFinalWave;
                        if (w.entries != null)
                        {
                            foreach (var e in w.entries) totalZombies += e.count;
                        }
                    }
                }
                bool finalOk = (waveCount >= 1 && finalCount == 1 && lastIsFinal);
                bool hasPlant = asset.PrimaryPlant != null;
                bool countMatch = totalZombies == row.expectedTotalZombies;
                if (!finalOk || !hasPlant || !countMatch) failures++;

                sb.AppendLine($"M{row.map}S{row.stage} | {waveCount} | {finalOk} | {hasPlant} | {totalZombies} | {row.expectedTotalZombies} | {(countMatch ? "OK" : "DIFF")}");
            }

            sb.AppendLine("=== AUDIT LEGACY 6-LEVEL SYMBOL POOL PARITY ===");
            SymbolDatabase db = AssetDatabase.LoadAssetAtPath<SymbolDatabase>(SymbolDbPath);
            if (db == null)
            {
                sb.AppendLine("ERROR: SymbolDatabase.asset not found");
                failures++;
            }
            else
            {
                for (int lv = 1; lv <= 6; lv++)
                {
                    string oldPath = $"{LevelsRoot}/Level_{lv:00}.asset";
                    LevelData oldAsset = AssetDatabase.LoadAssetAtPath<LevelData>(oldPath);
                    if (oldAsset == null)
                    {
                        sb.AppendLine($"Level_{lv:00}: MISSING");
                        failures++;
                        continue;
                    }
                    var legacyIds = db.GetPoolForLevel(oldAsset.levelNumber, oldAsset.cumulativeSymbols).Select(s => s.id).ToList();
                    var newIds = db.GetPoolForLevel(oldAsset).Select(s => s.id).ToList();
                    bool same = legacyIds.SequenceEqual(newIds);
                    if (!same) failures++;
                    sb.AppendLine($"Level_{lv:00} (symbolLevel={oldAsset.symbolLevel}, levelNumber={oldAsset.levelNumber}): {(same ? "IDENTICAL" : "MISMATCH")} [{string.Join(",", newIds)}]");
                }
            }

            sb.AppendLine($"=== AUDIT_FAILURES={failures} ===");
            Debug.Log(sb.ToString());

            string outPath = ParseArg("-auditOut");
            if (!string.IsNullOrEmpty(outPath))
            {
                string dir = Path.GetDirectoryName(outPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }
        }

        private static PlantData ResolvePlant(string designName)
        {
            if (string.IsNullOrEmpty(designName)) return null;
            string assetName = PlantAssetMap.TryGetValue(designName, out var mapped) ? mapped : designName;
            return AssetDatabase.LoadAssetAtPath<PlantData>($"{PlantsRoot}/{assetName}.asset");
        }

        private static ZombieData ResolveZombie(string designName)
        {
            if (string.IsNullOrEmpty(designName)) return null;
            string assetName = ZombieAssetMap.TryGetValue(designName, out var mapped) ? mapped : designName;
            return AssetDatabase.LoadAssetAtPath<ZombieData>($"{ZombiesRoot}/{assetName}.asset");
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string parent = Path.GetDirectoryName(assetFolderPath).Replace("\\", "/");
            string name = Path.GetFileName(assetFolderPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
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
