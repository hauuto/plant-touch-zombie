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
            public List<int> activeLanes = new List<int>();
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
            public string spawnMode;
            public int spawnColumn;
        }

        private static readonly Dictionary<string, string> PlantAssetMap = new Dictionary<string, string>
        {
            { "Peashooter", "Peashooter" },
            { "SnowPea", "SnowPea" },
            { "Threepeater", "Threepeater" },
            { "FirePeashooter", "FirePeashooter" },
            { "Repeater", "Repeater" },
            { "CabbagePult", "CabbagePult" },
            { "MelonPult", "MelonPult" },
            { "StraightShroom", "StraightShroom" },
            { "LobShroom", "LobShroom" }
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
            { "Newspaper", "Newspaper" },
            { "DuckyTube", "DuckyTube" },
            { "Snorkel", "Snorkel" },
            { "Balloon", "Balloon" },
            { "ScreenDoor", "ScreenDoor" },
            { "Bungee", "Bungee" },
            { "BombCart", "BombCart" },
            { "BossShroomGargantuar", "BossShroomGargantuar" },
            { "BossShark", "BossShark" },
            { "BossFogGargantuar", "BossFogGargantuar" },
            { "BossZomboss", "BossZomboss" }
        };

        public static void EnsureNewPlantAndZombieAssets()
        {
            // 5 new PlantData assets (visuals temporarily cloned from nearest existing plant)
            var pea = AssetDatabase.LoadAssetAtPath<PlantData>($"{PlantsRoot}/Peashooter.asset");
            var fire = AssetDatabase.LoadAssetAtPath<PlantData>($"{PlantsRoot}/FirePeashooter.asset");

            UpsertPlant("Repeater", PlantType.Repeater, "Đậu đôi", pea,
                damage: 2, maxTargets: 1, style: ProjectileStyle.Straight, flight: 0f,
                laneBound: false, extraSplash: 0, splashDmg: 0, adjSplash: 0, tint: Color.white);
            UpsertPlant("CabbagePult", PlantType.CabbagePult, "Bắp cải", pea,
                damage: 1, maxTargets: 1, style: ProjectileStyle.Lob, flight: 0.7f,
                laneBound: false, extraSplash: 0, splashDmg: 0, adjSplash: 0, tint: new Color(0.75f, 1f, 0.65f, 1f));
            UpsertPlant("MelonPult", PlantType.MelonPult, "Dưa hấu", fire,
                damage: 2, maxTargets: 1, style: ProjectileStyle.Lob, flight: 1.2f,
                laneBound: false, extraSplash: 2, splashDmg: 1, adjSplash: 0, tint: new Color(0.55f, 0.95f, 0.55f, 1f));
            UpsertPlant("StraightShroom", PlantType.StraightShroom, "Nấm thẳng", pea,
                damage: 2, maxTargets: 1, style: ProjectileStyle.Straight, flight: 0f,
                laneBound: true, extraSplash: 0, splashDmg: 0, adjSplash: 0, tint: new Color(0.82f, 0.65f, 1f, 1f));
            UpsertPlant("LobShroom", PlantType.LobShroom, "Nấm cầu", fire,
                damage: 2, maxTargets: 1, style: ProjectileStyle.Lob, flight: 1.2f,
                laneBound: true, extraSplash: 0, splashDmg: 0, adjSplash: 1, tint: new Color(0.75f, 0.55f, 1f, 1f));

            // 7 new regular zombies + 4 new bosses (visuals temporarily cloned from nearest existing zombie)
            var imp = AssetDatabase.LoadAssetAtPath<ZombieData>($"{ZombiesRoot}/Imp.asset");
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>($"{ZombiesRoot}/Basic.asset");
            var cone = AssetDatabase.LoadAssetAtPath<ZombieData>($"{ZombiesRoot}/Conehead.asset");
            var pogo = AssetDatabase.LoadAssetAtPath<ZombieData>($"{ZombiesRoot}/Pogo.asset");
            var bucket = AssetDatabase.LoadAssetAtPath<ZombieData>($"{ZombiesRoot}/Buckethead.asset");
            var garg = AssetDatabase.LoadAssetAtPath<ZombieData>($"{ZombiesRoot}/Gargantuar.asset");

            UpsertZombie("Newspaper", ZombieType.Newspaper, "Zombie Đọc báo", cone,
                maxHp: 3, speed: 0.7f, terrain: ZombieMovementTerrain.Land, biteDps: 1f, score: 150, smash: null, throwImps: false);
            UpsertZombie("DuckyTube", ZombieType.DuckyTube, "Zombie Phao", basic,
                maxHp: 2, speed: 0.7f, terrain: ZombieMovementTerrain.Water, biteDps: 1f, score: 120, smash: null, throwImps: false);
            UpsertZombie("Snorkel", ZombieType.Snorkel, "Zombie Ống thở", cone,
                maxHp: 2, speed: 0.4f, terrain: ZombieMovementTerrain.Water, biteDps: 1f, score: 180, smash: null, throwImps: false);
            UpsertZombie("Balloon", ZombieType.Balloon, "Zombie Bong bóng", pogo,
                maxHp: 2, speed: 0.9f, terrain: ZombieMovementTerrain.Flying, biteDps: 1f, score: 160, smash: null, throwImps: false);
            UpsertZombie("ScreenDoor", ZombieType.ScreenDoor, "Zombie Cửa chắn", bucket,
                maxHp: 4, speed: 0.6f, terrain: ZombieMovementTerrain.Land, biteDps: 1f, score: 220, smash: null, throwImps: false);
            UpsertZombie("Bungee", ZombieType.Bungee, "Zombie Nhảy dù", imp,
                maxHp: 2, speed: 0.7f, terrain: ZombieMovementTerrain.Land, biteDps: 1f, score: 180, smash: null, throwImps: false);
            UpsertZombie("BombCart", ZombieType.BombCart, "Zombie Xe mìn", bucket,
                maxHp: 5, speed: 0.5f, terrain: ZombieMovementTerrain.Land, biteDps: 1f, score: 250, smash: null, throwImps: false);

            UpsertZombie("BossShroomGargantuar", ZombieType.BossShroomGargantuar, "Guarantula Nấm", garg,
                maxHp: 14, speed: 0.2f, terrain: ZombieMovementTerrain.Land, biteDps: 2f, score: 1200, smash: new[] { 0.75f, 0.4f }, throwImps: true);
            UpsertZombie("BossShark", ZombieType.BossShark, "Cá Mập Zombie", garg,
                maxHp: 20, speed: 0.2f, terrain: ZombieMovementTerrain.Water, biteDps: 2f, score: 1500, smash: new[] { 0.6f }, throwImps: false);
            UpsertZombie("BossFogGargantuar", ZombieType.BossFogGargantuar, "Guarantula Sương", garg,
                maxHp: 16, speed: 0.2f, terrain: ZombieMovementTerrain.Land, biteDps: 2f, score: 1400, smash: new[] { 0.8f, 0.55f, 0.3f }, throwImps: false);
            UpsertZombie("BossZomboss", ZombieType.BossZomboss, "Dr. Zomboss", garg,
                maxHp: 26, speed: 0.2f, terrain: ZombieMovementTerrain.Land, biteDps: 2f, score: 2000, smash: new[] { 0.5f }, throwImps: false);

            AssetDatabase.SaveAssets();
        }

        private static void UpsertPlant(
            string fileName, PlantType type, string displayNameVi, PlantData visualSource,
            int damage, int maxTargets, ProjectileStyle style, float flight,
            bool laneBound, int extraSplash, int splashDmg, int adjSplash, Color tint)
        {
            string path = $"{PlantsRoot}/{fileName}.asset";
            PlantData asset = AssetDatabase.LoadAssetAtPath<PlantData>(path);
            bool isNew = asset == null;
            if (isNew) asset = ScriptableObject.CreateInstance<PlantData>();

            asset.plantType = type;
            asset.displayNameVi = displayNameVi;
            asset.damage = damage;
            asset.maxMatchingTargets = maxTargets;
            asset.projectileStyle = style;
            asset.projectileFlightTime = flight;
            asset.laneBound = laneBound;
            asset.extraSplashTargets = extraSplash;
            asset.splashDamage = splashDmg;
            asset.splashNearHitTarget = true;
            asset.adjacentLaneSplash = adjSplash;
            asset.slowNearestOnKill = false;
            asset.tintColor = tint;

            if (visualSource != null)
            {
                asset.muzzleOffsets = visualSource.muzzleOffsets != null ? (Vector2[])visualSource.muzzleOffsets.Clone() : new[] { new Vector2(0.19f, 0.47f) };
                asset.animatorController = visualSource.animatorController;
                asset.defaultSprite = visualSource.defaultSprite;
                asset.projectileSprite = visualSource.projectileSprite;
                asset.projectileAnimator = visualSource.projectileAnimator;
                asset.impactSprite = visualSource.impactSprite;
                asset.shootSfx = visualSource.shootSfx;
                asset.impactSfx = visualSource.impactSfx;
                asset.specialSfx = visualSource.specialSfx;
            }

            if (type == PlantType.Repeater)
            {
                asset.defaultSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Plants/Repeater/Frames/Pea_79.png");
                asset.animatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Repeater/Repeater.controller");
                asset.animateVisualTransform = true;
                asset.muzzleOffsets = new[] { new Vector2(.29f,.37f) };
            }

            if (isNew) AssetDatabase.CreateAsset(asset, path);
            else EditorUtility.SetDirty(asset);
        }

        private static void UpsertZombie(
            string fileName, ZombieType type, string displayNameVi, ZombieData visualSource,
            int maxHp, float speed, ZombieMovementTerrain terrain, float biteDps, int score,
            float[] smash, bool throwImps)
        {
            string path = $"{ZombiesRoot}/{fileName}.asset";
            ZombieData asset = AssetDatabase.LoadAssetAtPath<ZombieData>(path);
            bool isNew = asset == null;
            if (isNew) asset = ScriptableObject.CreateInstance<ZombieData>();

            asset.zombieType = type;
            asset.displayNameVi = displayNameVi;
            asset.maxHp = maxHp;
            asset.speedMultiplier = speed;
            asset.movementTerrain = terrain;
            asset.biteDps = biteDps;
            asset.scoreValue = score;
            asset.symbolChainLength = visualSource != null ? visualSource.symbolChainLength : 1;
            asset.hops = false;
            asset.walkSpeedMultiplier = speed;
            asset.smashPhases = smash ?? new float[0];
            asset.smashWindupSeconds = 4.5f;
            asset.canThrowImps = throwImps;
            if (asset.zombieType == ZombieType.BossShroomGargantuar)
            {
                asset.throwHpThreshold = 5;
                asset.throwImpCount = 1;
            }

            if (visualSource != null)
            {
                asset.faceVisualPrefab = visualSource.faceVisualPrefab;
                asset.animatorController = visualSource.animatorController;
                asset.defaultSprite = visualSource.defaultSprite;
                asset.visualScale = visualSource.visualScale;
                asset.symbolOffset = visualSource.symbolOffset;
                asset.spawnSfx = visualSource.spawnSfx;
                asset.deathSfx = visualSource.deathSfx;
                asset.specialSfx = visualSource.specialSfx;
            }

            if (isNew) AssetDatabase.CreateAsset(asset, path);
            else EditorUtility.SetDirty(asset);
        }

        [MenuItem("PlantTouchZombie/Generate Levels From Table")]
        public static void GenerateLevelsFromTable()
        {
            EnsureNewPlantAndZombieAssets();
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
                    asset.activeLanes = row.activeLanes != null
                        ? new List<int>(row.activeLanes)
                        : new List<int>();

                    int laneCount = PlantTouchZombie.Gameplay.LaneLayout.GetLaneCountForMap(asset.mapIndex);
                    asset.laneTerrain = new LaneTerrain[laneCount];
                    for (int lane = 0; lane < laneCount; lane++)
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
                                    SpawnMode sMode = SpawnMode.EdgeRight;
                                    if (!string.IsNullOrEmpty(er.spawnMode) && Enum.TryParse(er.spawnMode, true, out SpawnMode parsedMode))
                                    {
                                        sMode = parsedMode;
                                    }
                                    wd.entries.Add(new WaveSpawnEntry
                                    {
                                        zombie = zd,
                                        count = er.count,
                                        interval = er.interval,
                                        spawnMode = sMode,
                                        spawnColumn = er.spawnColumn > 0 ? er.spawnColumn : 4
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

            var plants = new List<PlantData>();
            foreach (var assetName in PlantAssetMap.Values.Distinct())
            {
                var pd = AssetDatabase.LoadAssetAtPath<PlantData>($"{PlantsRoot}/{assetName}.asset");
                if (pd != null) plants.Add(pd);
            }

            EnsureFolder("Assets/Resources/Maps");
            LevelCatalog index = GetOrCreateCatalog(CatalogPath);
            index.levels.Clear();
            index.allPlants.Clear();
            index.maps.Clear();

            LevelCatalog plantCatalog = GetOrCreateCatalog($"Assets/Resources/{LevelCatalog.PlantResourcePath}.asset");
            plantCatalog.levels.Clear();
            plantCatalog.maps.Clear();
            plantCatalog.allPlants = plants;
            EditorUtility.SetDirty(plantCatalog);

            for (int map = 1; map <= MapProgress.MapCount; map++)
            {
                index.maps.Add(new LevelCatalog.MapEntry
                {
                    number = map,
                    displayName = MapProgress.MapNames[map - 1]
                });
                LevelCatalog catalog = GetOrCreateCatalog($"Assets/Resources/{LevelCatalog.MapResourcePath(map)}.asset");
                catalog.levels = sorted.Where(level => level.mapIndex == map).ToList();
                catalog.allPlants.Clear();
                catalog.maps.Clear();
                EditorUtility.SetDirty(catalog);
            }
            EditorUtility.SetDirty(index);
        }

        private static LevelCatalog GetOrCreateCatalog(string path)
        {
            LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(path);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<LevelCatalog>();
                AssetDatabase.CreateAsset(catalog, path);
            }
            return catalog;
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

                sb.AppendLine("=== AUDIT EXCLUDED SYMBOLS (ALL 30 STAGES: NO DIGITS; NO 'I' ON LANE-BOUND) ===");
                for (int m = 1; m <= 5; m++)
                {
                    for (int s = 1; s <= 6; s++)
                    {
                        var lvAsset = AssetDatabase.LoadAssetAtPath<LevelData>($"{LevelsRoot}/Map{m}/M{m}S{s}.asset");
                        if (lvAsset == null)
                        {
                            sb.AppendLine($"M{m}S{s}: MISSING");
                            failures++;
                            continue;
                        }
                        var ids = db.GetPoolForLevel(lvAsset).Select(sym => sym.id).ToList();
                        bool hasDigit = ids.Any(SymbolDatabase.IsLaneCommandDigit);
                        bool hasI = ids.Any(SymbolDatabase.IsLaneCommandI);
                        bool expectNoI = lvAsset.IsMushroomStage;
                        bool okDigits = !hasDigit;
                        bool okI = !expectNoI || !hasI;
                        bool okM1S1 = !(m == 1 && s == 1) || hasI;
                        if (!okDigits || !okI || !okM1S1)
                        {
                            failures++;
                            sb.AppendLine($"M{m}S{s}: FAIL (isMushroom={lvAsset.IsMushroomStage}, hasI={hasI}, hasDigit={hasDigit}) [{string.Join(",", ids)}]");
                        }
                        else if (lvAsset.IsMushroomStage || (m == 1 && s == 1))
                        {
                            sb.AppendLine($"M{m}S{s} (symbolLevel={lvAsset.symbolLevel}, isMushroom={lvAsset.IsMushroomStage}, count={ids.Count}, hasI={hasI}, hasDigit={hasDigit}): OK");
                        }
                    }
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
