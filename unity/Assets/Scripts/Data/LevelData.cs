using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Data
{
    public enum LaneTerrain
    {
        Land = 0,
        Water = 1,
        RoofSlope = 2
    }

    public enum SpawnMode
    {
        EdgeRight = 0,
        MidField = 1
    }

    [Serializable]
    public class WaveSpawnEntry
    {
        public ZombieData zombie;
        public int count = 1;
        public float interval = 1.6f;
        public SpawnMode spawnMode = SpawnMode.EdgeRight;
        public int spawnColumn = 4;
    }

    [Serializable]
    public class WaveDefinition
    {
        public float delayBeforeWave = 2f;
        public bool isFinalWave = false;
        [Tooltip("PvZ-style flag wave: banner + short pause, then a dense burst. Final waves are always huge.")]
        public bool isHugeWave = false;
        public bool IsHuge => isHugeWave || isFinalWave;
        public List<WaveSpawnEntry> entries = new List<WaveSpawnEntry>();
    }

    [CreateAssetMenu(fileName = "LevelData", menuName = "PlantTouchZombie/Level Data")]
    public class LevelData : ScriptableObject
    {
        public static readonly LaneTerrain[] DefaultWaterMapLaneTerrain =
        {
            LaneTerrain.Land,
            LaneTerrain.Land,
            LaneTerrain.Water,
            LaneTerrain.Water,
            LaneTerrain.Land
        };

        public int levelNumber = 1;
        public string levelTitle = "Level 1";
        public bool isNight = false;
        public PlantData plant;

        [Header("Map & Stage (5 Maps x 6 Stages)")]
        [Range(1, 5)]
        public int mapIndex = 1;
        [Range(1, 6)]
        public int stageIndex = 1;
        [Range(0, 6)]
        [Tooltip("Symbol difficulty level (1..6). When 0, falls back to levelNumber.")]
        public int symbolLevel = 0;
        public List<PlantData> heroPlants = new List<PlantData>();
        public bool playerPicksPlants = false;
        public LaneTerrain[] laneTerrain = new LaneTerrain[5];
        [Tooltip("Optional subset of lanes (0..4, or 0..5 on maps 3/4) allowed to spawn zombies. Empty = all lanes.")]
        public List<int> activeLanes = new List<int>();
        public bool fogEnabled = false;
        public List<string> excludedSymbols = new List<string>();
        public Sprite mapTheme;
        [Tooltip("Optional BGM clip override for this level (null falls back to map/default BGM).")]
        public AudioClip bgm;

        [Header("Sun Economy")]
        public int startingSun = 50;

        [Header("Symbol Generation")]
        [Tooltip("True = include symbols from previous levels up to this level.")]
        public bool cumulativeSymbols = true;
        [Range(0f, 0.85f)]
        [Tooltip("Chance to reuse an active zombie's symbol (useful for Level 3 Threepeater).")]
        public float duplicateSymbolBias = 0.15f;

        [Header("Waves")]
        public List<WaveDefinition> waves = new List<WaveDefinition>();

        public PlantData PrimaryPlant =>
            (heroPlants != null && heroPlants.Count > 0 && heroPlants[0] != null) ? heroPlants[0] : plant;

        public int EffectiveSymbolLevel => symbolLevel > 0 ? symbolLevel : levelNumber;

        public bool IsMushroomStage
        {
            get
            {
                if (mapIndex == 5 && stageIndex == 4) return true;
                if (heroPlants != null)
                {
                    for (int i = 0; i < heroPlants.Count; i++)
                    {
                        if (heroPlants[i] != null && heroPlants[i].laneBound) return true;
                    }
                }
                return plant != null && plant.laneBound;
            }
        }

        public static float ComputeSmashWindupSeconds(int symLevel, bool isMushroomStage)
        {
            float baseSec = symLevel <= 2 ? 4.5f : (symLevel <= 4 ? 5.5f : 6.5f);
            return isMushroomStage ? baseSec + 1.0f : baseSec;
        }
    }
}
